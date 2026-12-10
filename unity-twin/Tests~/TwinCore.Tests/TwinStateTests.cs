using System.Collections.Generic;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class TwinStateTests
    {
        private static LocationMessage Loc(string tag, string vin, float x, float y, string zone) =>
            new LocationMessage { tagId = tag, vin = vin, x = x, y = y, zoneId = zone };

        [Fact]
        public void Equipments_are_preseeded_as_stop()
        {
            var s = new TwinState();
            Assert.Equal(4, s.Equipments.Count);
            Assert.All(s.Equipments.Values, e => Assert.Equal("STOP", e.Status));
        }

        [Fact]
        public void Location_adds_and_updates_vehicle_by_tag()
        {
            var s = new TwinState();
            var changed = new List<string>();
            s.VehicleChanged += v => changed.Add(v.TagId);

            s.Apply(Loc("T1", "VIN1", 10, 25, "Z-BODY"), 1);
            s.Apply(Loc("T1", "VIN1", 120, 25, "Z-PAINT"), 2);

            var v1 = s.Vehicles["T1"];
            Assert.Equal(120, v1.X);
            Assert.Equal("Z-PAINT", v1.ZoneId);
            Assert.Equal(2, v1.LastSeen);
            Assert.Equal(new[] { "T1", "T1" }, changed);
            Assert.Equal(1, s.CountInZone("Z-PAINT"));
            Assert.Equal(0, s.CountInZone("Z-BODY"));
        }

        [Fact]
        public void Location_without_zone_removes_vehicle()
        {
            var s = new TwinState();
            string removed = null;
            s.VehicleRemoved += t => removed = t;
            s.Apply(Loc("T1", "VIN1", 10, 25, "Z-BODY"), 1);
            s.Apply(Loc("T1", "VIN1", 410, 25, null), 2);
            Assert.Empty(s.Vehicles);
            Assert.Equal("T1", removed);
        }

        [Fact]
        public void Ng_marks_vehicle_until_ok_reinspection_and_survives_later_locations()
        {
            var s = new TwinState();
            s.Apply(Loc("T1", "VIN1", 350, 25, "Z-INSP"), 1);
            s.Apply(new InspectionMessage { vin = "VIN1", result = "NG", defectCode = "PT01", terminalId = "PDA-01" });

            var v = s.Vehicles["T1"];
            Assert.True(v.Ng);
            Assert.Equal("PT01", v.DefectCode);
            Assert.Equal("PDA-01", v.TerminalId);
            Assert.Equal(1, s.PendingRepairCount);

            s.Apply(Loc("T1", "VIN1", 350, 65, "Z-REPAIR"), 2);
            Assert.True(s.Vehicles["T1"].Ng);

            s.Apply(new InspectionMessage { vin = "VIN1", result = "OK" });
            Assert.False(v.Ng);
            Assert.Null(v.DefectCode);
            Assert.Equal("OK", v.LastResult);
            Assert.Equal(0, s.PendingRepairCount);
            Assert.Equal(1, s.OkCount);
            Assert.Equal(1, s.NgCount);
            Assert.Equal(0.5, s.NgRate, 6);
        }

        [Fact]
        public void Ng_received_before_vehicle_appears_is_applied_on_first_location()
        {
            var s = new TwinState();
            s.Apply(new InspectionMessage { vin = "VIN9", result = "NG", defectCode = "EL04" });
            s.Apply(Loc("T9", "VIN9", 350, 60, "Z-REPAIR"), 1);
            Assert.True(s.Vehicles["T9"].Ng);
            Assert.True(s.IsNg("VIN9"));
        }

        [Fact]
        public void Unmapped_tag_has_no_vin_and_shows_tag_name()
        {
            var s = new TwinState();
            s.Apply(Loc("T2", "", 10, 25, "Z-BODY"), 1);
            Assert.Null(s.Vehicles["T2"].Vin);
            Assert.Equal("T2", s.Vehicles["T2"].DisplayName);
        }

        [Fact]
        public void Prune_removes_vehicles_not_seen_for_15_seconds()
        {
            var s = new TwinState();
            s.Apply(Loc("T1", "V1", 10, 25, "Z-BODY"), 0);
            s.Apply(Loc("T2", "V2", 10, 25, "Z-BODY"), 10);
            Assert.Equal(0, s.PruneStale(15));
            Assert.Equal(1, s.PruneStale(15.5));
            Assert.True(s.Vehicles.ContainsKey("T2"));
        }

        [Fact]
        public void Equipment_message_updates_status_and_counter()
        {
            var s = new TwinState();
            s.Apply(new EquipmentMessage { equipId = "EQ-BODY-01", status = "ALARM", counter = 42 });
            Assert.Equal("ALARM", s.Equipments["EQ-BODY-01"].Status);
            Assert.Equal(42, s.Equipments["EQ-BODY-01"].Counter);

            s.Apply(new EquipmentView { equipId = "EQ-BODY-01", status = "RUN" });
            Assert.Equal("RUN", s.Equipments["EQ-BODY-01"].Status);
            Assert.Equal(42, s.Equipments["EQ-BODY-01"].Counter);
        }

        [Fact]
        public void Alarms_are_newest_first_and_capped()
        {
            var s = new TwinState { MaxAlarms = 3 };
            for (int i = 0; i < 5; i++) s.Apply(new AlarmMessage { level = "WARN", message = "m" + i }, i);
            Assert.Equal(3, s.Alarms.Count);
            Assert.Equal("m4", s.Alarms[0].Message);
            Assert.Equal("m2", s.Alarms[2].Message);
        }

        [Fact]
        public void Clear_resets_everything_and_raises_removal()
        {
            var s = new TwinState();
            var removed = new List<string>();
            s.VehicleRemoved += removed.Add;
            s.Apply(Loc("T1", "V1", 10, 25, "Z-BODY"), 0);
            s.Apply(new InspectionMessage { vin = "V1", result = "NG" });
            s.Apply(new EquipmentMessage { equipId = "EQ-BODY-01", status = "RUN", counter = 3 });
            s.Apply(new AlarmMessage { level = "CRITICAL" }, 0);

            s.Clear();

            Assert.Empty(s.Vehicles);
            Assert.Empty(s.Alarms);
            Assert.Equal(0, s.NgCount);
            Assert.Equal(0, s.PendingRepairCount);
            Assert.Equal("STOP", s.Equipments["EQ-BODY-01"].Status);
            Assert.Equal(0, s.Equipments["EQ-BODY-01"].Counter);
            Assert.Equal(new[] { "T1" }, removed);
        }
    }
}
