using System;
using System.Collections.Generic;
using System.Text;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    [RequireComponent(typeof(FactoryTwin))]
    public sealed class TwinHud : MonoBehaviour
    {
        private const float LeftWidth = 300f;
        private const float RightWidth = 330f;
        private const float InsightWidth = 370f;
        private const float Margin = 10f;
        private static readonly double[] Speeds = { 1, 2, 5, 10 };
        private static readonly string[] SpeedLabels = { "1x", "2x", "5x", "10x" };
        private static readonly string[] StageNames = { "차체", "도장", "의장", "검사" };

        private static readonly List<Rect> panels = new List<Rect>();
        private static float uiScale = 1f;

        private FactoryTwin twin;
        private string user;
        private string password = "";
        private string reason = "현장 확인";
        private int insightTab;
        private WhatIfScenario baseline;
        private WhatIfScenario scenario;
        private WhatIfResult baseResult;
        private WhatIfResult scenarioResult;
        private string whatIfError;
        private GUIStyle panelStyle, labelStyle, titleStyle, smallStyle;
        private Texture2D panelTexture;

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
            if (twin == null || twin.State == null || twin.Options == null || twin.Timeline == null) return;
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

            float statusH = 330f;
            Panel(new Rect(Margin, Margin, LeftWidth, statusH), DrawStatus);
            Panel(new Rect(Margin, Margin * 2 + statusH, LeftWidth, 40f + 22f * twin.State.Equipments.Count), DrawEquipments);

            Panel(new Rect(Margin * 2 + LeftWidth, Margin, InsightWidth, 440f), DrawInsights);

            float alarmH = 50f + 20f * Mathf.Max(1, twin.State.Alarms.Count);
            float restH = twin.Rest.LoggedIn ? 250f : 170f;
            float rx = w - RightWidth - Margin;
            Panel(new Rect(rx, Margin, RightWidth, alarmH), DrawAlarms);
            Panel(new Rect(rx, Margin * 2 + alarmH, RightWidth, restH), DrawRest);
            if (twin.Rest.LoggedIn && !twin.DemoActive)
            {
                Panel(new Rect(rx, Margin * 3 + alarmH + restH, RightWidth, 270f), DrawCommands);
            }

            float timelineY = h - 34f - Margin * 2 - 48f;
            Panel(new Rect(Margin, timelineY, w - Margin * 2, 48f), DrawTimeline);

            var selected = twin.SelectedVehicle;
            if (selected != null) Panel(new Rect(w / 2f - 200f, timelineY - 170f, 400f, 160f), () => DrawSelected(selected));

            Panel(new Rect(Margin, h - 34f - Margin, w - Margin * 2, 34f), () => GUILayout.Label(
                "우클릭 드래그: 회전 · 휠클릭 드래그/WASD: 이동 · Q/E: 좌우 회전 · 휠: 줌 · 1/2/3: 전경/평면/검사·수리 · " +
                "좌클릭: 차량/설비 선택 · F: 추적 · Space: 재생 일시정지 · Esc: 해제 · H: HUD", smallStyle));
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
            double t = twin.ViewTime;
            GUILayout.Label("Smart Tag MES-Lite 디지털트윈", titleStyle);

            string src = twin.SourceLabel;
            string color = src.StartsWith("LIVE", StringComparison.Ordinal) ? "#66ee88" : twin.DemoActive ? "#ffcc55" : "#ff8866";
            GUILayout.Label($"데이터: <b><color={color}>{src}</color></b>", labelStyle);
            GUILayout.Label($"동기화: {twin.SyncLabel}", smallStyle);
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
            int stale = s.CountStaleVehicles(t);
            int lowBattery = s.CountLowBatteryTags();
            GUILayout.Label($"차량 <b>{s.Vehicles.Count}</b>대" +
                            (stale > 0 ? $" · <color=#bb99ff>STALE {stale}</color>" : "") +
                            (lowBattery > 0 ? $" · <color=#ffcc55>저배터리 {lowBattery}</color>" : ""), labelStyle);
            GUILayout.Label(sb.ToString(), smallStyle);

            GUILayout.Space(4);
            GUILayout.Label(
                $"판정 OK <color=#66ee88><b>{s.OkCount}</b></color> · NG <color=#ff6666><b>{s.NgCount}</b></color> · " +
                $"NG율 <b>{s.NgRate * 100:0.0}%</b>", labelStyle);
            GUILayout.Label($"수리 대기 <color=#ff8888><b>{s.PendingRepairCount}</b></color>대", labelStyle);
            GUILayout.Label("판정 통계는 타임라인 기록 구간 기준", smallStyle);
        }

        private void DrawEquipments()
        {
            GUILayout.Label("설비", titleStyle);
            double t = twin.ViewTime;
            foreach (var e in twin.State.Equipments.Values)
            {
                bool stale = twin.State.IsStale(e, t);
                string c = stale ? "#bb99ff" : e.Status == "RUN" ? "#66ee88" : e.Status == "ALARM" ? "#ff5555" : "#aaaaaa";
                var oee = twin.Analytics.Oee(e.EquipId, t);
                string oeeText = oee.Availability > 0 ? $" · OEE {oee.Oee * 100:0}%" : "";
                string sel = e.EquipId == twin.SelectedEquip ? "▶ " : "";
                GUILayout.Label($"{sel}{e.EquipId}  <color={c}><b>{(stale ? "STALE" : e.Status)}</b></color>  #{e.Counter}{oeeText}", labelStyle);
            }
        }

        private void DrawInsights()
        {
            insightTab = GUILayout.Toolbar(insightTab, new[] { "라인 분석", "원인 진단", "What-if" });
            GUILayout.Space(4);
            switch (insightTab)
            {
                case 0:
                    DrawAnalytics();
                    break;
                case 1:
                    DrawRca();
                    break;
                default:
                    DrawWhatIf();
                    break;
            }
        }

        private void DrawAnalytics()
        {
            var a = twin.Analytics;
            double t = twin.ViewTime;
            GUILayout.Label("라인 성과 (실시간 산출)", titleStyle);
            double ngRate = a.RecentNgRate(t, 600, out var topDefect);
            GUILayout.Label($"처리량 <b>{a.ThroughputPerHour(t):0.0}</b> JPH · 완료 {a.Completed}대", labelStyle);
            GUILayout.Label($"평균 리드타임 <b>{Duration(a.AvgLeadTime)}</b> · 직행률 <b>{a.FirstPassQuality() * 100:0.0}%</b>", labelStyle);
            GUILayout.Label($"최근 10분 NG율 <b>{ngRate * 100:0.0}%</b>{(string.IsNullOrEmpty(topDefect) ? "" : " · 최다 결함 " + topDefect)}", labelStyle);

            GUILayout.Space(4);
            string bottleneck = a.Bottleneck();
            GUILayout.Label("공정 체류시간 (표본)", labelStyle);
            for (int i = 0; i < LineAnalytics.MainZones.Length; i++)
            {
                string z = LineAnalytics.MainZones[i];
                bool bn = z == bottleneck;
                string label = $"{StageNames[i]} {z}";
                GUILayout.Label($"{(bn ? "<color=#ff8866><b>" : "")}{label}  {a.StageSeconds(z):0.0}s ({a.StageSampleCount(z)}){(bn ? "  ← 병목</b></color>" : "")}", smallStyle);
            }
            GUILayout.Label(bottleneck == null ? "병목: 표본 부족" : $"병목 공정: <b><color=#ff8866>{bottleneck}</color></b>", labelStyle);

            GUILayout.Space(6);
            bool heat = GUILayout.Toggle(twin.HeatmapVisible, " 체류 히트맵 표시 (반감기 2분)");
            if (heat != twin.HeatmapVisible) twin.HeatmapVisible = heat;
            GUILayout.Label("OEE = 가동률 × 성능(이상 사이클 " + a.IdealCycleSeconds.ToString("0") + "s) × 품질", smallStyle);
        }

        private void DrawRca()
        {
            string equipId = twin.FocusEquipment();
            GUILayout.Label("알람 원인 진단", titleStyle);
            if (equipId == null)
            {
                GUILayout.Label("설비를 클릭하거나 알람이 발생하면 원인 가설을 순위화합니다.", smallStyle);
                return;
            }
            GUILayout.Label($"대상 <b>{equipId}</b>{(twin.SelectedEquip == null ? " (최근 알람 기준)" : " (선택 설비)")}", labelStyle);
            var list = twin.Diagnose(equipId);
            if (list.Count == 0)
            {
                GUILayout.Label("유의미한 가설이 없습니다.", smallStyle);
                return;
            }
            int shown = 0;
            foreach (var hyp in list)
            {
                if (shown++ >= 4) break;
                int pct = Mathf.RoundToInt((float)hyp.Score * 100f);
                string c = hyp.Score >= 0.6 ? "#ff8866" : hyp.Score >= 0.3 ? "#ffcc55" : "#88bbff";
                GUILayout.Label($"<color={c}><b>{Bar(hyp.Score)} {pct}%</b></color> [{hyp.Code}] {hyp.Title}", labelStyle);
                GUILayout.Label(Trim(hyp.Evidence, 110), smallStyle);
            }
        }

        private void DrawWhatIf()
        {
            GUILayout.Label("What-if 시뮬레이션 (이산사건, 2시간)", titleStyle);
            if (baseline == null || GUILayout.Button("현재 라인으로 기준선 갱신"))
            {
                baseline = twin.BaselineScenario();
                scenario = baseline.Clone();
                baseResult = null;
                scenarioResult = null;
            }
            GUILayout.Label($"기준선: 도착 {baseline.ArrivalInterval:0.0}s · 검사 {baseline.CycleSeconds[3]:0.0}s · NG {baseline.NgRate * 100:0}% · 버퍼 {baseline.BufferCapacity}", smallStyle);

            scenario.ArrivalInterval = Slider("도착 간격", scenario.ArrivalInterval, 3, 20, "0.0s");
            scenario.CycleSeconds[3] = Slider("검사 사이클", scenario.CycleSeconds[3], 3, 30, "0.0s");
            scenario.NgRate = Slider("NG율", scenario.NgRate * 100, 0, 60, "0'%'") / 100.0;
            scenario.BufferCapacity = Mathf.RoundToInt((float)Slider("공정 버퍼", scenario.BufferCapacity, 1, 6, "0"));

            if (GUILayout.Button("시뮬레이션 실행 (기준선 vs 시나리오)"))
            {
                try
                {
                    baseResult = WhatIfSimulator.Run(baseline);
                    scenarioResult = WhatIfSimulator.Run(scenario);
                    whatIfError = null;
                }
                catch (Exception e)
                {
                    whatIfError = e.Message;
                }
            }
            if (whatIfError != null) GUILayout.Label($"<color=#ff9988>{whatIfError}</color>", smallStyle);
            if (baseResult == null || scenarioResult == null) return;
            GUILayout.Label($"처리량 {baseResult.ThroughputPerHour:0.0} → <b>{scenarioResult.ThroughputPerHour:0.0}</b> JPH {Delta(baseResult.ThroughputPerHour, scenarioResult.ThroughputPerHour, true)}", labelStyle);
            GUILayout.Label($"리드타임 {Duration(baseResult.AvgLeadTime)} → <b>{Duration(scenarioResult.AvgLeadTime)}</b> {Delta(baseResult.AvgLeadTime, scenarioResult.AvgLeadTime, false)}", labelStyle);
            GUILayout.Label($"평균 WIP {baseResult.AvgWip:0.0} → <b>{scenarioResult.AvgWip:0.0}</b> · 재작업 {scenarioResult.Reworked} · 투입대기 {scenarioResult.ArrivalBacklog}", labelStyle);
            GUILayout.Label($"병목 {baseResult.Bottleneck ?? "-"} → <b>{scenarioResult.Bottleneck ?? "-"}</b>", labelStyle);
        }

        private double Slider(string label, double value, double min, double max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, smallStyle, GUILayout.Width(70));
            float v = GUILayout.HorizontalSlider((float)value, (float)min, (float)max, GUILayout.Width(200));
            GUILayout.Label(v.ToString(format), smallStyle, GUILayout.Width(50));
            GUILayout.EndHorizontal();
            return v;
        }

        private void DrawTimeline()
        {
            var tl = twin.Timeline;
            bool live = tl.Mode == TimelineMode.Live;
            GUILayout.BeginHorizontal();
            GUI.color = live ? new Color(0.5f, 1f, 0.6f) : Color.white;
            if (GUILayout.Button(live ? "● LIVE" : "LIVE로", GUILayout.Width(70))) tl.GoLive();
            GUI.color = Color.white;
            if (GUILayout.Button(!live && tl.Paused ? "▶" : "❚❚", GUILayout.Width(36)))
            {
                if (live)
                {
                    tl.Seek(twin.Now - 1);
                    tl.Paused = true;
                }
                else
                {
                    if (tl.Paused && tl.Playhead >= tl.End) tl.SeekFraction(0);
                    tl.Paused = !tl.Paused;
                }
            }
            int speed = Array.IndexOf(Speeds, tl.Speed);
            int nextSpeed = GUILayout.Toolbar(Math.Max(0, speed), SpeedLabels, GUILayout.Width(170));
            if (nextSpeed != speed) tl.Speed = Speeds[nextSpeed];

            GUILayout.BeginVertical();
            GUILayout.Space(8);
            float frac = (float)tl.Fraction;
            float f = GUILayout.HorizontalSlider(frac, 0f, 1f);
            GUILayout.EndVertical();
            if (Mathf.Abs(f - frac) > 0.0005f && tl.End > tl.Start) tl.SeekFraction(f);

            string pos = live ? "실시간" : $"-{Duration(tl.End - tl.Playhead)}{(tl.Paused ? " 일시정지" : "")}";
            GUILayout.Label($"{pos} · 기록 {Duration(tl.End - tl.Start)} ({tl.Count:N0}건)", smallStyle, GUILayout.Width(220));
            GUILayout.EndHorizontal();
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
                int ago = (int)Math.Max(0, twin.ViewTime - a.ReceivedAt);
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
                    if (rest.KpiAt.HasValue) GUILayout.Label($"{rest.KpiAt.Value:HH:mm:ss} 기준 · {rest.Username}", smallStyle);
                }
                GUILayout.BeginHorizontal();
                GUI.enabled = !rest.Busy;
                if (GUILayout.Button("갱신")) twin.RefreshKpi();
                GUI.enabled = true;
                if (GUILayout.Button("로그아웃")) twin.Logout();
                GUILayout.EndHorizontal();
            }
            if (twin.DemoActive) GUILayout.Label("데모 중에는 KPI 자동 갱신과 명령을 멈춥니다", smallStyle);
            if (!string.IsNullOrEmpty(rest.LastError)) GUILayout.Label($"<color=#ff9988>{rest.LastError}</color>", smallStyle);
        }

        private void DrawCommands()
        {
            GUILayout.Label("설비 명령 (2인 승인)", titleStyle);
            string equipId = twin.SelectedEquip;
            GUILayout.Label(equipId == null ? "설비를 클릭해 대상을 선택하세요" : $"대상 <b>{equipId}</b> · 스택램프 레지스터 40010", smallStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("사유", smallStyle, GUILayout.Width(36));
            reason = GUILayout.TextField(reason ?? "", 80);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = equipId != null && !twin.CommandBusy;
            if (GUILayout.Button("램프 ON 요청")) twin.RequestCommand(equipId, "LAMP_ON", reason);
            if (GUILayout.Button("램프 OFF 요청")) twin.RequestCommand(equipId, "LAMP_OFF", reason);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(twin.CommandMessage)) GUILayout.Label(Trim(twin.CommandMessage, 90), smallStyle);

            int shown = 0;
            var list = twin.CommandViews;
            for (int i = 0; i < list.Length && shown < 4; i++, shown++)
            {
                var c = list[i];
                string color = c.status == "PENDING" ? "#ffcc55" : c.status == "EXECUTED" ? "#66ee88" : "#ff8866";
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<color={color}><b>{c.status}</b></color> {c.equipId} {c.command} · {c.requestedBy}", smallStyle);
                if (c.status == "PENDING" && c.requestedBy != twin.Rest.Username)
                {
                    GUI.enabled = !twin.CommandBusy;
                    if (GUILayout.Button("승인", GUILayout.Width(44))) twin.ApproveCommand(c.id);
                    if (GUILayout.Button("반려", GUILayout.Width(44))) twin.RejectCommand(c.id, reason);
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
            }
            if (list.Length == 0) GUILayout.Label("명령 이력 없음", smallStyle);
        }

        private void DrawSelected(VehicleState v)
        {
            var zone = FactoryLayout.FindZone(v.ZoneId);
            double t = twin.ViewTime;
            bool stale = twin.State.IsStale(v, t);
            GUILayout.Label((v.Ng ? "<color=#ff6666>■</color> " : "") + v.DisplayName + (stale ? " <color=#bb99ff>STALE</color>" : ""), titleStyle);
            string tag = $"태그 {v.TagId}";
            if (twin.State.Tags.TryGetValue(v.TagId, out var th)) tag += $" · 배터리 {th.Battery:0}% · {th.Temperature:0.0}℃";
            GUILayout.Label($"{tag} · VIN {(string.IsNullOrEmpty(v.Vin) ? "미매핑" : v.Vin)}", labelStyle);
            GUILayout.Label($"위치 ({v.X:0.0}, {v.Y:0.0}) m · {(zone != null ? zone.Name + " " + zone.ZoneId : v.ZoneId)} · 신호 {Duration(t - v.LastSeen)} 전", labelStyle);
            string judge = v.Ng ? $"<color=#ff6666><b>NG {v.DefectCode}</b></color> → 수리 후 재검사 대기"
                : v.LastResult == "OK" ? "<color=#66ee88><b>OK</b></color>" : "미검사";
            double eta = twin.Analytics.EtaSeconds(v, t);
            string etaText = double.IsNaN(eta) || eta <= 0 ? "" : $" · 완료 예상 {Duration(eta)}";
            GUILayout.Label($"판정 {judge}{(string.IsNullOrEmpty(v.TerminalId) ? "" : " · 단말 " + v.TerminalId)}{etaText}", labelStyle);
            GUILayout.Label("F: 카메라 추적 · Esc: 선택 해제", smallStyle);
        }

        private static string Bar(double score)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt((float)score * 10f), 0, 10);
            return new string('█', n) + new string('░', 10 - n);
        }

        private static string Delta(double before, double after, bool higherBetter)
        {
            if (before <= 0 || double.IsNaN(before) || double.IsNaN(after)) return "";
            double pct = (after - before) / before * 100;
            if (Math.Abs(pct) < 0.5) return "<color=#8899aa>(±0%)</color>";
            bool good = higherBetter ? pct > 0 : pct < 0;
            return $"<color={(good ? "#66ee88" : "#ff8866")}>({pct:+0;-0}%)</color>";
        }

        private static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) return "-";
            if (seconds < 60) return $"{seconds:0}s";
            if (seconds < 3600) return $"{(int)(seconds / 60)}m {(int)(seconds % 60):00}s";
            return $"{(int)(seconds / 3600)}h {(int)(seconds % 3600 / 60):00}m";
        }

        private static string Trim(string s, int max) =>
            string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 1) + "…";
    }
}