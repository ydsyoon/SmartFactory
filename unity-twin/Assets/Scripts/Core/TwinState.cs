using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public static class TwinQuality
    {
        public const string Good = "GOOD";
        public const string Uncertain = "UNCERTAIN";
        public const string Bad = "BAD";

        public static string Normalize(string quality) => string.IsNullOrEmpty(quality) ? Good : quality;
    }

    public sealed class VehicleState
    {
        public string TagId { get; internal set; }
        public string Vin { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public string ZoneId { get; internal set; }
        public double LastSeen { get; internal set; }
        public bool Ng { get; internal set; }
        public string DefectCode { get; internal set; }
        public string LastResult { get; internal set; }
        public string TerminalId { get; internal set; }
        public string Quality { get; internal set; } = TwinQuality.Good;

        public string DisplayName => string.IsNullOrEmpty(Vin) ? TagId : Vin;
    }

    public sealed class EquipmentState
    {
        public string EquipId { get; internal set; }
        public string Status { get; internal set; } = "STOP";
        public long Counter { get; internal set; }
        public string CollectedAt { get; internal set; }
        public string Quality { get; internal set; } = TwinQuality.Good;
        public double LastSeen { get; internal set; } = double.NaN;
    }

    public sealed class AlarmEntry
    {
        public long AlarmId { get; internal set; }
        public string Level { get; internal set; }
        public string Source { get; internal set; }
        public string Message { get; internal set; }
        public double ReceivedAt { get; internal set; }
    }

    public sealed class TagHealth
    {
        public string TagId { get; internal set; }
        public float Battery { get; internal set; }
        public float Temperature { get; internal set; }
        public double LastSeen { get; internal set; }
    }

    public sealed class CommandState
    {
        public string Id { get; internal set; }
        public string EquipId { get; internal set; }
        public string Command { get; internal set; }
        public string Status { get; internal set; }
        public string RequestedBy { get; internal set; }
        public string DecidedBy { get; internal set; }
        public string Detail { get; internal set; }
        public double UpdatedAt { get; internal set; }

        public bool Pending => Status == "PENDING";
    }

    public sealed class TwinState
    {
        private readonly Dictionary<string, VehicleState> vehicles = new Dictionary<string, VehicleState>();
        private readonly Dictionary<string, EquipmentState> equipments = new Dictionary<string, EquipmentState>();
        private readonly Dictionary<string, string> ngDefects = new Dictionary<string, string>();
        private readonly Dictionary<string, TagHealth> tags = new Dictionary<string, TagHealth>();
        private readonly Dictionary<string, CommandState> commands = new Dictionary<string, CommandState>();
        private readonly List<AlarmEntry> alarms = new List<AlarmEntry>();

        public double StaleSeconds { get; set; } = 15;
        public bool AutoPrune { get; set; } = true;
        public double VehicleStaleAfter { get; set; } = 10;
        public double EquipmentStaleAfter { get; set; } = 30;
        public float LowBattery { get; set; } = 20f;
        public int MaxAlarms { get; set; } = 8;

        public event Action<VehicleState> VehicleChanged;
        public event Action<string> VehicleRemoved;
        public event Action<EquipmentState> EquipmentChanged;
        public event Action<AlarmEntry> AlarmAdded;
        public event Action<CommandState> CommandChanged;
        public event Action<InspectionMessage> Inspected;
        public event Action Cleared;

        public IReadOnlyDictionary<string, VehicleState> Vehicles => vehicles;
        public IReadOnlyDictionary<string, EquipmentState> Equipments => equipments;
        public IReadOnlyDictionary<string, TagHealth> Tags => tags;
        public IReadOnlyDictionary<string, CommandState> Commands => commands;
        public IReadOnlyList<AlarmEntry> Alarms => alarms;

        public int OkCount { get; private set; }
        public int NgCount { get; private set; }
        public double NgRate => OkCount + NgCount == 0 ? 0 : (double)NgCount / (OkCount + NgCount);
        public int PendingRepairCount => ngDefects.Count;

        public TwinState()
        {
            ResetEquipments();
        }

        public void Apply(object message, double now)
        {
            switch (message)
            {
                case LocationMessage m: Apply(m, now); break;
                case EquipmentMessage m: Apply(m, now); break;
                case InspectionMessage m: Apply(m); break;
                case AlarmMessage m: Apply(m, now); break;
                case EquipmentView m: Apply(m); break;
                case TagStatusMessage m: Apply(m, now); break;
                case VehicleGoneMessage m: Remove(m.tagId); break;
                case CommandMessage m: Apply(m, now); break;
            }
        }

        public void Apply(LocationMessage m, double now)
        {
            if (m == null || string.IsNullOrEmpty(m.tagId)) return;
            if (string.IsNullOrEmpty(m.zoneId))
            {
                Remove(m.tagId);
                return;
            }
            if (!vehicles.TryGetValue(m.tagId, out var v))
            {
                v = new VehicleState { TagId = m.tagId };
                vehicles[m.tagId] = v;
            }
            v.Vin = string.IsNullOrEmpty(m.vin) ? null : m.vin;
            v.X = m.x;
            v.Y = m.y;
            v.ZoneId = m.zoneId;
            v.LastSeen = now;
            v.Quality = TwinQuality.Normalize(m.quality);
            RefreshNg(v);
            VehicleChanged?.Invoke(v);
        }

        public void Apply(InspectionMessage m)
        {
            if (m == null || string.IsNullOrEmpty(m.vin)) return;
            bool ng = string.Equals(m.result, "NG", StringComparison.OrdinalIgnoreCase);
            if (ng)
            {
                ngDefects[m.vin] = m.defectCode;
                NgCount++;
            }
            else
            {
                ngDefects.Remove(m.vin);
                OkCount++;
            }
            foreach (var v in vehicles.Values)
            {
                if (v.Vin != m.vin) continue;
                v.LastResult = ng ? "NG" : "OK";
                v.TerminalId = m.terminalId;
                RefreshNg(v);
                VehicleChanged?.Invoke(v);
            }
            Inspected?.Invoke(m);
        }

        public void Apply(EquipmentMessage m) => Apply(m, double.NaN);

        public void Apply(EquipmentMessage m, double now)
        {
            if (m == null || string.IsNullOrEmpty(m.equipId)) return;
            var e = GetOrAddEquipment(m.equipId);
            e.Status = string.IsNullOrEmpty(m.status) ? "STOP" : m.status;
            e.Counter = m.counter;
            e.CollectedAt = m.collectedAt;
            e.Quality = TwinQuality.Normalize(m.quality);
            e.LastSeen = now;
            EquipmentChanged?.Invoke(e);
        }

        public void Apply(EquipmentView m)
        {
            if (m == null || string.IsNullOrEmpty(m.equipId)) return;
            var e = GetOrAddEquipment(m.equipId);
            e.Status = string.IsNullOrEmpty(m.status) ? "STOP" : m.status;
            EquipmentChanged?.Invoke(e);
        }

        public void Apply(AlarmMessage m, double now)
        {
            if (m == null) return;
            var a = new AlarmEntry { AlarmId = m.alarmId, Level = m.level, Source = m.source, Message = m.message, ReceivedAt = now };
            alarms.Insert(0, a);
            while (alarms.Count > MaxAlarms) alarms.RemoveAt(alarms.Count - 1);
            AlarmAdded?.Invoke(a);
        }

        public void Apply(TagStatusMessage m, double now)
        {
            if (m == null || string.IsNullOrEmpty(m.tagId)) return;
            if (!tags.TryGetValue(m.tagId, out var t))
            {
                t = new TagHealth { TagId = m.tagId };
                tags[m.tagId] = t;
            }
            t.Battery = m.battery;
            t.Temperature = m.temperature;
            t.LastSeen = now;
        }

        public void Apply(CommandMessage m, double now)
        {
            if (m == null || string.IsNullOrEmpty(m.id)) return;
            if (m.removed)
            {
                commands.Remove(m.id);
                return;
            }
            if (!commands.TryGetValue(m.id, out var c))
            {
                c = new CommandState { Id = m.id };
                commands[m.id] = c;
            }
            c.EquipId = m.equipId ?? c.EquipId;
            c.Command = m.command ?? c.Command;
            c.Status = m.status ?? c.Status;
            c.RequestedBy = m.requestedBy ?? c.RequestedBy;
            c.DecidedBy = m.decidedBy ?? c.DecidedBy;
            c.Detail = m.detail ?? c.Detail;
            c.UpdatedAt = now;
            CommandChanged?.Invoke(c);
        }

        public int PruneStale(double now)
        {
            if (!AutoPrune) return 0;
            List<string> stale = null;
            foreach (var v in vehicles.Values)
            {
                if (now - v.LastSeen > StaleSeconds) (stale ??= new List<string>()).Add(v.TagId);
            }
            if (stale == null) return 0;
            foreach (var tagId in stale) Remove(tagId);
            return stale.Count;
        }

        public bool IsStale(VehicleState v, double now) =>
            v != null && (v.Quality != TwinQuality.Good || now - v.LastSeen > VehicleStaleAfter);

        public bool IsStale(EquipmentState e, double now) =>
            e != null && (e.Quality != TwinQuality.Good || (!double.IsNaN(e.LastSeen) && now - e.LastSeen > EquipmentStaleAfter));

        public int CountStaleVehicles(double now)
        {
            int n = 0;
            foreach (var v in vehicles.Values)
            {
                if (IsStale(v, now)) n++;
            }
            return n;
        }

        public int CountLowBatteryTags()
        {
            int n = 0;
            foreach (var t in tags.Values)
            {
                if (t.Battery < LowBattery) n++;
            }
            return n;
        }

        public void Clear()
        {
            foreach (var tagId in new List<string>(vehicles.Keys)) Remove(tagId);
            ngDefects.Clear();
            alarms.Clear();
            tags.Clear();
            commands.Clear();
            OkCount = 0;
            NgCount = 0;
            equipments.Clear();
            ResetEquipments();
            foreach (var e in equipments.Values) EquipmentChanged?.Invoke(e);
            Cleared?.Invoke();
        }

        public int CountInZone(string zoneId)
        {
            int n = 0;
            foreach (var v in vehicles.Values)
            {
                if (v.ZoneId == zoneId) n++;
            }
            return n;
        }

        public bool IsNg(string vin) => !string.IsNullOrEmpty(vin) && ngDefects.ContainsKey(vin);

        public void Remove(string tagId)
        {
            if (tagId != null && vehicles.Remove(tagId)) VehicleRemoved?.Invoke(tagId);
        }

        private void RefreshNg(VehicleState v)
        {
            if (v.Vin != null && ngDefects.TryGetValue(v.Vin, out var code))
            {
                v.Ng = true;
                v.DefectCode = code;
            }
            else
            {
                v.Ng = false;
                v.DefectCode = null;
            }
        }

        private EquipmentState GetOrAddEquipment(string equipId)
        {
            if (!equipments.TryGetValue(equipId, out var e))
            {
                e = new EquipmentState { EquipId = equipId };
                equipments[equipId] = e;
            }
            return e;
        }

        private void ResetEquipments()
        {
            foreach (var def in FactoryLayout.Equipments) GetOrAddEquipment(def.EquipId);
        }
    }
}