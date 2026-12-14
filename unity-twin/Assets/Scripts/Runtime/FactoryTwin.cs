using System;
using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>
    /// 디지털트윈 진입점. 공장을 절차적으로 만들고, core-api STOMP(/topic/locations·equipments·inspections·alarms)를
    /// 구독해 TwinState 에 반영한 뒤 차량/설비 마커를 갱신한다.
    /// Auto 모드에서 서버 연결이 안 되면 오프라인 데모 피드로 같은 화면을 보여준다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class FactoryTwin : MonoBehaviour
    {
        [Tooltip("core-api STOMP WebSocket 엔드포인트")]
        public string serverUrl = "ws://localhost:8080/ws";
        public FeedMode mode = FeedMode.Auto;
        [Tooltip("Unity 단위 / 공장 좌표 m")]
        public float scale = 1f;
        [Tooltip("Auto 모드에서 이 시간(초) 동안 연결이 안 되면 데모 피드로 전환")]
        public float autoDemoDelay = 4f;
        [Tooltip("로그인 후 품질 KPI 자동 갱신 주기(초)")]
        public float kpiRefreshSeconds = 30f;
        public string username = "operator";

        private readonly Dictionary<string, VehicleMarker> vehicles = new Dictionary<string, VehicleMarker>();
        private Dictionary<string, EquipmentMarker> equipments;
        private Transform vehicleRoot;
        private StompClient stomp;
        private DemoFeed demo;
        private double now;
        private double offlineSince;
        private double nextKpi;
        private CameraRig rig;
        private const double CountLogSeconds = 10;
        private readonly SortedDictionary<string, int> liveCounts = new SortedDictionary<string, int>();
        private double nextCountLog;

        public static FactoryTwin Instance { get; private set; }

        public TwinState State { get; } = new TwinState();
        public TwinOptions Options { get; private set; }
        public TwinRestClient Rest { get; private set; }
        public StompClient Stomp => stomp;
        public bool DemoActive => demo != null;
        public FeedMode Mode => Options.Mode;
        public string SelectedTag { get; private set; }
        public bool HudVisible { get; set; } = true;
        public double Now => now;

        public VehicleState SelectedVehicle =>
            SelectedTag != null && State.Vehicles.TryGetValue(SelectedTag, out var v) ? v : null;

        /// <summary>화면 상단에 표시할 데이터 소스 상태</summary>
        public string SourceLabel
        {
            get
            {
                if (DemoActive) return Options.Mode == FeedMode.Demo ? "DEMO (오프라인 시나리오)" : "DEMO (서버 미연결 → 자동 전환)";
                if (stomp == null) return "대기";
                switch (stomp.State)
                {
                    case StompClient.ConnectionState.Connected: return "LIVE";
                    case StompClient.ConnectionState.Connecting: return "연결 중…";
                    default: return "재연결 대기";
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Options = new TwinOptions { ServerUrl = serverUrl, Mode = mode, Username = username };
            Options.ApplyArgs(Environment.GetCommandLineArgs());
            Rest = new TwinRestClient(TwinOptions.HttpBase(Options.ServerUrl));

            equipments = FactoryBuilder.Build(transform, scale);
            vehicleRoot = new GameObject("Vehicles").transform;
            vehicleRoot.SetParent(transform, false);
            FactoryBuilder.EnsureLight();
            SetupCamera();

            State.VehicleChanged += OnVehicleChanged;
            State.VehicleRemoved += OnVehicleRemoved;
            State.EquipmentChanged += OnEquipmentChanged;
            foreach (var e in State.Equipments.Values) OnEquipmentChanged(e);

            if (GetComponent<TwinHud>() == null) gameObject.AddComponent<TwinHud>();
        }

        private void Start()
        {
            now = Time.unscaledTimeAsDouble;
            offlineSince = now;
            if (Options.Mode == FeedMode.Demo) StartDemo();
            else EnsureStomp();
            if (Options.Mode != FeedMode.Demo && !string.IsNullOrEmpty(Options.Password))
            {
                Login(Options.Username, Options.Password);
            }
        }

        private void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 5000f * scale);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.12f, 0.15f);

            rig = cam.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            var insp = FactoryLayout.FindZone("Z-INSP");
            var repair = FactoryLayout.FindZone("Z-REPAIR");
            var focus = FactoryBuilder.ToWorld(insp.CenterX, (FactoryLayout.LineY + repair.CenterY) / 2f, scale);
            rig.Configure(FactoryLayout.Width * scale, FactoryLayout.Depth * scale, focus);
        }

        private void Update()
        {
            now = Time.unscaledTimeAsDouble;
            stomp?.Tick(now);

            bool connected = stomp != null && stomp.State == StompClient.ConnectionState.Connected;
            if (connected) offlineSince = now;
            if (Options.Mode == FeedMode.Auto && !DemoActive && !connected && now - offlineSince >= autoDemoDelay) StartDemo();

            if (demo != null)
            {
                foreach (var msg in demo.Update(now)) State.Apply(msg, now);
            }
            State.PruneStale(now);
            LogLiveCounts();

            if (!DemoActive && Rest.LoggedIn && now >= nextKpi)
            {
                nextKpi = now + kpiRefreshSeconds;
                StartCoroutine(Rest.FetchKpi());
            }

            HandleSelection();
        }

        private void HandleSelection()
        {
            if (TwinInput.KeyDown(TwinKey.Escape))
            {
                GUIUtility.keyboardControl = 0;
                Select(null);
            }
            if (TwinInput.TypingInGui) return;
            if (TwinInput.KeyDown(TwinKey.H)) HudVisible = !HudVisible;
            if (TwinInput.KeyDown(TwinKey.F) && SelectedTag != null && vehicles.TryGetValue(SelectedTag, out var followed))
            {
                rig.Follow = followed.transform;
            }

            Vector2 mouse = TwinInput.MousePosition;
            if (!TwinInput.MouseDown(0) || TwinHud.IsPointerOverHud(mouse)) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (Physics.Raycast(cam.ScreenPointToRay(mouse), out var hit, 10000f))
            {
                var marker = hit.collider.GetComponentInParent<VehicleMarker>();
                Select(marker != null ? marker.TagId : null);
            }
            else
            {
                Select(null);
            }
        }

        public void Select(string tagId)
        {
            if (SelectedTag != null && vehicles.TryGetValue(SelectedTag, out var prev)) prev.SetSelected(false);
            SelectedTag = tagId != null && vehicles.ContainsKey(tagId) ? tagId : null;
            if (SelectedTag != null) vehicles[SelectedTag].SetSelected(true);
            else if (rig != null) rig.Follow = null;
        }

        /// <summary>HUD 의 모드 전환 버튼</summary>
        public void SetMode(FeedMode next)
        {
            if (next == Options.Mode) return;
            Options.Mode = next;
            offlineSince = now;
            switch (next)
            {
                case FeedMode.Demo:
                    StartDemo();
                    break;
                case FeedMode.Live:
                    StopDemo();
                    EnsureStomp();
                    break;
                case FeedMode.Auto:
                    EnsureStomp();
                    break;
            }
        }

        public void Login(string user, string password)
        {
            Options.Username = user;
            StartCoroutine(Rest.Login(user, password, () =>
            {
                nextKpi = 0;
                // 로그인 전 연결은 서버가 거부(인증 필요)하므로 토큰을 실어 바로 다시 연결한다.
                if (stomp != null && stomp.State != StompClient.ConnectionState.Connected) stomp.Reconnect();
                if (!DemoActive) StartCoroutine(Rest.FetchEquipments(LoadEquipmentViews));
            }));
        }

        public void RefreshKpi()
        {
            if (Rest.LoggedIn) StartCoroutine(Rest.FetchKpi());
        }

        private void LoadEquipmentViews(EquipmentView[] views)
        {
            if (DemoActive) return;
            foreach (var v in views) State.Apply(v);
        }

        private void EnsureStomp()
        {
            if (stomp != null) return;
            stomp = new StompClient(Options.ServerUrl) { TokenProvider = () => Rest.Token };
            stomp.Connected += OnStompConnected;
            stomp.Subscribe("/topic/locations", body => OnLive<LocationMessage>("locations", body));
            stomp.Subscribe("/topic/equipments", body => OnLive<EquipmentMessage>("equipments", body));
            stomp.Subscribe("/topic/inspections", body => OnLive<InspectionMessage>("inspections", body));
            stomp.Subscribe("/topic/alarms", body => OnLive<AlarmMessage>("alarms", body));
        }

        private void LogLiveCounts()
        {
            if (now < nextCountLog) return;
            nextCountLog = now + CountLogSeconds;
            if (liveCounts.Count == 0) return;
            var parts = new List<string>();
            foreach (var kv in liveCounts) parts.Add($"{kv.Key}={kv.Value}");
            Debug.Log($"[Twin] 실시간 수신 누계 {string.Join(", ", parts)} / 차량 {State.Vehicles.Count}대");
        }

        private void OnStompConnected()
        {
            Debug.Log($"[Twin] STOMP 연결: {stomp.Url}");
            // Auto 모드에서 서버가 살아나면 데모를 끄고 실시간으로 돌아간다.
            if (Options.Mode != FeedMode.Demo && DemoActive) StopDemo();
            if (Rest.LoggedIn) StartCoroutine(Rest.FetchEquipments(LoadEquipmentViews));
        }

        private void OnLive<T>(string topic, string body) where T : class
        {
            if (DemoActive) return;
            var msg = JsonUtility.FromJson<T>(body);
            if (msg == null) return;
            State.Apply(msg, now);
            liveCounts[topic] = liveCounts.TryGetValue(topic, out var n) ? n + 1 : 1;
        }

        private void StartDemo()
        {
            if (demo != null) return;
            State.Clear();
            demo = new DemoFeed();
            Debug.Log("[Twin] 데모 피드 시작");
        }

        private void StopDemo()
        {
            if (demo == null) return;
            demo = null;
            State.Clear();
            Debug.Log("[Twin] 데모 피드 종료");
        }

        private void OnVehicleChanged(VehicleState v)
        {
            bool created = false;
            if (!vehicles.TryGetValue(v.TagId, out var marker))
            {
                marker = VehicleMarker.Create(vehicleRoot, v.TagId);
                vehicles[v.TagId] = marker;
                created = true;
            }
            marker.Apply(v, FactoryBuilder.ToWorld(v.X, v.Y, scale), created);
        }

        private void OnVehicleRemoved(string tagId)
        {
            if (!vehicles.TryGetValue(tagId, out var marker)) return;
            vehicles.Remove(tagId);
            if (tagId == SelectedTag) Select(null);
            if (marker != null) Destroy(marker.gameObject);
        }

        private void OnEquipmentChanged(EquipmentState e)
        {
            if (equipments != null && equipments.TryGetValue(e.EquipId, out var marker)) marker.Apply(e);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            stomp?.Close();
        }

        private void OnApplicationQuit() => stomp?.Close();
    }
}
