using System;
using System.Collections.Generic;
using System.Text;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>IMGUI 오버레이: 연결 상태·모드, 구역별 차량 수, 판정 통계, 설비, 알람, REST KPI, 선택 차량, 조작법.</summary>
    [RequireComponent(typeof(FactoryTwin))]
    public sealed class TwinHud : MonoBehaviour
    {
        private const float LeftWidth = 300f;
        private const float RightWidth = 330f;
        private const float Margin = 10f;

        private static readonly List<Rect> panels = new List<Rect>();
        private static float uiScale = 1f;

        private FactoryTwin twin;
        private string user;
        private string password = "";
        private GUIStyle panelStyle, labelStyle, titleStyle, smallStyle;
        private Texture2D panelTexture;

        /// <summary>마우스(스크린 좌표, 좌하단 원점)가 HUD 패널 위인지. 카메라·선택 입력이 HUD 를 통과하지 않게 한다.</summary>
        public static bool IsPointerOverHud(Vector2 mouse)
        {
            var p = new Vector2(mouse.x, Screen.height - mouse.y);
            foreach (var r in panels)
            {
                if (r.Contains(p)) return true;
            }
            return false;
        }

        private void Awake()
        {
            twin = GetComponent<FactoryTwin>();
        }

        private void OnDestroy()
        {
            panels.Clear();
            if (panelTexture != null) Destroy(panelTexture);
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            var font = TwinVisuals.Font;
            if (font != null) GUI.skin.font = font;
            // OS 동적 폰트의 기본 크기(32)가 그대로 쓰이지 않도록 기본 컨트롤 크기를 고정한다.
            foreach (var s in new[] { GUI.skin.button, GUI.skin.textField, GUI.skin.toggle, GUI.skin.box, GUI.skin.label })
            {
                s.fontSize = 13;
            }

            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.1f, 0.82f));
            panelTexture.Apply();

            panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8), alignment = TextAnchor.UpperLeft };
            panelStyle.normal.background = panelTexture;
            labelStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13, wordWrap = true };
            labelStyle.normal.textColor = new Color(0.9f, 0.92f, 0.95f);
            titleStyle = new GUIStyle(labelStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            smallStyle = new GUIStyle(labelStyle) { fontSize = 11 };
            smallStyle.normal.textColor = new Color(0.7f, 0.74f, 0.8f);
        }

        private void OnGUI()
        {
            if (twin == null || twin.State == null || twin.Options == null) return;
            EnsureStyles();
            if (user == null) user = twin.Options.Username;

            uiScale = Mathf.Clamp(Screen.height / 900f, 0.75f, 2.5f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            float w = Screen.width / uiScale;
            float h = Screen.height / uiScale;
            if (Event.current.type == EventType.Layout) panels.Clear();

            if (!twin.HudVisible)
            {
                Panel(new Rect(Margin, h - 34f - Margin, 200f, 34f), () => GUILayout.Label("H: HUD 표시", smallStyle));
                return;
            }

            float statusH = 300f;
            Panel(new Rect(Margin, Margin, LeftWidth, statusH), DrawStatus);
            Panel(new Rect(Margin, Margin * 2 + statusH, LeftWidth, 40f + 22f * twin.State.Equipments.Count), DrawEquipments);

            float alarmH = 50f + 20f * Mathf.Max(1, twin.State.Alarms.Count);
            Panel(new Rect(w - RightWidth - Margin, Margin, RightWidth, alarmH), DrawAlarms);
            Panel(new Rect(w - RightWidth - Margin, Margin * 2 + alarmH, RightWidth, twin.Rest.LoggedIn ? 250f : 170f), DrawRest);

            var selected = twin.SelectedVehicle;
            if (selected != null) Panel(new Rect(w / 2f - 190f, h - 190f, 380f, 140f), () => DrawSelected(selected));

            Panel(new Rect(Margin, h - 34f - Margin, w - Margin * 2, 34f), () => GUILayout.Label(
                "우클릭 드래그: 회전 · 휠클릭 드래그/WASD: 이동 · Q/E: 좌우 회전 · 휠: 줌 · 1/2/3: 전경/평면/검사·수리 · " +
                "좌클릭: 차량 선택 · F: 추적 · Esc: 해제 · H: HUD", smallStyle));
        }

        private void Panel(Rect r, Action content)
        {
            if (Event.current.type == EventType.Layout)
            {
                panels.Add(new Rect(r.x * uiScale, r.y * uiScale, r.width * uiScale, r.height * uiScale));
            }
            GUILayout.BeginArea(r, GUIContent.none, panelStyle);
            content();
            GUILayout.EndArea();
        }

        private void DrawStatus()
        {
            var s = twin.State;
            GUILayout.Label("Smart Tag MES-Lite 디지털트윈", titleStyle);

            string src = twin.SourceLabel;
            string color = src.StartsWith("LIVE", StringComparison.Ordinal) ? "#66ee88" : twin.DemoActive ? "#ffcc55" : "#ff8866";
            GUILayout.Label($"데이터: <b><color={color}>{src}</color></b>", labelStyle);
            GUILayout.Label(twin.Options.ServerUrl, smallStyle);
            if (!twin.DemoActive && twin.Stomp != null && twin.Stomp.State != StompClient.ConnectionState.Connected
                && !string.IsNullOrEmpty(twin.Stomp.LastError))
            {
                GUILayout.Label($"<color=#ff9988>{Trim(twin.Stomp.LastError, 60)}</color>", smallStyle);
            }

            var modes = new[] { FeedMode.Auto, FeedMode.Live, FeedMode.Demo };
            int current = Array.IndexOf(modes, twin.Mode);
            int next = GUILayout.Toolbar(current, new[] { "자동", "실시간", "데모" });
            if (next != current) twin.SetMode(modes[next]);

            GUILayout.Space(6);
            var sb = new StringBuilder();
            foreach (var z in FactoryLayout.Zones)
            {
                sb.Append(z.Name).Append(' ').Append(s.CountInZone(z.ZoneId)).Append("대   ");
            }
            GUILayout.Label($"차량 <b>{s.Vehicles.Count}</b>대", labelStyle);
            GUILayout.Label(sb.ToString(), smallStyle);

            GUILayout.Space(4);
            GUILayout.Label(
                $"판정 OK <color=#66ee88><b>{s.OkCount}</b></color> · NG <color=#ff6666><b>{s.NgCount}</b></color> · " +
                $"NG율 <b>{s.NgRate * 100:0.0}%</b>", labelStyle);
            GUILayout.Label($"수리 대기 <color=#ff8888><b>{s.PendingRepairCount}</b></color>대", labelStyle);
            GUILayout.Label("판정 통계는 접속(또는 모드 전환) 이후 수신분 기준", smallStyle);
        }

        private void DrawEquipments()
        {
            GUILayout.Label("설비", titleStyle);
            foreach (var e in twin.State.Equipments.Values)
            {
                string c = e.Status == "RUN" ? "#66ee88" : e.Status == "ALARM" ? "#ff5555" : "#aaaaaa";
                GUILayout.Label($"{e.EquipId}  <color={c}><b>{e.Status}</b></color>  카운터 {e.Counter}", labelStyle);
            }
        }

        private void DrawAlarms()
        {
            GUILayout.Label("알람", titleStyle);
            if (twin.State.Alarms.Count == 0)
            {
                GUILayout.Label("수신된 알람 없음", smallStyle);
                return;
            }
            foreach (var a in twin.State.Alarms)
            {
                string c = a.Level == "CRITICAL" ? "#ff5555" : a.Level == "WARN" ? "#ffcc55" : "#88bbff";
                int ago = (int)Math.Max(0, twin.Now - a.ReceivedAt);
                GUILayout.Label($"<color={c}><b>{a.Level}</b></color> {Trim(a.Message, 34)} <color=#8899aa>{ago}s</color>", smallStyle);
            }
        }

        private void DrawRest()
        {
            var rest = twin.Rest;
            GUILayout.Label("품질 KPI (REST)", titleStyle);
            if (!rest.LoggedIn)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("ID", labelStyle, GUILayout.Width(60));
                user = GUILayout.TextField(user ?? "", 40);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("비밀번호", labelStyle, GUILayout.Width(60));
                password = GUILayout.PasswordField(password, '*', 64);
                GUILayout.EndHorizontal();
                GUI.enabled = !rest.Busy;
                if (GUILayout.Button(rest.Busy ? "로그인 중…" : "로그인 (JWT 발급)")) twin.Login(user, password);
                GUI.enabled = true;
            }
            else
            {
                var k = rest.Kpi;
                if (k == null)
                {
                    GUILayout.Label(rest.Busy ? "조회 중…" : "KPI 없음", smallStyle);
                }
                else
                {
                    GUILayout.Label($"검사 {k.inspected}건 · NG {k.ngCount}건 · NG율 <b>{k.ngRate * 100:0.0}%</b>", labelStyle);
                    GUILayout.Label($"직행률(FPY) <b>{k.firstPassYield * 100:0.0}%</b> ({k.firstPassVehicles}대)", labelStyle);
                    GUILayout.Label($"결함 {k.defects}건 · 수리 완료 {k.repaired}건", labelStyle);
                    GUILayout.Label($"평균 수리 {k.avgRepairMinutes:0.0}분", labelStyle);
                    if (rest.KpiAt.HasValue) GUILayout.Label($"{rest.KpiAt.Value:HH:mm:ss} 기준", smallStyle);
                }
                GUILayout.BeginHorizontal();
                GUI.enabled = !rest.Busy;
                if (GUILayout.Button("갱신")) twin.RefreshKpi();
                GUI.enabled = true;
                if (GUILayout.Button("로그아웃")) rest.Logout();
                GUILayout.EndHorizontal();
            }
            if (twin.DemoActive) GUILayout.Label("데모 중에는 KPI 자동 갱신을 멈춥니다", smallStyle);
            if (!string.IsNullOrEmpty(rest.LastError)) GUILayout.Label($"<color=#ff9988>{rest.LastError}</color>", smallStyle);
        }

        private void DrawSelected(VehicleState v)
        {
            var zone = FactoryLayout.FindZone(v.ZoneId);
            GUILayout.Label(v.Ng ? $"<color=#ff6666>■</color> {v.DisplayName}" : v.DisplayName, titleStyle);
            GUILayout.Label($"태그 {v.TagId} · VIN {(string.IsNullOrEmpty(v.Vin) ? "미매핑" : v.Vin)}", labelStyle);
            GUILayout.Label($"위치 ({v.X:0.0}, {v.Y:0.0}) m · {(zone != null ? zone.Name + " " + zone.ZoneId : v.ZoneId)}", labelStyle);
            string judge = v.Ng ? $"<color=#ff6666><b>NG {v.DefectCode}</b></color> → 수리 후 재검사 대기"
                : v.LastResult == "OK" ? "<color=#66ee88><b>OK</b></color>" : "미검사";
            GUILayout.Label($"판정 {judge}{(string.IsNullOrEmpty(v.TerminalId) ? "" : " · 단말 " + v.TerminalId)}", labelStyle);
            GUILayout.Label("F: 카메라 추적 · Esc: 선택 해제", smallStyle);
        }

        private static string Trim(string s, int max) =>
            string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 1) + "…";
    }
}
