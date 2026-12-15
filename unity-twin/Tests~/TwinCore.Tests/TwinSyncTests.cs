using System.Collections.Generic;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class TwinSyncTests
    {
        private static TwinChange C(string id, string type, string prop, string value, string quality = "GOOD") =>
            new TwinChange { entityId = id, entityType = type, prop = prop, value = value, quality = quality, sourceTs = "2026-12-15T00:00:00Z" };

        private static TwinDeltaFrame F(long seq, params TwinChange[] changes) => new TwinDeltaFrame { seq = seq, changes = changes };

        [Fact]
        public void Sequencer_buffers_until_snapshot_and_drops_already_covered_frames()
        {
            var applied = new List<long>();
            var seq = new DeltaSequencer(f => applied.Add(f.seq));
            seq.Offer(F(5), 0);
            seq.Offer(F(6), 0);
            seq.Offer(F(7), 0);
            Assert.Empty(applied);
            Assert.Equal(SyncPhase.NeedsSnapshot, seq.Phase);

            seq.LoadSnapshot(5);

            Assert.Equal(new long[] { 6, 7 }, applied);
            Assert.Equal(7, seq.LastSeq);
            Assert.Equal(SyncPhase.Synced, seq.Phase);
        }

        [Fact]
        public void Sequencer_reorders_ignores_duplicates_and_requests_catch_up_after_gap_timeout()
        {
            var applied = new List<long>();
            var seq = new DeltaSequencer(f => applied.Add(f.seq)) { GapTimeout = 0.5 };
            seq.LoadSnapshot(10);

            seq.Offer(F(12), 1.0);
            Assert.Empty(applied);
            Assert.Null(seq.CatchUpFrom(1.2));
            seq.Offer(F(11), 1.3);
            Assert.Equal(new long[] { 11, 12 }, applied);
            seq.Offer(F(12), 1.4);
            Assert.Equal(1, seq.Duplicates);

            seq.Offer(F(15), 2.0);
            Assert.Null(seq.CatchUpFrom(2.2));
            Assert.Equal(13, seq.CatchUpFrom(2.6));
            Assert.Null(seq.CatchUpFrom(2.7));
            Assert.Equal(SyncPhase.CatchingUp, seq.Phase);

            seq.ApplyPage(new TwinDeltaPage { from = 13, headSeq = 15, frames = new[] { F(13), F(14), F(15) } }, 2.8);

            Assert.Equal(new long[] { 11, 12, 13, 14, 15 }, applied);
            Assert.Equal(SyncPhase.Synced, seq.Phase);
            Assert.Equal(0, seq.PendingCount);
        }

        [Fact]
        public void Sequencer_requires_snapshot_when_pending_overflows()
        {
            var seq = new DeltaSequencer(_ => { }) { MaxPending = 3 };
            seq.LoadSnapshot(0);
            for (int i = 2; i <= 5; i++) seq.Offer(F(i), 0);
            Assert.Equal(SyncPhase.NeedsSnapshot, seq.Phase);
            Assert.Equal(0, seq.PendingCount);
        }

        [Fact]
        public void Adapter_projects_snapshot_and_deltas_into_twin_state()
        {
            var state = new TwinState { AutoPrune = false };
            var adapter = new TwinSyncAdapter(m => state.Apply(m, 1));
            adapter.LoadSnapshot(new TwinSnapshot
            {
                seq = 3,
                entities = new[]
                {
                    new TwinEntityView
                    {
                        entityId = "vehicle:T1", entityType = "VEHICLE",
                        props = new[]
                        {
                            new TwinPropValue { prop = "vin", value = "VIN1" },
                            new TwinPropValue { prop = "x", value = "350" },
                            new TwinPropValue { prop = "y", value = "25.5" },
                            new TwinPropValue { prop = "zone", value = "Z-INSP" },
                        },
                    },
                    new TwinEntityView
                    {
                        entityId = "inspection:VIN1", entityType = "INSPECTION",
                        props = new[] { new TwinPropValue { prop = "result", value = "NG" }, new TwinPropValue { prop = "defectCode", value = "PT01" } },
                    },
                    new TwinEntityView
                    {
                        entityId = "equipment:EQ-INSP-01", entityType = "EQUIPMENT",
                        props = new[] { new TwinPropValue { prop = "status", value = "RUN" }, new TwinPropValue { prop = "counter", value = "42" } },
                    },
                },
            });

            var v = state.Vehicles["T1"];
            Assert.Equal("VIN1", v.Vin);
            Assert.Equal(25.5f, v.Y);
            Assert.True(v.Ng);
            Assert.Equal("PT01", v.DefectCode);
            Assert.Equal("RUN", state.Equipments["EQ-INSP-01"].Status);
            Assert.Equal(42, state.Equipments["EQ-INSP-01"].Counter);

            adapter.ApplyFrame(F(4, C("vehicle:T1", "VEHICLE", "x", "360", "UNCERTAIN")));
            Assert.Equal(360f, state.Vehicles["T1"].X);
            Assert.Equal("Z-INSP", state.Vehicles["T1"].ZoneId);
            Assert.Equal(TwinQuality.Uncertain, state.Vehicles["T1"].Quality);

            adapter.ApplyFrame(F(5, C("vehicle:T1", "VEHICLE", "_removed", null)));
            Assert.False(state.Vehicles.ContainsKey("T1"));
        }

        [Fact]
        public void Adapter_emits_alarm_once_and_inspection_only_when_judged()
        {
            var state = new TwinState();
            var adapter = new TwinSyncAdapter(m => state.Apply(m, 1));
            adapter.ApplyFrame(F(1, C("alarm:7", "ALARM", "level", "CRITICAL"), C("alarm:7", "ALARM", "source", "EQ-BODY-01")));
            adapter.ApplyFrame(F(2, C("alarm:7", "ALARM", "message", "updated")));
            adapter.ApplyFrame(F(3, C("inspection:VIN9", "INSPECTION", "result", "OK")));
            adapter.ApplyFrame(F(4, C("inspection:VIN9", "INSPECTION", "terminalId", "PDA-2")));

            Assert.Single(state.Alarms);
            Assert.Equal(7, state.Alarms[0].AlarmId);
            Assert.Equal("EQ-BODY-01", state.Alarms[0].Source);
            Assert.Equal(1, state.OkCount);
        }

        [Fact]
        public void Adapter_tracks_commands_and_tag_health()
        {
            var state = new TwinState();
            var adapter = new TwinSyncAdapter(m => state.Apply(m, 1));
            adapter.ApplyFrame(F(1,
                C("command:abc", "COMMAND", "equipId", "EQ-INSP-01"),
                C("command:abc", "COMMAND", "command", "LAMP_ON"),
                C("command:abc", "COMMAND", "status", "PENDING"),
                C("tag:T1", "TAG", "battery", "12.5")));
            Assert.True(state.Commands["abc"].Pending);
            Assert.Equal(1, state.CountLowBatteryTags());

            adapter.ApplyFrame(F(2, C("command:abc", "COMMAND", "status", "EXECUTED"), C("command:abc", "COMMAND", "decidedBy", "admin")));
            Assert.Equal("EXECUTED", state.Commands["abc"].Status);
            Assert.Equal("admin", state.Commands["abc"].DecidedBy);
            Assert.Equal("LAMP_ON", state.Commands["abc"].Command);

            adapter.ApplyFrame(F(3, C("command:abc", "COMMAND", "_removed", null)));
            Assert.Empty(state.Commands);
        }

        [Fact]
        public void State_flags_stale_vehicles_without_pruning_in_delta_mode()
        {
            var state = new TwinState { AutoPrune = false, VehicleStaleAfter = 10 };
            state.Apply(new LocationMessage { tagId = "T1", x = 10, y = 25, zoneId = "Z-BODY" }, 0);
            Assert.Equal(0, state.PruneStale(100));
            Assert.Single(state.Vehicles);
            Assert.False(state.IsStale(state.Vehicles["T1"], 5));
            Assert.True(state.IsStale(state.Vehicles["T1"], 11));
            Assert.Equal(1, state.CountStaleVehicles(11));
        }
    }
}