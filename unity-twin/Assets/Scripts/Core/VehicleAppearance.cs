namespace SmartFactory.Twin.Core
{
    public enum BuildStage
    {
        BodyInWhite,
        Primer,
        Painted,
        Trimmed,
        Complete,
    }

    public enum BodyStyle
    {
        Sedan,
        Hatchback,
        Suv,
    }

    public readonly struct PaintColor
    {
        public string Name { get; }
        public int Rgb { get; }
        public bool Metallic { get; }

        public PaintColor(string name, int rgb, bool metallic)
        {
            Name = name;
            Rgb = rgb;
            Metallic = metallic;
        }
    }

    public static class VehicleAppearance
    {
        public const float PrimerLength = 40f;
        public const float WheelMountOffset = 55f;

        public static readonly PaintColor[] Palette =
        {
            new PaintColor("Snow White Pearl", 0xE8E9EA, false),
            new PaintColor("Phantom Black", 0x0F1013, true),
            new PaintColor("Silky Silver", 0xA9ADB2, true),
            new PaintColor("Gravity Gray", 0x4A4E54, true),
            new PaintColor("Abyss Blue", 0x1B2C4D, true),
            new PaintColor("Ultimate Red", 0x8E1218, true),
            new PaintColor("Atlas White", 0xF2F2EE, false),
            new PaintColor("Ecotronic Gray", 0x7B8078, false),
        };

        public static BuildStage StageFor(string zoneId, float x, float y)
        {
            var zone = FactoryLayout.FindZone(zoneId) ?? FactoryLayout.Locate(x, y);
            if (zone == null)
            {
                return x < FactoryLayout.Width / 2f ? BuildStage.BodyInWhite : BuildStage.Complete;
            }
            switch (zone.ProcessCode)
            {
                case "BODY":
                    return BuildStage.BodyInWhite;
                case "PAINT":
                    return x < zone.X0 + PrimerLength ? BuildStage.Primer : BuildStage.Painted;
                case "TRIM":
                    return x < zone.X0 + WheelMountOffset ? BuildStage.Trimmed : BuildStage.Complete;
                default:
                    return BuildStage.Complete;
            }
        }

        public static bool HasGlass(BuildStage stage) => stage >= BuildStage.Trimmed;

        public static bool HasWheels(BuildStage stage) => stage == BuildStage.Complete;

        public static bool OnSkid(BuildStage stage) => stage <= BuildStage.Painted;

        public static bool ShowsPaint(BuildStage stage) => stage >= BuildStage.Painted;

        public static PaintColor PaintFor(string vin, string tagId) =>
            Palette[(int)(StableHash(Key(vin, tagId)) % (uint)Palette.Length)];

        public static BodyStyle StyleFor(string vin, string tagId) =>
            (BodyStyle)((StableHash(Key(vin, tagId)) / 7u) % 3u);

        private static string Key(string vin, string tagId) => string.IsNullOrEmpty(vin) ? tagId ?? "" : vin;

        public static uint StableHash(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return hash;
        }
    }
}
