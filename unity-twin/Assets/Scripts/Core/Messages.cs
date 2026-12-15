using System;

namespace SmartFactory.Twin.Core
{
    [Serializable]
    public class LocationMessage
    {
        public string tagId;
        public string vin;
        public float x;
        public float y;
        public string zoneId;
        public string readAt;
        public string quality;
    }

    [Serializable]
    public class EquipmentMessage
    {
        public string equipId;
        public string status;
        public long counter;
        public string collectedAt;
        public string quality;
    }

    [Serializable]
    public class InspectionMessage
    {
        public string vin;
        public string result;
        public string defectCode;
        public string terminalId;
        public string judgedAt;
    }

    [Serializable]
    public class AlarmMessage
    {
        public long alarmId;
        public string level;
        public string source;
        public string message;
        public string createdAt;
    }

    [Serializable]
    public class TagStatusMessage
    {
        public string tagId;
        public float battery;
        public float temperature;
        public string measuredAt;
    }

    [Serializable]
    public class VehicleGoneMessage
    {
        public string tagId;
    }

    [Serializable]
    public class CommandMessage
    {
        public string id;
        public string equipId;
        public string command;
        public string status;
        public string requestedBy;
        public string decidedBy;
        public string detail;
        public bool removed;
    }

    [Serializable]
    public class EquipmentView
    {
        public string equipId;
        public string processCode;
        public string plcIp;
        public string status;
    }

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