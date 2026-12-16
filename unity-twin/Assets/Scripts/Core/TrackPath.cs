using System;

namespace SmartFactory.Twin.Core
{
    public static class TrackPath
    {
        public const float MainLineBand = 4f;
        public const float MinMove = 0.05f;
        public const float TurnMove = 1.5f;

        public static float HeadingDegrees(float x, float y, float dx, float dy, float previous)
        {
            float ax = Math.Abs(dx);
            float ay = Math.Abs(dy);
            bool onMainLine = Math.Abs(y - FactoryLayout.LineY) <= MainLineBand;
            if (ay > MinMove && ay > ax * 2f && (!onMainLine || ax < MinMove))
            {
                return dy > 0 ? 180f : 0f;
            }
            if (onMainLine) return dx < -MinMove && ax > ay ? 270f : 90f;
            if (ax > MinMove) return dx > 0 ? 90f : 270f;
            return previous;
        }
    }

    public sealed class HeadingTracker
    {
        private float anchorX;
        private float anchorY;
        private bool anchored;

        public float Heading { get; private set; } = 90f;

        public float Update(float x, float y)
        {
            if (!anchored)
            {
                anchored = true;
                anchorX = x;
                anchorY = y;
                Heading = TrackPath.HeadingDegrees(x, y, 0f, 0f, Heading);
                return Heading;
            }
            float dx = x - anchorX;
            float dy = y - anchorY;
            if (dx * dx + dy * dy < TrackPath.TurnMove * TrackPath.TurnMove) return Heading;
            Heading = TrackPath.HeadingDegrees(x, y, dx, dy, Heading);
            anchorX = x;
            anchorY = y;
            return Heading;
        }
    }
}
