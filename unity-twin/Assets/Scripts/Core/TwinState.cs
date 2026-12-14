using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public sealed class VehicleState
    {
        public string TagId { get; internal set; }
        /// <summary>매핑 해제된 태그는 null</summary>
        public string Vin { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public string ZoneId { get; internal set; }
        public double LastSeen { get; internal set; }
        /// <summary>검사 NG 판정 후 재검사 OK 전까지 true</summary>
        public bool Ng { get; internal set; }
        public string DefectCode { get; internal set; }
        public string LastResult { get; internal set; }
        public string TerminalId { get; internal set; }

        public string DisplayName => string.IsNullOrEmpty(Vin) ? TagId : Vin;
    }

    public sealed class EquipmentState
    {
        public string EquipId { get; internal set; }
        public string Status { get; internal set; } = "STOP";
        public long Counter { get; internal set; }
        public string CollectedAt { get; internal set; }
    }

    public sealed class AlarmEntry
    {
        public string Level { get; internal set; }
        public string Source { get; internal set; }
        public string Message { get; internal set; }
        public double ReceivedAt { get; internal set; }
    }

    /// <summary>
    /// 실시간 메시지를 누적한 디지털트윈 상태. 시각화(Unity)와 분리해 단위 테스트한다.
    /// 차량은 태그 기준으로 관리하고(웹 대시보드와 같음), NG 여부는 VIN 기준으로 유지한다.
    /// </summary>
    public sealed class TwinState
    {
        private readonly Dictionary<string, VehicleState> vehicles = new Dictionary<string, VehicleState>();
        private readonly Dictionary<string, EquipmentState> equipments = new Dictionary<string, EquipmentState>();
        private readonly Dictionary<string, string> ngDefects = new Dictionary<string, string>();
        private readonly List<AlarmEntry> alarms = new List<AlarmEntry>();

        /// <summary>이 시간(초) 동안 위치 수신이 없으면 차량을 지운다 (대시보드와 같은 15초).</summary>
        public double StaleSeconds { get; set; } = 15;
        public int MaxAlarms { get; set; } = 8;

        public event Action<VehicleState> VehicleChanged;
        public event Action<string> VehicleRemoved;
        public event Action<EquipmentState> EquipmentChanged;
        public event Action<AlarmEntry> AlarmAdded;

        public IReadOnlyDictionary<string, VehicleState> Vehicles => vehicles;
        public IReadOnlyDictionary<string, EquipmentState> Equipments => equipments;
        /// <summary>최신 알람이 앞</summary>
        public IReadOnlyList<AlarmEntry> Alarms => alarms;

        /// <summary>접속(또는 Clear) 이후 수신한 판정 건수</summary>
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
                case EquipmentMessage m: Apply(m); break;
                case InspectionMessage m: Apply(m); break;
                case AlarmMessage m: Apply(m, now); break;
                case EquipmentView m: Apply(m); break;
            }
        }

        public void Apply(LocationMessage m, double now)
        {
            if (m == null || string.IsNullOrEmpty(m.tagId)) return;

            // 공정 구역을 벗어난(라인 통과 후) 차량은 지운다.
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
        }

        public void Apply(EquipmentMessage m)
        {
            if (m == null || string.IsNullOrEmpty(m.equipId)) return;
            var e = GetOrAddEquipment(m.equipId);
            e.Status = string.IsNullOrEmpty(m.status) ? "STOP" : m.status;
            e.Counter = m.counter;
            e.CollectedAt = m.collectedAt;
            EquipmentChanged?.Invoke(e);
        }

        /// <summary>REST 초기 상태(카운터 없음)</summary>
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
            var a = new AlarmEntry { Level = m.level, Source = m.source, Message = m.message, ReceivedAt = now };
            alarms.Insert(0, a);
            while (alarms.Count > MaxAlarms) alarms.RemoveAt(alarms.Count - 1);
            AlarmAdded?.Invoke(a);
        }

        /// <returns>지운 차량 수</returns>
        public int PruneStale(double now)
        {
            List<string> stale = null;
            foreach (var v in vehicles.Values)
            {
                if (now - v.LastSeen > StaleSeconds) (stale ??= new List<string>()).Add(v.TagId);
            }
            if (stale == null) return 0;
            foreach (var tagId in stale) Remove(tagId);
            return stale.Count;
        }

        /// <summary>데이터 소스(실시간 ↔ 데모)를 바꿀 때 모든 상태를 초기화한다.</summary>
        public void Clear()
        {
            foreach (var tagId in new List<string>(vehicles.Keys)) Remove(tagId);
            ngDefects.Clear();
            alarms.Clear();
            OkCount = 0;
            NgCount = 0;
            equipments.Clear();
            ResetEquipments();
            foreach (var e in equipments.Values) EquipmentChanged?.Invoke(e);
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

        private void Remove(string tagId)
        {
            if (vehicles.Remove(tagId)) VehicleRemoved?.Invoke(tagId);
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
