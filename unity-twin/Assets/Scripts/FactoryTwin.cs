using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>core-api 실시간 토픽을 구독해 차량 마커와 설비 상태를 갱신한다.</summary>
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

    public string serverUrl = "ws://localhost:8080/ws";
    public VehicleMarker vehiclePrefab;
    public float scale = 0.1f;
    [Tooltip("설비 오브젝트 (GameObject 이름 = equipId)")]
    public List<Renderer> equipments = new();

    private StompClient stomp;
    private readonly Dictionary<string, VehicleMarker> vehicles = new();
    private readonly Queue<Action> mainThread = new();

    private void Start()
    {
        stomp = new StompClient(serverUrl);
        stomp.Subscribe("/topic/locations", json => Enqueue(() => OnLocation(JsonUtility.FromJson<LocationMessage>(json))));
        stomp.Subscribe("/topic/equipments", json => Enqueue(() => OnEquipment(JsonUtility.FromJson<EquipmentMessage>(json))));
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

    private void OnDestroy() => stomp?.Close();
}
