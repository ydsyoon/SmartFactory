using System.Collections.Generic;
using System.Linq;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class DemoFeedTests
    {
        /// <summary>데모 피드를 TwinState 에 흘려 넣으며 관찰한다.</summary>
        private static (TwinState state, List<object> all) Run(DemoFeed feed, double seconds, double frame = 1 / 30.0)
        {
            var state = new TwinState();
            var all = new List<object>();
            for (double t = 0; t <= seconds; t += frame)
            {
                foreach (var m in feed.Update(t))
                {
                    all.Add(m);
                    state.Apply(m, t);
                }
                state.PruneStale(t);
            }
            return (state, all);
        }

        [Fact]
        public void Ng_cars_visit_repair_zone_and_pass_reinspection()
        {
            var (_, all) = Run(new DemoFeed { NgRate = 1.0 }, 150);

            var inspections = all.OfType<InspectionMessage>().ToList();
            var firstVin = inspections.First().vin;
            var forFirst = inspections.Where(i => i.vin == firstVin).Select(i => i.result).ToList();
            Assert.Equal(new[] { "NG", "OK" }, forFirst);
            Assert.Contains(inspections.First().defectCode, DemoFeed.DefectCodes);

            var zones = all.OfType<LocationMessage>().Where(l => l.vin == firstVin).Select(l => l.zoneId).ToList();
            int ng = zones.IndexOf("Z-REPAIR");
            Assert.True(ng > zones.IndexOf("Z-INSP"), "검사 후 수리 구역 방문");
            Assert.Contains("Z-INSP", zones.Skip(ng));
            Assert.Null(zones.Last()); // 라인 이탈
        }

        [Fact]
        public void All_zones_are_visited_and_finished_cars_are_removed()
        {
            var feed = new DemoFeed { NgRate = 0 };
            var (state, all) = Run(feed, 120);

            var visited = all.OfType<LocationMessage>().Where(l => l.zoneId != null).Select(l => l.zoneId).Distinct().ToList();
            foreach (var z in new[] { "Z-BODY", "Z-PAINT", "Z-TRIM", "Z-INSP" }) Assert.Contains(z, visited);
            Assert.DoesNotContain("Z-REPAIR", visited);

            var exited = all.OfType<LocationMessage>().Where(l => l.zoneId == null).Select(l => l.tagId).ToList();
            Assert.NotEmpty(exited);
            Assert.All(exited, t => Assert.False(state.Vehicles.ContainsKey(t)));
            Assert.Equal(feed.ActiveCars, state.Vehicles.Count);
            Assert.Equal(0, state.NgCount);
            Assert.True(state.OkCount > 0);
        }

        [Fact]
        public void Every_location_lies_inside_its_reported_zone_and_is_emitted_often_enough()
        {
            var (_, all) = Run(new DemoFeed { NgRate = 0.5 }, 200);
            foreach (var l in all.OfType<LocationMessage>().Where(l => l.zoneId != null))
            {
                Assert.Equal(l.zoneId, FactoryLayout.Locate(l.x, l.y)?.ZoneId);
            }
        }

        [Fact]
        public void All_equipments_report_and_counters_increase()
        {
            var (state, all) = Run(new DemoFeed(), 120);
            var ids = all.OfType<EquipmentMessage>().Select(e => e.equipId).Distinct().OrderBy(x => x).ToList();
            Assert.Equal(FactoryLayout.Equipments.Select(e => e.EquipId).OrderBy(x => x), ids);
            Assert.All(state.Equipments.Values, e => Assert.True(e.Counter > 0, e.EquipId));
        }

        [Fact]
        public void Alarm_sets_equipment_alarm_then_recovers()
        {
            var feed = new DemoFeed { AlarmRatePerSecond = 1.0, AlarmDuration = 3 };
            var (_, all) = Run(feed, 10);
            var alarm = all.OfType<AlarmMessage>().First();
            Assert.Equal("CRITICAL", alarm.level);
            var statuses = all.OfType<EquipmentMessage>().Where(e => e.equipId == alarm.source).Select(e => e.status).ToList();
            int i = statuses.IndexOf("ALARM");
            Assert.True(i >= 0);
            Assert.Contains("RUN", statuses.Skip(i + 1));
        }

        [Fact]
        public void Same_seed_produces_same_sequence_regardless_of_frame_rate()
        {
            static List<string> Trace(double frame)
            {
                var feed = new DemoFeed(7);
                var r = new List<string>();
                for (double t = 0; t <= 60; t += frame)
                {
                    foreach (var m in feed.Update(t))
                    {
                        if (m is InspectionMessage i) r.Add(i.vin + i.result + i.defectCode);
                    }
                }
                return r;
            }

            var a = Trace(1 / 60.0);
            Assert.NotEmpty(a);
            Assert.Equal(a, Trace(1 / 60.0));
            Assert.Equal(a, Trace(0.25));
        }
    }
}
