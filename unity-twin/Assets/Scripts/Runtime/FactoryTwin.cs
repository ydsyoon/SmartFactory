using System;
using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    [DefaultExecutionOrder(-100)]
    public sealed class FactoryTwin : MonoBehaviour
    {
        public const string DeltaTopic = "/topic/twin/delta";

        [Tooltip("core-api STOMP WebSocket 엔드포인트")]
        public string serverUrl = "ws://localhost:8080/ws";
        public FeedMode mode = FeedMode.Auto;
        [Tooltip("Unity 단위 / 공장 좌표 m")]
        public float scale = 1f;
        [Tooltip("Auto 모드에서 이 시간(초) 동안 연결이 안 되면 데모 피드로 전환")]
        public float autoDemoDelay = 4f;
        [Tooltip("로그인 후 품질 KPI 자동 갱신 주기(초)")]
        public float kpiRefreshSeconds = 30f;
        [Tooltip("로그인 후 명령 목록 갱신 주기(초)")]
        public float commandRefreshSeconds = 5f;
        [Tooltip("히트맵 셀 크기(m)")]
        public float heatmapCell = 4f;
        public string username = "operator";

        private readonly Dictionary<string, VehicleMarker> vehicles = new Dictionary<string, VehicleMarker>();
        private readonly VehicleSpacing spacing = new VehicleSpacing();
        private readonly List<VehicleMarker> moving = new List<VehicleMarker>();
        private Dictionary<string, EquipmentMarker> equipments;
        private Transform vehicleRoot;
        private StompClient stomp;
        private DemoFeed demo;
        private double now;
        private double offlineSince;
        private double nextKpi;
        private double nextCommands;
        private double nextVisual;
        private double nextSnapshotTry;
        private double lastHeatTick = double.NaN;
        private bool snapshotInFlight;
        private bool deltaInFlight;
        private bool deltaMode;
        private bool deltaUnsupported;
        private bool wasConnected;
        private CameraRig rig;
        private HeatmapOverlay heatmapOverlay;
        private const double CountLogSeconds = 10;
        private readonly SortedDictionary<string, int> liveCounts = new SortedDictionary<string, int>();
        private double nextCountLog;
        private readonly Dictionary<string, IReadOnlyList<CauseHypothesis>> rcaCache = new Dictionary<string, IReadOnlyList<CauseHypothesis>>();
        private double rcaAt = double.NegativeInfinity;

        public static FactoryTwin Instance { get; private set; }

        public TwinState State { get; } = new TwinState();
        public TwinTimeline Timeline { get; private set; }
        public LineAnalytics Analytics { get; } = new LineAnalytics();
        public RootCauseAnalyzer Rca { get; } = new RootCauseAnalyzer();
        public HeatmapGrid Heatmap { get; private set; }
        public DeltaSequencer Sequencer { get; private set; }
        public TwinSyncAdapter SyncAdapter { get; private set; }
        public TwinOptions Options { get; private set; }
        public TwinRestClient Rest { get; private set; }
        public StompClient Stomp => stomp;
        public bool DemoActive => demo != null;
        public FeedMode Mode => Options.Mode;
        public string SelectedTag { get; private set; }
        public string SelectedEquip { get; private set; }
        public bool HudVisible { get; set; } = true;
        public double Now => now;
        public double ViewTime => Timeline.Mode == TimelineMode.Live ? now : Timeline.Playhead;
        public bool DeltaSynced => deltaMode && Sequencer.Phase != SyncPhase.NeedsSnapshot;
        public TwinCommandView[] CommandViews { get; private set; } = Array.Empty<TwinCommandView>();
        public string CommandMessage { get; private set; }
        public bool CommandBusy { get; private set; }

        public bool HeatmapVisible
        {
            get => heatmapOverlay != null && heatmapOverlay.Visible;
            set
            {
                if (heatmapOverlay != null) heatmapOverlay.Visible = value;
            }
        }

        public VehicleState SelectedVehicle =>
            SelectedTag != null && State.Vehicles.TryGetValue(SelectedTag, out var v) ? v : null;

        public string SyncLabel
        {
            get
            {
                if (DemoActive) return "로컬 시뮬레이션";
                if (deltaUnsupported) return "레거시 토픽(델타 미지원)";
                if (!deltaMode) return Rest.LoggedIn ? "스냅샷 대기" : "레거시 토픽";
                switch (Sequencer.Phase)
                {
                    case SyncPhase.Synced: return $"델타 동기화 seq {Sequencer.LastSeq}";
                    case SyncPhase.CatchingUp: return $"갭 복구 중 seq {Sequencer.LastSeq} (+{Sequencer.PendingCount})";
                    default: return "스냅샷 재동기화";
                }
            }
        }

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

            Timeline = new TwinTimeline(State, Analytics.Observe);
            Timeline.Rebuilt += OnTimelineRebuilt;
            Heatmap = new HeatmapGrid(FactoryLayout.Width, FactoryLayout.Depth, Mathf.Max(1f, heatmapCell));
            SyncAdapter = new TwinSyncAdapter(msg => Timeline.Ingest(msg, now));
            Sequencer = new DeltaSequencer(SyncAdapter.ApplyFrame);

            TwinVisuals.Realistic = Options.Visual == VisualStyle.Realistic;
            if (!string.IsNullOrEmpty(Options.CaptureDir) && Options.Mode == FeedMode.Auto) Options.Mode = FeedMode.Demo;
            equipments = TwinVisuals.Realistic ? FactoryScenery.Build(transform, scale) : FactoryBuilder.Build(transform, scale);
            vehicleRoot = new GameObject("Vehicles").transform;
            vehicleRoot.SetParent(transform, false);
            heatmapOverlay = HeatmapOverlay.Create(transform, Heatmap, scale);
            heatmapOverlay.Visible = false;
            if (!TwinVisuals.Realistic) FactoryBuilder.EnsureLight();
            SetupCamera();
            if (!string.IsNullOrEmpty(Options.CaptureDir)) gameObject.AddComponent<TwinCapture>().Directory = Options.CaptureDir;
            else if (Options.TourWarmup >= 0f) gameObject.AddComponent<TwinTour>().WarmupSeconds = Options.TourWarmup;

            State.VehicleChanged += OnVehicleChanged;
            State.VehicleRemoved += OnVehicleRemoved;
            State.EquipmentChanged += OnEquipmentChanged;
            State.CommandChanged += _ => nextCommands = 0;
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
            if (TwinVisuals.Realistic) TwinAtmosphere.Setup(transform, cam, scale);

            rig = cam.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            var insp = FactoryLayout.FindZone("Z-INSP");
            var repair = FactoryLayout.FindZone("Z-REPAIR");
            var focus = FactoryBuilder.ToWorld(insp.CenterX, (FactoryLayout.LineY + repair.CenterY) / 2f, scale);
            rig.Configure(FactoryLayout.Width * scale, FactoryLayout.Depth * scale, focus);
            var v = Options.View;
            if (v != null) rig.SetView(new Vector3(v[0], v[1], v[2]) * scale, v[3], v[4], v[5] * scale);
        }

        private void Update()
        {
            now = Time.unscaledTimeAsDouble;
            stomp?.Tick(now);

            bool connected = stomp != null && stomp.State == StompClient.ConnectionState.Connected;
            if (connected) offlineSince = now;
            if (wasConnected && !connected && deltaMode) Sequencer.RequireSnapshot();
            wasConnected = connected;
            if (Options.Mode == FeedMode.Auto && !DemoActive && !connected && now - offlineSince >= autoDemoDelay) StartDemo();

            if (demo != null)
            {
                foreach (var msg in demo.Update(now)) Timeline.Ingest(msg, now);
            }
            if (!DemoActive && connected && Rest.LoggedIn) PumpDelta();

            State.AutoPrune = !deltaMode;
            Timeline.Tick(now);
            Timeline.AdvanceReplay(Time.unscaledDeltaTime);
            UpdateHeatmap();
            UpdateVisuals();
            MoveVehicles(Time.deltaTime);
            LogLiveCounts();

            if (!DemoActive && Rest.LoggedIn && now >= nextKpi)
            {
                nextKpi = now + kpiRefreshSeconds;
                StartCoroutine(Rest.FetchKpi());
            }
            if (!DemoActive && Rest.LoggedIn && now >= nextCommands)
            {
                nextCommands = now + commandRefreshSeconds;
                StartCoroutine(Rest.FetchCommands(list => CommandViews = list));
            }

            HandleInput();
        }

        private void PumpDelta()
        {
            if (deltaUnsupported) return;
            if (Sequencer.Phase == SyncPhase.NeedsSnapshot)
            {
                if (!snapshotInFlight && now >= nextSnapshotTry) RequestSnapshot();
                return;
            }
            var from = Sequencer.CatchUpFrom(now);
            if (from.HasValue && !deltaInFlight)
            {
                deltaInFlight = true;
                StartCoroutine(Rest.FetchDelta(from.Value, page =>
                {
                    deltaInFlight = false;
                    Sequencer.ApplyPage(page, now);
                }, status =>
                {
                    deltaInFlight = false;
                    if (status == 410)
                    {
                        Debug.Log("[Twin] 델타 이력 만료(410) → 스냅샷 재동기화");
                        Sequencer.RequireSnapshot();
                    }
                    else
                    {
                        Sequencer.CatchUpFailed();
                    }
                }));
            }
        }

        private void RequestSnapshot()
        {
            snapshotInFlight = true;
            nextSnapshotTry = now + 3;
            StartCoroutine(Rest.FetchSnapshot(LoadSnapshot, status =>
            {
                snapshotInFlight = false;
                if (status == 404)
                {
                    deltaUnsupported = true;
                    Debug.Log("[Twin] 서버가 트윈 동기화 API를 제공하지 않음 → 레거시 토픽 사용");
                }
            }));
        }

        private void LoadSnapshot(TwinSnapshot snapshot)
        {
            snapshotInFlight = false;
            if (DemoActive) return;
            ResetTwin();
            deltaMode = true;
            State.AutoPrune = false;
            SyncAdapter.LoadSnapshot(snapshot);
            Sequencer.LoadSnapshot(snapshot.seq);
            int count = snapshot.entities != null ? snapshot.entities.Length : 0;
            Debug.Log($"[Twin] 스냅샷 적용 seq={snapshot.seq} 엔티티 {count}개");
        }

        private void ResetTwin()
        {
            Timeline.Clear();
            State.Clear();
            Analytics.Reset();
            Heatmap.Clear();
            rcaCache.Clear();
            lastHeatTick = double.NaN;
        }

        private void OnTimelineRebuilt()
        {
            Analytics.Reset();
            rcaCache.Clear();
        }

        private void UpdateHeatmap()
        {
            if (Timeline.Mode != TimelineMode.Live)
            {
                lastHeatTick = double.NaN;
                return;
            }
            if (!double.IsNaN(lastHeatTick))
            {
                double dt = Math.Min(1.0, now - lastHeatTick);
                Heatmap.Accumulate(State, dt);
                Heatmap.Decay(dt);
            }
            lastHeatTick = now;
        }

        private void UpdateVisuals()
        {
            if (now < nextVisual) return;
            nextVisual = now + 0.5;
            double t = ViewTime;
            foreach (var kv in vehicles)
            {
                if (State.Vehicles.TryGetValue(kv.Key, out var v)) kv.Value.SetStale(State.IsStale(v, t));
            }
            foreach (var kv in equipments)
            {
                if (!State.Equipments.TryGetValue(kv.Key, out var e)) continue;
                kv.Value.SetStale(State.IsStale(e, t));
                var oee = Analytics.Oee(kv.Key, t);
                kv.Value.SetExtra(oee.Availability > 0 ? $"OEE {oee.Oee * 100:0}%" : null);
            }
        }

        private void MoveVehicles(float dt)
        {
            spacing.Gap = VehicleSpacing.DefaultGap * scale;
            spacing.Clear();
            moving.Clear();
            foreach (var marker in vehicles.Values)
            {
                if (marker == null) continue;
                var p = marker.Position;
                spacing.Add(p.x, p.z, !marker.Stale);
                moving.Add(marker);
            }
            float teleport = VehicleSpacing.TeleportDistance * scale;
            for (int i = 0; i < moving.Count; i++)
            {
                var marker = moving[i];
                var p = marker.Position;
                var target = marker.Target;
                float far = new Vector2(target.x - p.x, target.z - p.z).magnitude;
                if (far > teleport && spacing.IsFree(i, target.x, target.z))
                {
                    spacing.Place(i, target.x, target.z);
                    marker.Teleport(target);
                    continue;
                }
                var next = marker.Propose(dt);
                bool reached;
                if (marker.Stale || marker.Released)
                {
                    spacing.Place(i, next.x, next.z);
                    reached = true;
                }
                else
                {
                    reached = spacing.Step(i, next.x, next.z);
                }
                marker.Commit(new Vector3(spacing.X(i), next.y, spacing.Y(i)), !reached, dt);
            }
        }

        private void HandleInput()
        {
            if (TwinInput.KeyDown(TwinKey.Escape))
            {
                GUIUtility.keyboardControl = 0;
                Select(null);
                SelectEquipment(null);
            }
            if (TwinInput.TypingInGui) return;
            if (TwinInput.KeyDown(TwinKey.H)) HudVisible = !HudVisible;
            if (TwinInput.KeyDown(TwinKey.Space))
            {
                if (Timeline.Mode == TimelineMode.Live) Timeline.Seek(now - 1);
                Timeline.Paused = !Timeline.Paused;
            }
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
                var vm = hit.collider.GetComponentInParent<VehicleMarker>();
                var em = vm == null ? hit.collider.GetComponentInParent<EquipmentMarker>() : null;
                Select(vm != null ? vm.TagId : null);
                SelectEquipment(em != null ? em.EquipId : null);
            }
            else
            {
                Select(null);
                SelectEquipment(null);
            }
        }

        public void Select(string tagId)
        {
            if (SelectedTag != null && vehicles.TryGetValue(SelectedTag, out var prev)) prev.SetSelected(false);
            SelectedTag = tagId != null && vehicles.ContainsKey(tagId) ? tagId : null;
            if (SelectedTag != null) vehicles[SelectedTag].SetSelected(true);
            else if (rig != null) rig.Follow = null;
        }

        public void SelectEquipment(string equipId)
        {
            if (SelectedEquip != null && equipments.TryGetValue(SelectedEquip, out var prev)) prev.SetSelected(false);
            SelectedEquip = equipId != null && equipments.ContainsKey(equipId) ? equipId : null;
            if (SelectedEquip != null) equipments[SelectedEquip].SetSelected(true);
        }

        public IReadOnlyList<CauseHypothesis> Diagnose(string equipId)
        {
            if (string.IsNullOrEmpty(equipId)) return Array.Empty<CauseHypothesis>();
            if (now - rcaAt > 1)
            {
                rcaCache.Clear();
                rcaAt = now;
            }
            if (!rcaCache.TryGetValue(equipId, out var list))
            {
                list = Rca.Analyze(State, Analytics, equipId, ViewTime);
                rcaCache[equipId] = list;
            }
            return list;
        }

        public string FocusEquipment()
        {
            if (SelectedEquip != null) return SelectedEquip;
            for (int i = 0; i < State.Alarms.Count; i++)
            {
                var src = State.Alarms[i].Source;
                if (src != null && State.Equipments.ContainsKey(src)) return src;
            }
            foreach (var e in State.Equipments.Values)
            {
                if (e.Status == "ALARM") return e.EquipId;
            }
            return null;
        }

        public WhatIfScenario BaselineScenario()
        {
            double jph = Analytics.ThroughputPerHour(ViewTime);
            double interval = jph > 1 ? 3600.0 / jph : 7.0;
            double ng = State.OkCount + State.NgCount >= 10 ? State.NgRate : 0.3;
            var sc = WhatIfScenario.FromAnalytics(Analytics, interval, ng);
            double sum = 0;
            int sampled = 0;
            for (int i = 0; i < LineAnalytics.MainZones.Length; i++)
            {
                if (Analytics.StageSampleCount(LineAnalytics.MainZones[i]) == 0) continue;
                sum += sc.CycleSeconds[i];
                sampled++;
            }
            if (sampled > 0)
            {
                for (int i = 0; i < LineAnalytics.MainZones.Length; i++)
                {
                    if (Analytics.StageSampleCount(LineAnalytics.MainZones[i]) == 0) sc.CycleSeconds[i] = sum / sampled;
                }
            }
            sc.HorizonSeconds = 2 * 3600;
            return sc;
        }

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
                nextCommands = 0;
                deltaUnsupported = false;
                if (stomp != null && stomp.State != StompClient.ConnectionState.Connected) stomp.Reconnect();
                if (!DemoActive && !deltaMode) StartCoroutine(Rest.FetchEquipments(LoadEquipmentViews));
            }));
        }

        public void Logout()
        {
            Rest.Logout();
            CommandViews = Array.Empty<TwinCommandView>();
            if (deltaMode)
            {
                deltaMode = false;
                Sequencer.RequireSnapshot();
            }
        }

        public void RefreshKpi()
        {
            if (Rest.LoggedIn) StartCoroutine(Rest.FetchKpi());
        }

        public void RequestCommand(string equipId, string command, string reason)
        {
            if (CommandBusy) return;
            CommandBusy = true;
            StartCoroutine(Rest.RequestCommand(equipId, command, reason,
                v => CommandDone($"요청 등록 {v?.id} ({v?.status}) · 다른 관리자 승인 필요"), CommandFailed));
        }

        public void ApproveCommand(string id)
        {
            if (CommandBusy) return;
            CommandBusy = true;
            StartCoroutine(Rest.ApproveCommand(id, v => CommandDone($"승인 {v?.id} → {v?.status}"), CommandFailed));
        }

        public void RejectCommand(string id, string reason)
        {
            if (CommandBusy) return;
            CommandBusy = true;
            StartCoroutine(Rest.RejectCommand(id, reason, v => CommandDone($"반려 {v?.id} → {v?.status}"), CommandFailed));
        }

        private void CommandDone(string message)
        {
            CommandBusy = false;
            CommandMessage = message;
            nextCommands = 0;
        }

        private void CommandFailed(string message)
        {
            CommandBusy = false;
            CommandMessage = message;
            nextCommands = 0;
        }

        private void LoadEquipmentViews(EquipmentView[] views)
        {
            if (DemoActive || deltaMode) return;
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
            stomp.Subscribe(DeltaTopic, OnDelta);
        }

        private void LogLiveCounts()
        {
            if (now < nextCountLog) return;
            nextCountLog = now + CountLogSeconds;
            if (liveCounts.Count == 0) return;
            var parts = new List<string>();
            foreach (var kv in liveCounts) parts.Add($"{kv.Key}={kv.Value}");
            Debug.Log($"[Twin] 실시간 수신 누계 {string.Join(", ", parts)} / 차량 {State.Vehicles.Count}대 / {SyncLabel}");
        }

        private void OnStompConnected()
        {
            Debug.Log($"[Twin] STOMP 연결: {stomp.Url}");
            if (Options.Mode != FeedMode.Demo && DemoActive) StopDemo();
            Sequencer.RequireSnapshot();
            nextSnapshotTry = 0;
            if (Rest.LoggedIn && !deltaMode) StartCoroutine(Rest.FetchEquipments(LoadEquipmentViews));
        }

        private void OnDelta(string body)
        {
            if (DemoActive || deltaUnsupported) return;
            TwinDeltaFrame frame;
            try
            {
                frame = JsonUtility.FromJson<TwinDeltaFrame>(body);
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"[Twin] 델타 파싱 실패: {e.Message}");
                return;
            }
            if (frame == null) return;
            Sequencer.Offer(frame, now);
            liveCounts["delta"] = liveCounts.TryGetValue("delta", out var n) ? n + 1 : 1;
        }

        private void OnLive<T>(string topic, string body) where T : class
        {
            if (DemoActive) return;
            liveCounts[topic] = liveCounts.TryGetValue(topic, out var n) ? n + 1 : 1;
            if (deltaMode) return;
            var msg = JsonUtility.FromJson<T>(body);
            if (msg == null) return;
            Timeline.Ingest(msg, now);
        }

        private void StartDemo()
        {
            if (demo != null) return;
            deltaMode = false;
            Sequencer.RequireSnapshot();
            ResetTwin();
            demo = new DemoFeed();
            Debug.Log("[Twin] 데모 피드 시작");
        }

        private void StopDemo()
        {
            if (demo == null) return;
            demo = null;
            ResetTwin();
            Sequencer.RequireSnapshot();
            nextSnapshotTry = 0;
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
                if (v.TagId == SelectedTag) marker.SetSelected(true);
            }
            marker.Apply(v, FactoryBuilder.ToWorld(v.X, v.Y, scale), created);
        }

        private void OnVehicleRemoved(string tagId)
        {
            if (!vehicles.TryGetValue(tagId, out var marker)) return;
            vehicles.Remove(tagId);
            if (tagId == SelectedTag && Timeline.Mode == TimelineMode.Live) Select(null);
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