using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public readonly struct OeeResult
    {
        public readonly double Availability;
        public readonly double Performance;
        public readonly double Quality;

        public OeeResult(double availability, double performance, double quality)
        {
            Availability = availability;
            Performance = performance;
            Quality = quality;
        }

        public double Oee => Availability * Performance * Quality;
    }

    public readonly struct StatusTransition
    {
        public readonly double Time;
        public readonly string EquipId;
        public readonly string From;
        public readonly string To;

        public StatusTransition(double time, string equipId, string from, string to)
        {
            Time = time;
            EquipId = equipId;
            From = from;
            To = to;
        }
    }

    public sealed class LineAnalytics
    {
        public static readonly string[] MainZones = { "Z-BODY", "Z-PAINT", "Z-TRIM", "Z-INSP" };
        public const string RepairZone = "Z-REPAIR";

        private sealed class Track
        {
            public string Zone;
            public double ZoneSince;
            public double FirstSeen;
        }

        private sealed class EquipTrack
        {
            public string Status;
            public double Since;
            public double FirstSeen;
            public double Run;
            public double Down;
            public long FirstCounter = -1;
            public long LastCounter;
        }

        private readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        private readonly Dictionary<string, Queue<double>> stageSamples = new Dictionary<string, Queue<double>>();
        private readonly Dictionary<string, EquipTrack> equips = new Dictionary<string, EquipTrack>();
        private readonly List<double> completions = new List<double>();
        private readonly Queue<double> leadTimes = new Queue<double>();
        private readonly List<(double time, bool ng, string code)> judgements = new List<(double, bool, string)>();
        private readonly List<StatusTransition> transitions = new List<StatusTransition>();
        private double firstTime = double.NaN;

        public int SampleWindow { get; set; } = 40;
        public double ThroughputWindow { get; set; } = 600;
        public double IdealCycleSeconds { get; set; } = 7;
        public double DefaultStageSeconds { get; set; } = 15;
        public int MaxTransitions { get; set; } = 500;

        public IReadOnlyList<StatusTransition> Transitions => transitions;
        public int Completed => completions.Count;

        public void Reset()
        {
            tracks.Clear();
            stageSamples.Clear();
            equips.Clear();
            completions.Clear();
            leadTimes.Clear();
            judgements.Clear();
            transitions.Clear();
            firstTime = double.NaN;
        }

        public void Observe(object message, double now)
        {
            if (double.IsNaN(firstTime)) firstTime = now;
            switch (message)
            {
                case LocationMessage m: OnLocation(m.tagId, string.IsNullOrEmpty(m.zoneId) ? null : m.zoneId, now); break;
                case VehicleGoneMessage m: OnLocation(m.tagId, null, now); break;
                case EquipmentMessage m: OnEquipment(m, now); break;
                case InspectionMessage m: OnInspection(m, now); break;
            }
        }

        private void OnLocation(string tagId, string zone, double now)
        {
            if (string.IsNullOrEmpty(tagId)) return;
            if (!tracks.TryGetValue(tagId, out var t))
            {
                if (zone == null) return;
                tracks[tagId] = new Track { Zone = zone, ZoneSince = now, FirstSeen = now };
                return;
            }
            if (t.Zone == zone) return;
            AddSample(t.Zone, now - t.ZoneSince);
            if (zone == null)
            {
                tracks.Remove(tagId);
                if (t.Zone == "Z-INSP")
                {
                    completions.Add(now);
                    leadTimes.Enqueue(now - t.FirstSeen);
                    while (leadTimes.Count > SampleWindow) leadTimes.Dequeue();
                }
                return;
            }
            t.Zone = zone;
            t.ZoneSince = now;
        }

        private void OnEquipment(EquipmentMessage m, double now)
        {
            if (string.IsNullOrEmpty(m.equipId)) return;
            string status = string.IsNullOrEmpty(m.status) ? "STOP" : m.status;
            if (!equips.TryGetValue(m.equipId, out var e))
            {
                e = new EquipTrack { Status = status, Since = now, FirstSeen = now, FirstCounter = m.counter, LastCounter = m.counter };
                equips[m.equipId] = e;
                return;
            }
            Accumulate(e, now);
            if (m.counter >= e.LastCounter) e.LastCounter = m.counter;
            else
            {
                e.FirstCounter -= e.LastCounter - m.counter;
                e.LastCounter = m.counter;
            }
            if (e.Status != status)
            {
                transitions.Add(new StatusTransition(now, m.equipId, e.Status, status));
                if (transitions.Count > MaxTransitions) transitions.RemoveAt(0);
                e.Status = status;
            }
        }

        private void OnInspection(InspectionMessage m, double now)
        {
            bool ng = string.Equals(m.result, "NG", StringComparison.OrdinalIgnoreCase);
            judgements.Add((now, ng, m.defectCode));
            if (judgements.Count > 2000) judgements.RemoveAt(0);
        }

        private static void Accumulate(EquipTrack e, double now)
        {
            double dt = Math.Max(0, now - e.Since);
            if (e.Status == "RUN") e.Run += dt;
            else e.Down += dt;
            e.Since = now;
        }

        private void AddSample(string zone, double seconds)
        {
            if (zone == null || seconds <= 0) return;
            if (!stageSamples.TryGetValue(zone, out var q))
            {
                q = new Queue<double>();
                stageSamples[zone] = q;
            }
            q.Enqueue(seconds);
            while (q.Count > SampleWindow) q.Dequeue();
        }

        public int StageSampleCount(string zone) => stageSamples.TryGetValue(zone, out var q) ? q.Count : 0;

        public double StageSeconds(string zone)
        {
            if (!stageSamples.TryGetValue(zone, out var q) || q.Count == 0) return DefaultStageSeconds;
            double sum = 0;
            foreach (var s in q) sum += s;
            return sum / q.Count;
        }

        public double ThroughputPerHour(double now)
        {
            if (double.IsNaN(firstTime)) return 0;
            double window = Math.Max(60, Math.Min(ThroughputWindow, now - firstTime));
            int n = 0;
            for (int i = completions.Count - 1; i >= 0 && completions[i] >= now - window; i--) n++;
            return n * 3600.0 / window;
        }

        public double AvgLeadTime
        {
            get
            {
                if (leadTimes.Count == 0) return 0;
                double sum = 0;
                foreach (var l in leadTimes) sum += l;
                return sum / leadTimes.Count;
            }
        }

        public string Bottleneck(int minSamples = 3)
        {
            string best = null;
            double worst = 0;
            foreach (var z in MainZones)
            {
                if (StageSampleCount(z) < minSamples) continue;
                double s = StageSeconds(z);
                if (s > worst)
                {
                    worst = s;
                    best = z;
                }
            }
            return best;
        }

        public double EtaSeconds(VehicleState v, double now)
        {
            if (v == null || v.ZoneId == null) return 0;
            double elapsed = tracks.TryGetValue(v.TagId, out var t) && t.Zone == v.ZoneId ? now - t.ZoneSince : 0;
            double remaining = Math.Max(0, StageSeconds(v.ZoneId) - elapsed);
            if (v.ZoneId == RepairZone) return remaining + StageSeconds("Z-INSP");
            int idx = Array.IndexOf(MainZones, v.ZoneId);
            if (idx < 0) return remaining;
            for (int i = idx + 1; i < MainZones.Length; i++) remaining += StageSeconds(MainZones[i]);
            if (v.Ng) remaining += StageSeconds(RepairZone) + StageSeconds("Z-INSP");
            return remaining;
        }

        public double RecentNgRate(double now, double window, out string topDefect)
        {
            int ng = 0, total = 0;
            var codes = new Dictionary<string, int>();
            for (int i = judgements.Count - 1; i >= 0 && judgements[i].time >= now - window; i--)
            {
                total++;
                if (!judgements[i].ng) continue;
                ng++;
                string code = judgements[i].code ?? "-";
                codes[code] = codes.TryGetValue(code, out var c) ? c + 1 : 1;
            }
            topDefect = null;
            int max = 0;
            foreach (var kv in codes)
            {
                if (kv.Value > max || (kv.Value == max && string.CompareOrdinal(kv.Key, topDefect) < 0))
                {
                    max = kv.Value;
                    topDefect = kv.Key;
                }
            }
            return total == 0 ? 0 : (double)ng / total;
        }

        public double FirstPassQuality()
        {
            int ok = 0, total = 0;
            foreach (var j in judgements)
            {
                total++;
                if (!j.ng) ok++;
            }
            return total == 0 ? 1 : (double)ok / total;
        }

        public OeeResult Oee(string equipId, double now)
        {
            if (!equips.TryGetValue(equipId, out var e)) return new OeeResult(0, 0, 0);
            double run = e.Run + (e.Status == "RUN" ? Math.Max(0, now - e.Since) : 0);
            double down = e.Down + (e.Status == "RUN" ? 0 : Math.Max(0, now - e.Since));
            double total = run + down;
            double availability = total <= 0 ? 0 : run / total;
            long produced = Math.Max(0, e.LastCounter - e.FirstCounter);
            double performance = run <= 0 ? 0 : Math.Min(1, produced * IdealCycleSeconds / run);
            double quality = equipId.Contains("INSP") ? FirstPassQuality() : 1;
            return new OeeResult(availability, performance, quality);
        }

        public int RecentTransitions(string equipId, string to, double since)
        {
            int n = 0;
            foreach (var t in transitions)
            {
                if (t.Time >= since && t.EquipId == equipId && t.To == to) n++;
            }
            return n;
        }
    }
}