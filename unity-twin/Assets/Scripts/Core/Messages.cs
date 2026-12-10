using System;

namespace SmartFactory.Twin.Core
{
    // core-api 가 STOMP/REST 로 내려주는 JSON 과 필드명이 같아야 한다 (Unity JsonUtility 는 public 필드만 매핑).

    /// <summary>/topic/locations - LocationService.LocationMessage</summary>
    [Serializable]
    public class LocationMessage
    {
        public string tagId;
        public string vin;
        public float x;
        public float y;
        public string zoneId;
        public string readAt;
    }

    /// <summary>/topic/equipments - EquipmentService.EquipmentMessage</summary>
    [Serializable]
    public class EquipmentMessage
    {
        public string equipId;
        public string status; // STOP / RUN / ALARM
        public long counter;
        public string collectedAt;
    }

    /// <summary>/topic/inspections - InspectionJudgeService.JudgeMessage</summary>
    [Serializable]
    public class InspectionMessage
    {
        public string vin;
        public string result; // OK / NG
        public string defectCode;
        public string terminalId;
        public string judgedAt;
    }

    /// <summary>/topic/alarms - AlarmMapper.Alarm</summary>
    [Serializable]
    public class AlarmMessage
    {
        public long alarmId;
        public string level;
        public string source;
        public string message;
        public string createdAt;
    }

    /// <summary>GET /api/equipments/status - MesController.EquipmentView</summary>
    [Serializable]
    public class EquipmentView
    {
        public string equipId;
        public string processCode;
        public string plcIp;
        public string status;
    }

    /// <summary>GET /api/kpi/quality - MesKpiService.QualityKpi (defectsByCode 맵은 JsonUtility 미지원이라 제외)</summary>
    [Serializable]
    public class QualityKpi
    {
        public int inspected;
        public int ngCount;
        public double ngRate;
        public int firstPassVehicles;
        public double firstPassYield;
        public int defects;
        public int repaired;
        public double avgRepairMinutes;
    }

    /// <summary>POST /api/auth/token 요청/응답</summary>
    [Serializable]
    public class TokenRequest
    {
        public string username;
        public string password;
    }

    [Serializable]
    public class TokenResponse
    {
        public string accessToken;
        public string tokenType;
        public long expiresIn;
    }
}
