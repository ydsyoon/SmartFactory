using System;

namespace SmartFactory.Twin.Core
{
    public static class TrackPath
    {
        public const float MainLineBand = 4f;
        public const float MinMove = 0.05f;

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
}
