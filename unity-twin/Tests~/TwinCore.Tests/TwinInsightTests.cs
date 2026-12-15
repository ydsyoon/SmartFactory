using System;
using System.Linq;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class TwinInsightTests
    {
        private static LocationMessage Loc(string tag, float x, string zone) =>
            new LocationMessage { tagId = tag, vin = "V" + tag, x = x, y = 25, zoneId = zone };

        [Fact]
        public void Timeline_replays_past_state_and_returns_to_live()
        {
            var state = new TwinState { AutoPrune = false };
            var timeline = new TwinTimeline(state);
            timeline.Ingest(Loc("T1", 50, "Z-BODY"), 1);
            timeline.Ingest(Loc("T1", 150, "Z-PAINT"), 2);
            timeline.Ingest(Loc("T2", 10, "Z-BODY"), 3);
            timeline.Ingest(new VehicleGoneMessage { tagId = "T1" }, 4);
            Assert.Single(state.Vehicles);

            timeline.Seek(2.5);
            Assert.Equal(TimelineMode.Replay, timeline.Mode);
            Assert.Single(state.Vehicles);
            Assert.Equal("Z-PAINT", state.Vehicles["T1"].ZoneId);

            timeline.Ingest(Loc("T3", 20, "Z-BODY"), 5);
            Assert.False(state.Vehicles.ContainsKey("T3"));

            timeline.Speed = 2;
            timeline.AdvanceReplay(0.5);
            Assert.Equal(3.5, timeline.Playhead, 3);
            Assert.True(state.Vehicles.ContainsKey("T2"));
            Assert.True(state.Vehicles.ContainsKey("T1"));

            timeline.GoLive();
            Assert.Equal(TimelineMode.Live, timeline.Mode);
            Assert.Equal(new[] { "T2", "T3" }, state.Vehicles.Keys.OrderBy(k => k).ToArray());
        }

        [Fact]
        public void Timeline_returns_to_live_when_replay_reaches_end()
        {
            var state = new TwinState { AutoPrune = false };
            var timeline = new TwinTimeline(state);
            timeline.Ingest(Loc("T1", 50, "Z-BODY"), 1);
            timeline.Ingest(Loc("T2", 10, "Z-BODY"), 3);
            timeline.Seek(1.5);
            Assert.False(state.Vehicles.ContainsKey("T2"));

            timeline.Speed = 10;
            timeline.AdvanceReplay(1);

            Assert.Equal(TimelineMode.Live, timeline.Mode);
            Assert.False(timeline.Paused);
            Assert.True(state.Vehicles.ContainsKey("T2"));
        }

        [Fact]
        public void Timeline_trims_records_outside_window()
        {
            var state = new TwinState();
            var timeline = new TwinTimeline(state) { WindowSeconds = 10 };
            for (int i = 0; i <= 30; i++) timeline.Ingest(new EquipmentMessage { equipId = "EQ-BODY-01", status = "RUN", counter = i }, i);
            Assert.Equal(11, timeline.Count);
            Assert.Equal(20, timeline.Start);
        }

        [Fact]
        public void Analytics_measures_stage_times_throughput_eta_and_bottleneck()
        {
            var a = new LineAnalytics { DefaultStageSeconds = 5 };
            double t = 0;
            for (int car = 0; car < 4; car++)
            {
                string tag = "T" + car;
                double s = car * 10;
                a.Observe(Loc(tag, 10, "Z-BODY"), s);
                a.Observe(Loc(tag, 110, "Z-PAINT"), s + 8);
                a.Observe(Loc(tag, 210, "Z-TRIM"), s + 16);
                a.Observe(Loc(tag, 310, "Z-INSP"), s + 36);
                a.Observe(Loc(tag, 410, null), s + 44);
                t = s + 44;
            }
            Assert.Equal(8, a.StageSeconds("Z-BODY"), 6);
            Assert.Equal(20, a.StageSeconds("Z-TRIM"), 6);
            Assert.Equal("Z-TRIM", a.Bottleneck());
            Assert.Equal(4, a.Completed);
            Assert.Equal(44, a.AvgLeadTime, 6);
            Assert.Equal(4 * 3600.0 / 74, a.ThroughputPerHour(t), 3);

            var state = new TwinState();
            state.Apply(Loc("X", 120, "Z-PAINT"), 100);
            a.Observe(Loc("X", 120, "Z-PAINT"), 100);
            Assert.Equal(8 - 3 + 20 + 8, a.EtaSeconds(state.Vehicles["X"], 103), 6);
        }

        [Fact]
        public void Analytics_computes_oee_from_status_time_and_counter()
        {
            var a = new LineAnalytics { IdealCycleSeconds = 5 };
            a.Observe(new EquipmentMessage { equipId = "EQ-BODY-01", status = "RUN", counter = 0 }, 0);
            a.Observe(new EquipmentMessage { equipId = "EQ-BODY-01", status = "ALARM", counter = 12 }, 80);
            a.Observe(new EquipmentMessage { equipId = "EQ-BODY-01", status = "RUN", counter = 12 }, 100);
            var oee = a.Oee("EQ-BODY-01", 100);
            Assert.Equal(0.8, oee.Availability, 6);
            Assert.Equal(0.75, oee.Performance, 6);
            Assert.Equal(1, oee.Quality, 6);
            Assert.Equal(0.6, oee.Oee, 6);
            Assert.Equal(1, a.RecentTransitions("EQ-BODY-01", "ALARM", 0));
        }

        [Fact]
        public void Root_cause_ranks_upstream_stop_and_repeated_alarms()
        {
            var state = new TwinState();
            var a = new LineAnalytics();
            void Eq(string id, string status, double t)
            {
                var m = new EquipmentMessage { equipId = id, status = status };
                state.Apply(m, t);
                a.Observe(m, t);
            }
            foreach (var e in FactoryLayout.Equipments) Eq(e.EquipId, "RUN", 0);
            for (int i = 0; i < 3; i++)
            {
                Eq("EQ-TRIM-01", "ALARM", 10 + i * 20);
                Eq("EQ-TRIM-01", "RUN", 15 + i * 20);
            }
            Eq("EQ-PAINT-01", "ALARM", 95);
            Eq("EQ-TRIM-01", "ALARM", 100);

            var causes = new RootCauseAnalyzer().Analyze(state, a, "EQ-TRIM-01", 101);

            Assert.Equal("REPEAT", causes[0].Code);
            Assert.Contains(causes, c => c.Code == "STARVED" && c.Title.Contains("EQ-PAINT-01"));
            Assert.Contains(causes, c => c.Code == "SELF");
            Assert.DoesNotContain(causes, c => c.Code == "BLOCKED");
            Assert.True(causes.Zip(causes.Skip(1), (x, y) => x.Score >= y.Score).All(ok => ok));
        }

        [Fact]
        public void Root_cause_reports_stale_equipment_data()
        {
            var state = new TwinState();
            state.Apply(new EquipmentMessage { equipId = "EQ-BODY-01", status = "RUN", quality = "UNCERTAIN" }, 0);
            var causes = new RootCauseAnalyzer().Analyze(state, new LineAnalytics(), "EQ-BODY-01", 1);
            Assert.Equal("DATA", causes[0].Code);
        }

        [Fact]
        public void Root_cause_reports_recent_recovered_alarm_of_target()
        {
            var state = new TwinState();
            var a = new LineAnalytics();
            var msgs = new[]
            {
                (new EquipmentMessage { equipId = "EQ-PAINT-01", status = "RUN", quality = "GOOD", counter = 1 }, 0.0),
                (new EquipmentMessage { equipId = "EQ-PAINT-01", status = "ALARM", quality = "GOOD", counter = 1 }, 10.0),
                (new EquipmentMessage { equipId = "EQ-PAINT-01", status = "RUN", quality = "GOOD", counter = 2 }, 20.0),
            };
            foreach (var (m, t) in msgs)
            {
                state.Apply(m, t);
                a.Observe(m, t);
            }

            var causes = new RootCauseAnalyzer().Analyze(state, a, "EQ-PAINT-01", 25);

            var self = Assert.Single(causes, c => c.Code == "SELF");
            Assert.Contains("복구", self.Title);
            Assert.Contains("RUN→ALARM", self.Evidence);
        }

        [Fact]
        public void WhatIf_is_deterministic_and_finds_slowest_station_as_bottleneck()
        {
            var sc = new WhatIfScenario
            {
                ArrivalInterval = 5,
                CycleSeconds = new double[] { 4, 4, 9, 4 },
                NgRate = 0,
                MtbfSeconds = 0,
                HorizonSeconds = 3600,
            };
            var r1 = WhatIfSimulator.Run(sc);
            var r2 = WhatIfSimulator.Run(sc.Clone());

            Assert.Equal(r1.Completed, r2.Completed);
            Assert.Equal("Z-TRIM", r1.Bottleneck);
            Assert.InRange(r1.ThroughputPerHour, 3600 / 9.0 * 0.95, 3600 / 9.0 * 1.05);
            Assert.True(r1.Stations[0].Blocked > 0.3);
            Assert.True(r1.Stations[3].Starved > 0.4);

            sc.CycleSeconds[2] = 4;
            var improved = WhatIfSimulator.Run(sc);
            Assert.InRange(improved.ThroughputPerHour, 3600 / 5.0 * 0.95, 3600 / 5.0 * 1.05);
            Assert.True(improved.AvgLeadTime < r1.AvgLeadTime);
        }

        [Fact]
        public void WhatIf_rework_and_failures_reduce_capacity()
        {
            var baseSc = new WhatIfScenario { ArrivalInterval = 6, CycleSeconds = new double[] { 5, 5, 5, 5 }, NgRate = 0, MtbfSeconds = 0, HorizonSeconds = 3600 };
            var stressed = baseSc.Clone();
            stressed.NgRate = 0.5;
            stressed.MtbfSeconds = 60;
            stressed.MttrSeconds = 20;
            var a = WhatIfSimulator.Run(baseSc);
            var b = WhatIfSimulator.Run(stressed);
            Assert.True(b.Reworked > 0);
            Assert.True(b.ThroughputPerHour < a.ThroughputPerHour);
            Assert.True(b.Stations.Sum(s => s.Down) > 0);
            Assert.Throws<ArgumentException>(() => WhatIfSimulator.Run(new WhatIfScenario { CycleSeconds = new double[] { 1 } }));
        }

        [Fact]
        public void Heatmap_accumulates_by_cell_and_decays()
        {
            var h = new HeatmapGrid(400, 80, 10) { HalfLifeSeconds = 10 };
            Assert.Equal(40, h.Columns);
            Assert.Equal(8, h.Rows);
            Assert.True(h.Add(355, 25, 2));
            Assert.True(h.Add(359, 21, 2));
            Assert.False(h.Add(-1, 5, 1));
            Assert.Equal(4, h[35, 2]);
            Assert.Equal(1, h.Normalized(35, 2));
            h.Decay(10);
            Assert.Equal(2, h[35, 2], 4);
            Assert.Equal(2, h.Max, 4);
        }
    }
}