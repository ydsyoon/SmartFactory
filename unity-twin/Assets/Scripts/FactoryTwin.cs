using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// core-api 실시간 토픽을 구독해 공정 구역 바닥, 차량 마커(검사 NG 강조), 설비 상태, 알람을 갱신한다.
/// </summary>
public class FactoryTwin : MonoBehaviour
{
    [Serializable]
    private class LocationMessage
    {
        public string tagId;
        public string vin;
        public float x;
        public float y;
        public string zoneId;
    }

    [Serializable]
    private class EquipmentMessage
    {
        public string equipId;
        public string status; // STOP / RUN / ALARM
        public long counter;
    }

    [Serializable]
    private class InspectionMessage
    {
        public string vin;
        public string result; // OK / NG
        public string defectCode;
        public string terminalId;
    }

    [Serializable]
    private class AlarmMessage
    {
        public string level;
        public string source;
        public string message;
    }

    /// <summary>tag_db.zone 폴리곤과 같은 좌표(m). REPAIR 는 검사 구역 아래 우회 구역.</summary>
    private static readonly (string name, Rect area, Color color)[] Zones =
    {
        ("BODY", new Rect(0, 0, 100, 50), new Color(0.89f, 0.95f, 0.99f)),
        ("PAINT", new Rect(100, 0, 100, 50), new Color(1f, 0.95f, 0.88f)),
        ("TRIM", new Rect(200, 0, 100, 50), new Color(0.91f, 0.96f, 0.91f)),
        ("INSP", new Rect(300, 0, 100, 50), new Color(0.95f, 0.9f, 0.96f)),
        ("REPAIR", new Rect(300, 50, 100, 30), new Color(1f, 0.92f, 0.93f)),
    };

    private const int MaxAlarms = 5;

    public string serverUrl = "ws://localhost:8080/ws";
    public VehicleMarker vehiclePrefab;
    public float scale = 0.1f;
    [Tooltip("설비 오브젝트 (GameObject 이름 = equipId)")]
    public List<Renderer> equipments = new();
    [Tooltip("시작 시 공정 구역 바닥(Quad)을 생성")]
    public bool buildZoneFloors = true;

    private StompClient stomp;
    private readonly Dictionary<string, VehicleMarker> vehicles = new();
    private readonly HashSet<string> ngVins = new();
    private readonly LinkedList<string> alarms = new();
    private readonly Queue<Action> mainThread = new();

    private void Start()
    {
        if (buildZoneFloors) BuildZoneFloors();
        stomp = new StompClient(serverUrl);
        stomp.Subscribe("/topic/locations", json => Enqueue(() => OnLocation(JsonUtility.FromJson<LocationMessage>(json))));
        stomp.Subscribe("/topic/equipments", json => Enqueue(() => OnEquipment(JsonUtility.FromJson<EquipmentMessage>(json))));
        stomp.Subscribe("/topic/inspections", json => Enqueue(() => OnInspection(JsonUtility.FromJson<InspectionMessage>(json))));
        stomp.Subscribe("/topic/alarms", json => Enqueue(() => OnAlarm(JsonUtility.FromJson<AlarmMessage>(json))));
        stomp.Connect();
    }

    private void Update()
    {
        stomp?.Dispatch();
        lock (mainThread)
        {
            while (mainThread.Count > 0) mainThread.Dequeue()();
        }
    }

    private void Enqueue(Action action)
    {
        lock (mainThread) mainThread.Enqueue(action);
    }

    private void OnLocation(LocationMessage m)
    {
        string key = string.IsNullOrEmpty(m.vin) ? m.tagId : m.vin;
        if (!vehicles.TryGetValue(key, out var marker))
        {
            marker = Instantiate(vehiclePrefab, transform);
            marker.SetLabel(key);
            vehicles[key] = marker;
        }
        marker.SetDefect(!string.IsNullOrEmpty(m.vin) && ngVins.Contains(m.vin));
        marker.MoveTo(new Vector3(m.x * scale, 0, m.y * scale));
        // 공정 구역을 벗어난(라인 통과) 차량은 숨김
        marker.gameObject.SetActive(!string.IsNullOrEmpty(m.zoneId));
    }

    private void OnEquipment(EquipmentMessage m)
    {
        var r = equipments.Find(e => e.name == m.equipId);
        if (r == null) return;
        r.material.color = m.status switch
        {
            "RUN" => Color.green,
            "ALARM" => Color.red,
            _ => Color.gray
        };
    }

    private void OnInspection(InspectionMessage m)
    {
        if (m.result == "NG") ngVins.Add(m.vin); else ngVins.Remove(m.vin);
        if (vehicles.TryGetValue(m.vin, out var marker))
        {
            marker.SetDefect(m.result == "NG");
            marker.SetLabel(m.result == "NG" ? $"{m.vin} NG:{m.defectCode}" : m.vin);
        }
    }

    private void OnAlarm(AlarmMessage m)
    {
        alarms.AddFirst($"[{m.level}] {m.source} {m.message}");
        while (alarms.Count > MaxAlarms) alarms.RemoveLast();
    }

    private void BuildZoneFloors()
    {
        foreach (var (name, area, color) in Zones)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Zone-" + name;
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(area.center.x * scale, -0.01f, area.center.y * scale);
            quad.transform.localRotation = Quaternion.Euler(90, 0, 0);
            quad.transform.localScale = new Vector3(area.width * scale, area.height * scale, 1);
            quad.GetComponent<Renderer>().material.color = color;
        }
    }

    private void OnGUI()
    {
        int y = 10;
        foreach (var a in alarms)
        {
            GUI.Label(new Rect(10, y, 800, 20), a);
            y += 20;
        }
    }

    private void OnDestroy() => stomp?.Close();
}
