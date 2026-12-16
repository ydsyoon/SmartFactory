using System;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class VehicleSpacingTests
    {
        private static float Dist(VehicleSpacing s, int a, int b)
        {
            float dx = s.X(a) - s.X(b), dy = s.Y(a) - s.Y(b);
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        [Fact]
        public void Follower_stops_at_gap_behind_leader()
        {
            var s = new VehicleSpacing(6f);
            int leader = s.Add(20, 25, true);
            int follower = s.Add(10, 25, true);

            Assert.True(s.Step(follower, 12, 25));
            Assert.False(s.Step(follower, 19, 25));
            Assert.True(Dist(s, leader, follower) >= 6f - 1e-3f);
            Assert.True(s.X(follower) > 12f);
        }

        [Fact]
        public void Overlapping_bodies_may_separate_but_not_close_in()
        {
            var s = new VehicleSpacing(6f);
            int a = s.Add(0, 0, true);
            int b = s.Add(3, 0, true);

            Assert.False(s.Step(b, 1, 0));
            Assert.Equal(3f, s.X(b), 3);
            Assert.True(s.Step(b, 5, 0));
            Assert.Equal(5f, s.X(b), 3);
            Assert.True(Dist(s, a, b) > 3f);
        }

        [Fact]
        public void Merging_vehicle_waits_for_line_vehicle_to_pass()
        {
            var s = new VehicleSpacing(6f);
            int line = s.Add(300, 25, true);
            int merge = s.Add(305, 34, true);

            Assert.False(s.Step(merge, 305, 25));
            Assert.True(Dist(s, line, merge) >= 6f - 1e-3f);

            s.Place(line, 320, 25);
            Assert.True(s.Step(merge, 305, 25));
        }

        [Fact]
        public void Stale_bodies_do_not_block()
        {
            var s = new VehicleSpacing(6f);
            s.Add(20, 25, false);
            int mover = s.Add(10, 25, true);

            Assert.True(s.IsFree(mover, 20, 25));
            Assert.True(s.Step(mover, 20, 25));
        }

        [Fact]
        public void IsFree_checks_every_blocking_body()
        {
            var s = new VehicleSpacing(6f);
            s.Add(0, 0, true);
            s.Add(30, 0, true);
            int me = s.Add(15, 10, true);

            Assert.True(s.IsFree(me, 15, 0));
            Assert.False(s.IsFree(me, 26, 0));
            Assert.False(s.IsFree(me, 2, 2));
        }

        [Fact]
        public void Random_targets_never_bring_spaced_vehicles_closer_than_gap()
        {
            var rng = new Random(7);
            var s = new VehicleSpacing(6f);
            for (int i = 0; i < 25; i++) s.Add(i * 8f, (i % 3) * 9f, true);

            for (int frame = 0; frame < 4000; frame++)
            {
                for (int i = 0; i < s.Count; i++)
                {
                    float tx = s.X(i) + (float)(rng.NextDouble() * 6 - 3);
                    float ty = s.Y(i) + (float)(rng.NextDouble() * 6 - 3);
                    s.Step(i, tx, ty);
                }
            }

            for (int a = 0; a < s.Count; a++)
                for (int b = a + 1; b < s.Count; b++)
                    Assert.True(Dist(s, a, b) >= 6f - 1e-2f, $"{a}-{b} {Dist(s, a, b)}");
        }
    }
}
