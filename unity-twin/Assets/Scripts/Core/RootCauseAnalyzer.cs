using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmartFactory.Twin.Core
{
    public sealed class CauseHypothesis
    {
        public CauseHypothesis(string code, double score, string title, string evidence)
        {
            Code = code;
            Score = score;
            Title = title;
            Evidence = evidence;
        }

        public string Code { get; }
        public double Score { get; }
        public string Title { get; }
        public string Evidence { get; }
    }

    public sealed class RootCauseAnalyzer
    {
        public double Lookback { get; set; } = 180;
        public int WipHigh { get; set; } = 3;
        public int RepeatThreshold { get; set; } = 3;
        public double RepeatWindow { get; set; } = 900;
        public double NgWindow { get; set; } = 600;

        public IReadOnlyList<CauseHypothesis> Analyze(TwinState state, LineAnalytics analytics, string equipId, double now)
        {
            var result = new List<CauseHypothesis>();
            if (state == null || analytics == null || string.IsNullOrEmpty(equipId)) return result;
            state.Equipments.TryGetValue(equipId, out var target);
            var def = FactoryLayout.FindEquipment(equipId);
            int index = IndexOf(equipId);

            if (target != null && state.IsStale(target, now))
            {
                string age = double.IsNaN(target.LastSeen) ? "미수신" : F0(now - target.LastSeen) + "s";
                result.Add(new CauseHypothesis("DATA", 0.65, "데이터 품질 저하 (통신·센서 점검)",
                    "품질 " + target.Quality + ", 마지막 수신 " + age));
            }

            if (target != null && target.Status == "ALARM")
            {
                result.Add(new CauseHypothesis("SELF", 0.5, "설비 자체 이상 (PLC 알람)", equipId + " 상태 ALARM"));
            }
            else
            {
                var own = LastDown(analytics, equipId, now - Lookback);
                if (own.HasValue)
                {
                    double recency = 1 - Math.Min(1, (now - own.Value.Time) / Lookback);
                    result.Add(new CauseHypothesis("SELF", 0.3 + 0.2 * recency, "설비 자체 이상 (최근 알람, 복구됨)",
                        Evidence(own, false, target, now) + ", 현재 " + (target?.Status ?? "?")));
                }
            }

            for (int i = 0; i < FactoryLayout.Equipments.Length; i++)
            {
                if (i == index) continue;
                var other = FactoryLayout.Equipments[i].EquipId;
                var last = LastDown(analytics, other, now - Lookback);
                bool downNow = state.Equipments.TryGetValue(other, out var os) && os.Status == "ALARM";
                if (!last.HasValue && !downNow) continue;
                double recency = last.HasValue ? 1 - Math.Min(1, (now - last.Value.Time) / Lookback) : 0.5;
                double proximity = 1.0 / Math.Max(1, Math.Abs(i - index));
                if (i < index)
                {
                    result.Add(new CauseHypothesis("STARVED", 0.35 + 0.4 * recency * proximity,
                        "상류 " + other + " 정지 → 공급 부족(Starved)", Evidence(last, downNow, os, now)));
                }
                else
                {
                    result.Add(new CauseHypothesis("BLOCKED", 0.3 + 0.4 * recency * proximity,
                        "하류 " + other + " 정지 → 배출 차단(Blocked)", Evidence(last, downNow, os, now)));
                }
            }

            if (def != null)
            {
                var zone = FactoryLayout.FindZone(def.ProcessCode);
                int wip = zone == null ? 0 : state.CountInZone(zone.ZoneId);
                if (wip >= WipHigh)
                {
                    result.Add(new CauseHypothesis("WIP", Math.Min(0.75, 0.3 + 0.08 * wip), "재공 누적 " + wip + "대 (사이클 지연)",
                        zone.Name + " 평균 체류 " + F0(analytics.StageSeconds(zone.ZoneId)) + "s"));
                }
                if (zone != null && analytics.Bottleneck() == zone.ZoneId)
                {
                    result.Add(new CauseHypothesis("BOTTLENECK", 0.45, "라인 병목 공정",
                        zone.Name + " 체류 " + F0(analytics.StageSeconds(zone.ZoneId)) + "s (최대)"));
                }
            }

            double ngRate = analytics.RecentNgRate(now, NgWindow, out var topDefect);
            if (def != null && def.ProcessCode == "INSP" && ngRate >= 0.25)
            {
                result.Add(new CauseHypothesis("QUALITY", 0.3 + 0.5 * Math.Min(1, ngRate),
                    "품질 이상 동반 (최근 NG " + F0(ngRate * 100) + "%)", "주요 결함 " + (topDefect ?? "-")));
            }

            int repeats = analytics.RecentTransitions(equipId, "ALARM", now - RepeatWindow);
            if (repeats >= RepeatThreshold)
            {
                result.Add(new CauseHypothesis("REPEAT", Math.Min(0.9, 0.4 + 0.1 * repeats),
                    "반복 알람 " + repeats + "회 → 예지보전 점검 권장", "최근 " + F0(RepeatWindow / 60) + "분"));
            }

            result.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(a.Code, b.Code));
            return result;
        }

        private static StatusTransition? LastDown(LineAnalytics analytics, string equipId, double since)
        {
            StatusTransition? last = null;
            foreach (var t in analytics.Transitions)
            {
                if (t.EquipId == equipId && t.Time >= since && t.To != "RUN") last = t;
            }
            return last;
        }

        private static string Evidence(StatusTransition? last, bool downNow, EquipmentState state, double now)
        {
            if (last.HasValue) return F0(now - last.Value.Time) + "s 전 " + last.Value.From + "→" + last.Value.To;
            return "현재 " + (state?.Status ?? "?");
        }

        private static int IndexOf(string equipId)
        {
            for (int i = 0; i < FactoryLayout.Equipments.Length; i++)
            {
                if (FactoryLayout.Equipments[i].EquipId == equipId) return i;
            }
            return -1;
        }

        private static string F0(double v) => v.ToString("0", CultureInfo.InvariantCulture);
    }
}