using System;
using System.Collections.Generic;
using System.Globalization;

namespace SmartFactory.Twin.Core
{
    [Serializable]
    public class TwinChange
    {
        public string entityId;
        public string entityType;
        public string prop;
        public string value;
        public string sourceTs;
        public string quality;
    }

    [Serializable]
    public class TwinDeltaFrame
    {
        public long seq;
        public string ingestTs;
        public string origin;
        public TwinChange[] changes;
    }

    [Serializable]
    public class TwinPropValue
    {
        public string prop;
        public string value;
        public string sourceTs;
        public string quality;
    }

    [Serializable]
    public class TwinEntityView
    {
        public string entityId;
        public string entityType;
        public string sourceTs;
        public TwinPropValue[] props;
    }

    [Serializable]
    public class TwinSnapshot
    {
        public long seq;
        public long oldestSeq;
        public string ts;
        public TwinEntityView[] entities;
    }

    [Serializable]
    public class TwinDeltaPage
    {
        public long from;
        public long headSeq;
        public long oldestSeq;
        public TwinDeltaFrame[] frames;
    }

    [Serializable]
    public class TwinCommandView
    {
        public string id;
        public string equipId;
        public string command;
        public int register;
        public int value;
        public string reason;
        public string status;
        public string requestedBy;
        public string requestedAt;
        public string expiresAt;
        public string decidedBy;
        public string decidedAt;
        public string detail;
    }

    [Serializable]
    public class TwinCommandRequest
    {
        public string equipId;
        public string command;
        public string reason;
    }

    public static class TwinEntityTypes
    {
        public const string Vehicle = "VEHICLE";
        public const string Equipment = "EQUIPMENT";
        public const string Inspection = "INSPECTION";
        public const string Alarm = "ALARM";
        public const string Tag = "TAG";
        public const string Command = "COMMAND";
        public const string Removed = "_removed";

        public static string LocalId(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return entityId;
            int i = entityId.IndexOf(':');
            return i < 0 ? entityId : entityId.Substring(i + 1);
        }
    }

    public enum SyncPhase
    {
        NeedsSnapshot,
        Synced,
        CatchingUp,
    }

    public sealed class DeltaSequencer
    {
        private readonly SortedDictionary<long, TwinDeltaFrame> pending = new SortedDictionary<long, TwinDeltaFrame>();
        private readonly Action<TwinDeltaFrame> apply;
        private double gapSince = double.NaN;
        private bool catchUpInFlight;

        public DeltaSequencer(Action<TwinDeltaFrame> apply)
        {
            this.apply = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        public long LastSeq { get; private set; } = -1;
        public SyncPhase Phase { get; private set; } = SyncPhase.NeedsSnapshot;
        public double GapTimeout { get; set; } = 0.5;
        public int MaxPending { get; set; } = 2000;
        public long Applied { get; private set; }
        public long Duplicates { get; private set; }
        public long Gaps { get; private set; }
        public int PendingCount => pending.Count;

        public void Offer(TwinDeltaFrame frame, double now)
        {
            if (frame == null) return;
            if (Phase == SyncPhase.NeedsSnapshot)
            {
                if (pending.Count < MaxPending) pending[frame.seq] = frame;
                return;
            }
            if (frame.seq <= LastSeq)
            {
                Duplicates++;
                return;
            }
            if (pending.ContainsKey(frame.seq))
            {
                Duplicates++;
                return;
            }
            pending[frame.seq] = frame;
            Drain();
            if (pending.Count > 0 && double.IsNaN(gapSince))
            {
                gapSince = now;
                Gaps++;
            }
            if (pending.Count > MaxPending) RequireSnapshot();
        }

        public long? CatchUpFrom(double now)
        {
            if (Phase == SyncPhase.NeedsSnapshot || catchUpInFlight || pending.Count == 0) return null;
            if (double.IsNaN(gapSince) || now - gapSince < GapTimeout) return null;
            catchUpInFlight = true;
            Phase = SyncPhase.CatchingUp;
            return LastSeq + 1;
        }

        public void ApplyPage(TwinDeltaPage page, double now)
        {
            catchUpInFlight = false;
            if (page == null) return;
            if (page.frames != null)
            {
                foreach (var f in page.frames) Offer(f, now);
            }
            if (pending.Count == 0)
            {
                Phase = SyncPhase.Synced;
            }
            else if (page.headSeq > LastSeq && (page.frames == null || page.frames.Length == 0))
            {
                RequireSnapshot();
            }
            else
            {
                gapSince = now;
                Phase = SyncPhase.Synced;
            }
        }

        public void CatchUpFailed()
        {
            catchUpInFlight = false;
            if (Phase == SyncPhase.CatchingUp) Phase = SyncPhase.Synced;
        }

        public void LoadSnapshot(long seq)
        {
            LastSeq = seq;
            Phase = SyncPhase.Synced;
            catchUpInFlight = false;
            gapSince = double.NaN;
            var stale = new List<long>();
            foreach (var k in pending.Keys)
            {
                if (k <= seq) stale.Add(k);
            }
            foreach (var k in stale) pending.Remove(k);
            Drain();
        }

        public void RequireSnapshot()
        {
            Phase = SyncPhase.NeedsSnapshot;
            catchUpInFlight = false;
            gapSince = double.NaN;
            pending.Clear();
        }

        private void Drain()
        {
            while (pending.TryGetValue(LastSeq + 1, out var next))
            {
                pending.Remove(next.seq);
                LastSeq = next.seq;
                Applied++;
                apply(next);
            }
            if (pending.Count == 0) gapSince = double.NaN;
        }
    }

    public sealed class TwinEntity
    {
        internal readonly Dictionary<string, string> props = new Dictionary<string, string>();
        internal readonly Dictionary<string, string> quality = new Dictionary<string, string>();

        public string Id { get; internal set; }
        public string Type { get; internal set; }
        public string SourceTs { get; internal set; }
        public IReadOnlyDictionary<string, string> Props => props;

        public string Get(string prop) => props.TryGetValue(prop, out var v) ? v : null;

        public float GetFloat(string prop) =>
            float.TryParse(Get(prop), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 0f;

        public long GetLong(string prop)
        {
            var s = Get(prop);
            if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)) return l;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (long)d : 0L;
        }

        public string WorstQuality
        {
            get
            {
                string worst = TwinQuality.Good;
                foreach (var q in quality.Values)
                {
                    if (q == TwinQuality.Bad) return q;
                    if (q == TwinQuality.Uncertain) worst = q;
                }
                return worst;
            }
        }
    }

    public sealed class TwinSyncAdapter
    {
        private readonly Dictionary<string, TwinEntity> entities = new Dictionary<string, TwinEntity>();
        private readonly Action<object> sink;

        public TwinSyncAdapter(Action<object> sink)
        {
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        public IReadOnlyDictionary<string, TwinEntity> Entities => entities;
        public long FramesApplied { get; private set; }

        public void LoadSnapshot(TwinSnapshot snapshot)
        {
            entities.Clear();
            if (snapshot?.entities == null) return;
            var ordered = new List<TwinEntityView>(snapshot.entities);
            ordered.Sort((a, b) => Rank(a.entityType).CompareTo(Rank(b.entityType)) != 0
                ? Rank(a.entityType).CompareTo(Rank(b.entityType))
                : CompareIds(a.entityId, b.entityId));
            foreach (var view in ordered)
            {
                if (view == null || string.IsNullOrEmpty(view.entityId)) continue;
                var e = new TwinEntity { Id = view.entityId, Type = view.entityType, SourceTs = view.sourceTs };
                if (view.props != null)
                {
                    foreach (var p in view.props)
                    {
                        if (p == null || p.prop == null) continue;
                        e.props[p.prop] = p.value;
                        e.quality[p.prop] = TwinQuality.Normalize(p.quality);
                    }
                }
                entities[e.Id] = e;
                Project(e, true, true);
            }
        }

        public void ApplyFrame(TwinDeltaFrame frame)
        {
            if (frame?.changes == null) return;
            FramesApplied++;
            var touched = new List<TwinEntity>();
            var created = new HashSet<string>();
            var removed = new List<(string id, string type)>();
            foreach (var c in frame.changes)
            {
                if (c == null || string.IsNullOrEmpty(c.entityId)) continue;
                if (c.prop == TwinEntityTypes.Removed)
                {
                    entities.Remove(c.entityId);
                    touched.RemoveAll(t => t.Id == c.entityId);
                    removed.Add((c.entityId, c.entityType));
                    continue;
                }
                if (!entities.TryGetValue(c.entityId, out var e))
                {
                    e = new TwinEntity { Id = c.entityId, Type = c.entityType };
                    entities[c.entityId] = e;
                    created.Add(c.entityId);
                }
                e.props[c.prop] = c.value;
                e.quality[c.prop] = TwinQuality.Normalize(c.quality);
                if (c.sourceTs != null) e.SourceTs = c.sourceTs;
                if (!touched.Contains(e)) touched.Add(e);
            }
            foreach (var r in removed) ProjectRemoval(r.id, r.type);
            foreach (var e in touched) Project(e, created.Contains(e.Id), HasProp(frame, e.Id, "result"));
        }

        private static bool HasProp(TwinDeltaFrame frame, string entityId, string prop)
        {
            foreach (var c in frame.changes)
            {
                if (c != null && c.entityId == entityId && c.prop == prop) return true;
            }
            return false;
        }

        private void Project(TwinEntity e, bool created, bool judged)
        {
            string id = TwinEntityTypes.LocalId(e.Id);
            switch (e.Type)
            {
                case TwinEntityTypes.Vehicle:
                    sink(new LocationMessage
                    {
                        tagId = id,
                        vin = e.Get("vin"),
                        x = e.GetFloat("x"),
                        y = e.GetFloat("y"),
                        zoneId = e.Get("zone"),
                        readAt = e.SourceTs,
                        quality = e.WorstQuality,
                    });
                    break;
                case TwinEntityTypes.Equipment:
                    sink(new EquipmentMessage
                    {
                        equipId = id,
                        status = e.Get("status"),
                        counter = e.GetLong("counter"),
                        collectedAt = e.SourceTs,
                        quality = e.WorstQuality,
                    });
                    break;
                case TwinEntityTypes.Inspection:
                    if (!judged) break;
                    sink(new InspectionMessage
                    {
                        vin = id,
                        result = e.Get("result"),
                        defectCode = e.Get("defectCode"),
                        terminalId = e.Get("terminalId"),
                        judgedAt = e.SourceTs,
                    });
                    break;
                case TwinEntityTypes.Alarm:
                    if (!created) break;
                    long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var alarmId);
                    sink(new AlarmMessage
                    {
                        alarmId = alarmId,
                        level = e.Get("level"),
                        source = e.Get("source"),
                        message = e.Get("message"),
                        createdAt = e.SourceTs,
                    });
                    break;
                case TwinEntityTypes.Tag:
                    sink(new TagStatusMessage
                    {
                        tagId = id,
                        battery = e.GetFloat("battery"),
                        temperature = e.GetFloat("temperature"),
                        measuredAt = e.SourceTs,
                    });
                    break;
                case TwinEntityTypes.Command:
                    sink(new CommandMessage
                    {
                        id = id,
                        equipId = e.Get("equipId"),
                        command = e.Get("command"),
                        status = e.Get("status"),
                        requestedBy = e.Get("requestedBy"),
                        decidedBy = e.Get("decidedBy"),
                        detail = e.Get("detail"),
                    });
                    break;
            }
        }

        private void ProjectRemoval(string entityId, string type)
        {
            string id = TwinEntityTypes.LocalId(entityId);
            if (type == TwinEntityTypes.Vehicle) sink(new VehicleGoneMessage { tagId = id });
            else if (type == TwinEntityTypes.Command) sink(new CommandMessage { id = id, removed = true });
        }

        private static int Rank(string type)
        {
            switch (type)
            {
                case TwinEntityTypes.Equipment: return 0;
                case TwinEntityTypes.Inspection: return 1;
                case TwinEntityTypes.Vehicle: return 2;
                case TwinEntityTypes.Tag: return 3;
                case TwinEntityTypes.Alarm: return 4;
                default: return 5;
            }
        }

        private static int CompareIds(string a, string b)
        {
            string la = TwinEntityTypes.LocalId(a);
            string lb = TwinEntityTypes.LocalId(b);
            if (long.TryParse(la, out var na) && long.TryParse(lb, out var nb)) return na.CompareTo(nb);
            return string.CompareOrdinal(a, b);
        }
    }
}