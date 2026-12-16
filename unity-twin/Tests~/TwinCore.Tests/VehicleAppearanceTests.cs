using System.Collections.Generic;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class VehicleAppearanceTests
    {
        [Theory]
        [InlineData("Z-BODY", 50f, BuildStage.BodyInWhite)]
        [InlineData("Z-PAINT", 120f, BuildStage.Primer)]
        [InlineData("Z-PAINT", 160f, BuildStage.Painted)]
        [InlineData("Z-TRIM", 240f, BuildStage.Trimmed)]
        [InlineData("Z-TRIM", 270f, BuildStage.Complete)]
        [InlineData("Z-INSP", 350f, BuildStage.Complete)]
        public void StageFollowsZoneAndProgress(string zone, float x, BuildStage expected)
        {
            Assert.Equal(expected, VehicleAppearance.StageFor(zone, x, FactoryLayout.LineY));
        }

        [Fact]
        public void UnknownZoneFallsBackToPosition()
        {
            Assert.Equal(BuildStage.Painted, VehicleAppearance.StageFor("Z-NONE", 150f, FactoryLayout.LineY));
            Assert.Equal(BuildStage.BodyInWhite, VehicleAppearance.StageFor(null, -50f, -50f));
            Assert.Equal(BuildStage.Complete, VehicleAppearance.StageFor(null, 500f, -50f));
        }

        [Fact]
        public void StageFlagsMatchAssemblyOrder()
        {
            Assert.True(VehicleAppearance.OnSkid(BuildStage.Painted));
            Assert.False(VehicleAppearance.OnSkid(BuildStage.Trimmed));
            Assert.False(VehicleAppearance.ShowsPaint(BuildStage.Primer));
            Assert.True(VehicleAppearance.HasGlass(BuildStage.Trimmed));
            Assert.False(VehicleAppearance.HasWheels(BuildStage.Trimmed));
            Assert.True(VehicleAppearance.HasWheels(BuildStage.Complete));
        }

        [Fact]
        public void PaintAndStyleAreStablePerVinAndVary()
        {
            Assert.Equal(VehicleAppearance.PaintFor("KMH000001", "T1").Rgb, VehicleAppearance.PaintFor("KMH000001", "T9").Rgb);
            Assert.Equal(VehicleAppearance.StyleFor(null, "TAG-7"), VehicleAppearance.StyleFor("", "TAG-7"));
            var paints = new HashSet<int>();
            var styles = new HashSet<BodyStyle>();
            for (int i = 0; i < 40; i++)
            {
                paints.Add(VehicleAppearance.PaintFor("VIN" + i, null).Rgb);
                styles.Add(VehicleAppearance.StyleFor("VIN" + i, null));
            }
            Assert.True(paints.Count >= 5);
            Assert.Equal(3, styles.Count);
        }
    }

    public class TrackPathTests
    {
        private const float L = FactoryLayout.LineY;

        [Fact]
        public void MainLineAlwaysFacesDownstreamUnlessClearlyReversing()
        {
            Assert.Equal(90f, TrackPath.HeadingDegrees(100f, L, 1f, 0.3f, 0f));
            Assert.Equal(90f, TrackPath.HeadingDegrees(100f, L, 0f, 0f, 270f));
            Assert.Equal(270f, TrackPath.HeadingDegrees(100f, L, -2f, 0f, 90f));
        }

        [Fact]
        public void VerticalMovesOffTheLineTurnSideways()
        {
            Assert.Equal(180f, TrackPath.HeadingDegrees(350f, 35f, 0.1f, 3f, 90f));
            Assert.Equal(0f, TrackPath.HeadingDegrees(350f, 35f, 0f, -3f, 90f));
        }

        [Fact]
        public void StationaryOffLineKeepsPreviousHeading()
        {
            Assert.Equal(180f, TrackPath.HeadingDegrees(350f, 40f, 0f, 0f, 180f));
        }

        [Fact]
        public void TrackerTurnsLengthwiseWhenLeavingTheLineForTheLift()
        {
            var tracker = new HeadingTracker();
            Assert.Equal(90f, tracker.Update(338f, L));
            Assert.Equal(90f, tracker.Update(344f, L));
            Assert.Equal(90f, tracker.Update(350f, L));
            Assert.Equal(180f, tracker.Update(350f, L + 6f));
            Assert.Equal(180f, tracker.Update(350f, 65f));
            Assert.Equal(180f, tracker.Update(350f, 74.5f));
            Assert.Equal(270f, tracker.Update(340f, 74.5f));
            Assert.Equal(270f, tracker.Update(308f, 74.5f));
            Assert.Equal(0f, tracker.Update(308f, 60f));
            Assert.Equal(0f, tracker.Update(308f, L));
            Assert.Equal(90f, tracker.Update(314f, L));
        }

        [Fact]
        public void TrackerIgnoresReadNoiseWhileStopped()
        {
            var tracker = new HeadingTracker();
            tracker.Update(350f, 55f);
            Assert.Equal(180f, tracker.Update(350f, 65f));
            foreach (var y in new[] { 65.4f, 64.6f, 65.5f, 64.5f, 65.1f })
                Assert.Equal(180f, tracker.Update(350f, y));
        }
    }

    public class VisualOptionTests
    {
        [Fact]
        public void DefaultsToRealistic()
        {
            Assert.Equal(VisualStyle.Realistic, new TwinOptions().Visual);
        }

        [Fact]
        public void ParsesVisualAndCaptureArgs()
        {
            var o = new TwinOptions();
            o.ApplyArgs(new[] { "player.exe", "-twinVisual", "simple", "-twinCapture", @"C:\shots" });
            Assert.Equal(VisualStyle.Simple, o.Visual);
            Assert.Equal(@"C:\shots", o.CaptureDir);
        }

        [Fact]
        public void IgnoresUnknownVisual()
        {
            var o = new TwinOptions();
            o.ApplyArgs(new[] { "-twinVisual", "ultra" });
            Assert.Equal(VisualStyle.Realistic, o.Visual);
        }
    }
}
