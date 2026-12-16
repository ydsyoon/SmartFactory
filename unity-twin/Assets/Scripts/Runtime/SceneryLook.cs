using UnityEngine;

namespace SmartFactory.Twin
{
    public static class SceneryLook
    {
        public static Material Asphalt => TwinMaterials.Lit("Asphalt", new Color(0.36f, 0.36f, 0.37f), 0f, 0.22f,
            TwinTextures.Asphalt, new Vector2(0.25f, 0.25f));
        public static Material Grass => TwinMaterials.Lit("Grass", new Color(0.27f, 0.33f, 0.2f), 0f, 0.06f,
            TwinTextures.Asphalt, new Vector2(0.03f, 0.03f));
        public static Material Concrete => TwinMaterials.Lit("Concrete Slab", new Color(0.78f, 0.77f, 0.74f), 0f, 0.38f,
            TwinTextures.Concrete, new Vector2(1f / 6f, 1f / 6f), TwinTextures.ConcreteNormal, 0.5f);
        public static Material Curb => TwinMaterials.Lit("Concrete Curb", new Color(0.66f, 0.66f, 0.64f), 0f, 0.25f,
            TwinTextures.Concrete, new Vector2(0.5f, 0.5f));
        public static Material LineYellow => TwinMaterials.Lit("Paint Yellow", new Color(0.95f, 0.72f, 0.06f), 0f, 0.62f);
        public static Material LineWhite => TwinMaterials.Lit("Paint White", new Color(0.88f, 0.88f, 0.86f), 0f, 0.6f);
        public static Material LineRed => TwinMaterials.Lit("Paint Red", new Color(0.75f, 0.1f, 0.08f), 0f, 0.6f);
        public static Material LineBlack => TwinMaterials.Lit("Paint Black", new Color(0.05f, 0.05f, 0.05f), 0f, 0.6f);
        public static Material Walkway => TwinMaterials.Lit("Walkway Green", new Color(0.2f, 0.46f, 0.3f), 0f, 0.7f,
            TwinTextures.Epoxy, new Vector2(0.33f, 0.33f));

        public static Material Steel => TwinMaterials.Lit("Structural Steel", new Color(0.46f, 0.49f, 0.53f), 0.6f, 0.45f);
        public static Material SteelDark => TwinMaterials.Lit("Steel Dark", new Color(0.16f, 0.17f, 0.19f), 0.6f, 0.45f);
        public static Material Galvanized => TwinMaterials.Lit("Galvanized", new Color(0.7f, 0.71f, 0.72f), 0.9f, 0.55f,
            TwinTextures.BrushedMetal, new Vector2(0.5f, 0.5f));
        public static Material Sprinkler => TwinMaterials.Lit("Sprinkler Red", new Color(0.7f, 0.06f, 0.05f), 0.2f, 0.6f);
        public static Material Guard => TwinMaterials.Lit("Guard Yellow", new Color(0.96f, 0.74f, 0.05f), 0f, 0.55f);
        public static Material Wall => TwinMaterials.Lit("Wall Panel", new Color(0.8f, 0.82f, 0.84f), 0.35f, 0.42f,
            TwinTextures.Panel, new Vector2(0.25f, 0.0625f), TwinTextures.PanelNormal, 0.8f);
        public static Material WallBlue => TwinMaterials.Lit("Wall Panel Blue", new Color(0.2f, 0.33f, 0.52f), 0.35f, 0.45f,
            TwinTextures.Panel, new Vector2(0.25f, 0.0625f), TwinTextures.PanelNormal, 0.8f);
        public static Material Shutter => TwinMaterials.Lit("Roller Shutter", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.4f,
            TwinTextures.BrushedMetal, new Vector2(0.5f, 0.5f));
        public static Material Window => TwinMaterials.Emissive("Daylight Window", new Color(0.7f, 0.78f, 0.86f),
            new Color(1.25f, 1.4f, 1.6f));
        public static Material HighBay => TwinMaterials.Emissive("High Bay Lamp", Color.white, new Color(7f, 6.7f, 6.2f));
        public static Material LampHousing => TwinMaterials.Lit("Lamp Housing", new Color(0.25f, 0.26f, 0.28f), 0.7f, 0.6f);
        public static Material Sign => TwinMaterials.Lit("Sign Board", new Color(0.06f, 0.18f, 0.38f), 0.1f, 0.6f);

        public static Material Frame => TwinMaterials.Lit("Conveyor Frame", new Color(0.13f, 0.24f, 0.4f), 0.4f, 0.5f);
        public static Material Roller => TwinMaterials.Lit("Roller", new Color(0.74f, 0.75f, 0.77f), 0.95f, 0.75f);
        public static Material Slat => TwinMaterials.Lit("Slat", new Color(0.36f, 0.37f, 0.38f), 0.7f, 0.42f,
            TwinTextures.Panel, new Vector2(1.3f, 0.3f), TwinTextures.PanelNormal, 1.2f);
        public static Material Checker => TwinMaterials.Lit("Checker Plate", new Color(0.58f, 0.59f, 0.6f), 0.9f, 0.5f,
            TwinTextures.BrushedMetal, new Vector2(1f, 1f));
        public static Material Pit => TwinMaterials.Lit("Pit Dark", new Color(0.07f, 0.07f, 0.075f), 0.2f, 0.35f);

        public static Material FencePost => TwinMaterials.Lit("Fence Post", new Color(0.95f, 0.74f, 0.05f), 0f, 0.5f);
        public static Material FenceMesh => TwinMaterials.Glass("Fence Mesh", new Color(0.08f, 0.08f, 0.09f, 0.5f), 0.3f);
        public static Material BoothFrame => TwinMaterials.Lit("Booth Frame", new Color(0.9f, 0.91f, 0.92f), 0.2f, 0.62f);
        public static Material BoothGlass => TwinMaterials.Glass("Booth Glass", new Color(0.78f, 0.88f, 0.94f, 0.14f), 0.97f);
        public static Material BoothLight => TwinMaterials.Emissive("Booth Light", Color.white, new Color(4.5f, 4.6f, 4.8f));
        public static Material Oven => TwinMaterials.Lit("Oven Panel", new Color(0.74f, 0.75f, 0.76f), 0.75f, 0.5f,
            TwinTextures.BrushedMetal, new Vector2(0.5f, 0.5f));
        public static Material WaterGlass => TwinMaterials.Glass("Water Booth Glass", new Color(0.55f, 0.75f, 0.95f, 0.2f), 0.97f);

        public static Material Rack => TwinMaterials.Lit("Rack Upright", new Color(0.1f, 0.3f, 0.62f), 0.3f, 0.5f);
        public static Material RackBeam => TwinMaterials.Lit("Rack Beam", new Color(0.92f, 0.42f, 0.05f), 0.3f, 0.5f);
        public static Material ToteBlue => TwinMaterials.Lit("Tote Blue", new Color(0.12f, 0.32f, 0.7f), 0f, 0.55f);
        public static Material ToteGray => TwinMaterials.Lit("Tote Gray", new Color(0.32f, 0.34f, 0.36f), 0f, 0.5f);
        public static Material Cardboard => TwinMaterials.Lit("Cardboard", new Color(0.66f, 0.5f, 0.32f), 0f, 0.2f);
        public static Material Pallet => TwinMaterials.Lit("Pallet Wood", new Color(0.62f, 0.48f, 0.3f), 0f, 0.25f);
        public static Material SheetMetal => TwinMaterials.Lit("Sheet Metal", new Color(0.62f, 0.63f, 0.64f), 0.9f, 0.6f,
            TwinTextures.BrushedMetal);
        public static Material Gantry => TwinMaterials.Lit("Gantry Yellow", new Color(0.93f, 0.68f, 0.04f), 0.2f, 0.55f);
        public static Material TunnelLight => TwinMaterials.Emissive("Tunnel Light", Color.white, new Color(6f, 6f, 6.2f));
        public static Material Screen => TwinMaterials.Emissive("HMI Screen", new Color(0.05f, 0.1f, 0.15f),
            new Color(0.25f, 0.6f, 1.1f));
        public static Material OkGreen => TwinMaterials.Emissive("OK Green", new Color(0.1f, 0.6f, 0.2f),
            new Color(0.3f, 3f, 0.6f));
        public static Material LiftRed => TwinMaterials.Lit("Lift Red", new Color(0.72f, 0.08f, 0.07f), 0.2f, 0.55f);
        public static Material ToolCart => TwinMaterials.Lit("Tool Cart", new Color(0.78f, 0.1f, 0.08f), 0.3f, 0.6f);
        public static Material Bench => TwinMaterials.Lit("Workbench", new Color(0.36f, 0.4f, 0.45f), 0.4f, 0.45f);
        public static Material Wood => TwinMaterials.Lit("Bench Top", new Color(0.56f, 0.42f, 0.28f), 0f, 0.35f);
        public static Material Drum => TwinMaterials.Lit("Paint Drum", new Color(0.12f, 0.36f, 0.62f), 0.5f, 0.6f);
        public static Material Cabinet => TwinMaterials.Lit("Cabinet RAL7035", new Color(0.78f, 0.79f, 0.78f), 0.2f, 0.55f);
        public static Material Agv => TwinMaterials.Lit("AGV Orange", new Color(0.95f, 0.45f, 0.06f), 0.2f, 0.6f);
    }
}
