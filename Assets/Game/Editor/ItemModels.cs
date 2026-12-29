using UnityEngine;

namespace Guild.Editor
{
    /// <summary>Weapons and tools. Grip is at zero, the item goes up along Y, the front looks along Z.</summary>
    public static class ItemModels
    {
        public static readonly Color Wood = new Color(0.36f, 0.23f, 0.13f), DarkWood = new Color(0.24f, 0.15f, 0.09f), Leather = new Color(0.45f, 0.27f, 0.15f), Bone = new Color(0.85f, 0.8f, 0.68f),
            Magic = Shape.Shine(new Color(0.35f, 0.8f, 1f)), Cherry = new Color(0.6f, 0.1f, 0.14f);

        /// <summary>Blades, dark parts and ornaments. They change with the tier while a thing is built.</summary>
        public static Color Steel { get; private set; } = new Color(0.72f, 0.76f, 0.83f);
        public static Color Iron { get; private set; } = new Color(0.34f, 0.36f, 0.41f);
        public static Color Gold { get; private set; } = new Color(0.85f, 0.62f, 0.22f);

        public static Shape Build(ItemKind kind, int tier)
        {
            (Color, Color, Color) usual = (Steel, Iron, Gold);
            (Steel, Iron, Gold) = tier switch
            {
                1 => (new Color(0.56f, 0.55f, 0.52f), new Color(0.43f, 0.41f, 0.38f), new Color(0.58f, 0.47f, 0.3f)),
                2 => (new Color(0.86f, 0.6f, 0.3f), new Color(0.55f, 0.36f, 0.2f), new Color(0.92f, 0.74f, 0.4f)),
                3 => (new Color(0.62f, 0.64f, 0.69f), new Color(0.33f, 0.34f, 0.38f), new Color(0.48f, 0.47f, 0.5f)),
                _ => (new Color(0.82f, 0.9f, 1f), new Color(0.24f, 0.3f, 0.44f), new Color(0.95f, 0.72f, 0.26f)),
            };
            Shape made = Build(kind);
            (Steel, Iron, Gold) = usual;
            return made;
        }

        static Shape Build(ItemKind kind)
        {
            var s = new Shape();
            switch (kind)
            {
                case ItemKind.Sword:
                    s.Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.11f, 0f), 0.017f, 0.015f, Leather, 6);
                    s.Ball(new Vector3(0f, -0.125f, 0f), Vector3.one * 0.05f, Gold, 0f, 3, 6);
                    s.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.2f, 0.03f, 0.045f), Gold);
                    s.Ball(new Vector3(-0.1f, 0.125f, 0f), Vector3.one * 0.04f, Gold, 0f, 3, 5).Ball(new Vector3(0.1f, 0.125f, 0f), Vector3.one * 0.04f, Gold, 0f, 3, 5);
                    Blade(s, 0.135f, 0.84f, 0.1f, 0.06f, 0.016f, Steel);
                    s.Box(new Vector3(0f, 0.42f, 0f), new Vector3(0.014f, 0.5f, 0.019f), Iron);
                    break;
                case ItemKind.Hammer:
                    s.Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.42f, 0f), 0.018f, 0.016f, Wood, 6);
                    s.Box(new Vector3(0f, 0.41f, 0f), new Vector3(0.1f, 0.095f, 0.095f), Iron);
                    s.Block(new Vector3(0.085f, 0.41f, 0f), new Vector3(0.085f, 0.07f, 0.085f), new Vector3(0.11f, 0f, 0.11f), Steel, 0f, 0f, -90f);
                    s.Block(new Vector3(-0.1f, 0.41f, 0f), new Vector3(0.08f, 0.1f, 0.08f), new Vector3(0.015f, 0f, 0.08f), Steel, 0f, 0f, 90f);
                    break;
                case ItemKind.Axe:
                    s.Tube(new Vector3(0f, -0.14f, 0f), new Vector3(0f, 0.7f, 0f), 0.02f, 0.018f, DarkWood, 6);
                    s.Box(new Vector3(0f, 0.6f, 0f), new Vector3(0.06f, 0.14f, 0.06f), Iron);
                    s.Block(new Vector3(0f, 0.6f, 0.12f), new Vector3(0.03f, 0.18f, 0.12f), new Vector3(0.006f, 0f, 0.36f), Steel, 90f, 0f, 0f);
                    s.Block(new Vector3(0f, 0.6f, -0.08f), new Vector3(0.035f, 0.1f, 0.08f), new Vector3(0.01f, 0f, 0.03f), Iron, -90f, 0f, 0f);
                    break;
                case ItemKind.Spear:
                    s.Tube(new Vector3(0f, -0.45f, 0f), new Vector3(0f, 1.2f, 0f), 0.017f, 0.015f, Wood, 6);
                    s.Tube(new Vector3(0f, 1.13f, 0f), new Vector3(0f, 1.2f, 0f), 0.028f, 0.02f, Gold, 6);
                    Blade(s, 1.2f, 1.33f, 0.12f, 0.07f, 0.02f, Steel);
                    s.Box(new Vector3(0f, 1.08f, 0.02f), new Vector3(0.01f, 0.12f, 0.05f), new Color(0.6f, 0.12f, 0.12f));
                    break;
                case ItemKind.Dagger:
                    s.Tube(new Vector3(0f, -0.06f, 0f), new Vector3(0f, 0.07f, 0f), 0.015f, 0.013f, DarkWood, 6);
                    s.Box(new Vector3(0f, 0.075f, 0f), new Vector3(0.1f, 0.02f, 0.035f), Iron);
                    Blade(s, 0.085f, 0.27f, 0.09f, 0.04f, 0.012f, Steel);
                    break;
                case ItemKind.Shield:
                    // Held by the middle, the face looks along Z.
                    for (int i = -2; i <= 2; i++)
                        s.Box(new Vector3(i * 0.1f, 0f, 0.07f), new Vector3(0.095f, 0.6f - Mathf.Abs(i) * 0.09f, 0.03f), i % 2 == 0 ? Wood : DarkWood);
                    s.Box(new Vector3(0f, 0.16f, 0.09f), new Vector3(0.5f, 0.035f, 0.015f), Iron).Box(new Vector3(0f, -0.16f, 0.09f), new Vector3(0.5f, 0.035f, 0.015f), Iron);
                    s.Ball(new Vector3(0f, 0f, 0.09f), new Vector3(0.15f, 0.15f, 0.1f), Gold, 0f, 4, 8);
                    s.Box(new Vector3(0f, 0f, 0.02f), new Vector3(0.12f, 0.03f, 0.03f), Leather);
                    break;
                case ItemKind.Bow:
                    s.Box(Vector3.zero, new Vector3(0.028f, 0.16f, 0.034f), Leather);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        s.Tube(new Vector3(0f, 0.07f * side, 0f), new Vector3(0f, 0.34f * side, -0.03f), 0.016f, 0.013f, Wood, 5);
                        s.Tube(new Vector3(0f, 0.34f * side, -0.03f), new Vector3(0f, 0.58f * side, -0.14f), 0.013f, 0.007f, DarkWood, 5);
                    }
                    break;
                case ItemKind.Wand:
                    s.Tube(new Vector3(0f, -0.08f, 0f), new Vector3(0.004f, 0.16f, 0f), 0.015f, 0.011f, DarkWood, 6);
                    s.Tube(new Vector3(0.004f, 0.16f, 0f), new Vector3(0f, 0.3f, 0f), 0.012f, 0.009f, Wood, 6);
                    for (int i = 0; i < 3; i++)
                        s.Tube(new Vector3(0f, 0.29f, 0f), Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0.03f, 0.345f, 0f), 0.006f, 0f, Gold, 4);
                    s.Ball(new Vector3(0f, 0.34f, 0f), new Vector3(0.036f, 0.065f, 0.036f), Magic, 0f, 4, 5);
                    break;
                case ItemKind.Pickaxe:
                    s.Tube(new Vector3(0f, -0.14f, 0f), new Vector3(0f, 0.62f, 0f), 0.02f, 0.018f, Wood, 6);
                    s.Box(new Vector3(0f, 0.6f, 0f), new Vector3(0.06f, 0.08f, 0.1f), Iron);
                    s.Tube(new Vector3(0f, 0.61f, 0.04f), new Vector3(0f, 0.53f, 0.36f), 0.032f, 0f, Steel, 5).Tube(new Vector3(0f, 0.61f, -0.04f), new Vector3(0f, 0.54f, -0.3f), 0.032f, 0.008f, Steel, 5);
                    break;
                case ItemKind.Hatchet:
                    s.Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.5f, 0f), 0.018f, 0.016f, Wood, 6);
                    s.Block(new Vector3(0f, 0.44f, 0.07f), new Vector3(0.035f, 0.14f, 0.08f), new Vector3(0.006f, 0f, 0.18f), Steel, 90f, 0f, 0f);
                    s.Box(new Vector3(0f, 0.44f, -0.02f), new Vector3(0.045f, 0.08f, 0.07f), Iron);
                    break;
                case ItemKind.Greatsword:
                    s.Tube(new Vector3(0f, -0.26f, 0f), new Vector3(0f, 0.12f, 0f), 0.02f, 0.018f, Leather, 6).Ball(new Vector3(0f, -0.29f, 0f), Vector3.one * 0.07f, Gold, 0f, 4, 6);
                    s.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.34f, 0.045f, 0.06f), Gold);
                    Blade(s, 0.16f, 1.18f, 0.17f, 0.12f, 0.022f, Steel);
                    s.Box(new Vector3(0f, 0.6f, 0f), new Vector3(0.03f, 0.8f, 0.026f), Iron).Box(new Vector3(0f, 0.3f, 0f), new Vector3(0.02f, 0.14f, 0.03f), Shape.Shine(new Color(1f, 0.6f, 0.2f)));
                    break;
                case ItemKind.Mace:
                    s.Tube(new Vector3(0f, -0.12f, 0f), new Vector3(0f, 0.5f, 0f), 0.02f, 0.02f, DarkWood, 6).Tube(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.08f, 0f), 0.024f, 0.024f, Leather, 6);
                    s.Ball(new Vector3(0f, 0.56f, 0f), Vector3.one * 0.15f, Iron, 0f, 5, 8);
                    for (int i = 0; i < 6; i++) s.Block(Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0.56f, 0.085f), new Vector3(0.02f, 0.17f, 0.06f), new Vector3(0.015f, 0f, 0.03f), Steel, 0f, i * 60f);
                    s.Tube(new Vector3(0f, 0.62f, 0f), new Vector3(0f, 0.72f, 0f), 0.03f, 0f, Gold, 6);
                    break;
                case ItemKind.Scythe:
                    s.Tube(new Vector3(0f, -0.4f, 0f), new Vector3(0f, 1.12f, 0f), 0.019f, 0.017f, DarkWood, 6).Box(new Vector3(0f, 1.08f, 0.01f), new Vector3(0.05f, 0.1f, 0.06f), Iron);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 15f;
                        s.Box(new Vector3(0f, 1.12f - i * i * 0.013f, 0.09f + i * 0.125f), new Vector3(0.012f, 0.1f - i * 0.017f, 0.15f), i < 4 ? Steel : new Color(0.75f, 0.2f, 0.2f), a * 0.55f);
                    }
                    s.Ball(new Vector3(0f, 1.08f, -0.03f), Vector3.one * 0.06f, Shape.Shine(new Color(0.9f, 0.1f, 0.2f)), 0f, 4, 6);
                    break;
                case ItemKind.Katana:
                    s.Tube(new Vector3(0f, -0.14f, 0f), new Vector3(0f, 0.11f, 0f), 0.016f, 0.015f, new Color(0.12f, 0.12f, 0.16f), 6);
                    for (int i = 0; i < 4; i++) s.Box(new Vector3(0f, -0.09f + i * 0.055f, 0f), new Vector3(0.036f, 0.012f, 0.036f), Cherry, 0f, 45f);
                    s.Tube(new Vector3(0f, 0.11f, 0f), new Vector3(0f, 0.122f, 0f), 0.05f, 0.05f, Gold, 8);
                    for (int i = 0; i < 5; i++) s.Box(new Vector3(0f, 0.21f + i * 0.165f, -0.004f * i * i), new Vector3(0.012f, 0.175f, 0.036f), Steel, -i * 1.4f);
                    s.Block(new Vector3(0f, 0.99f, -0.105f), new Vector3(0.011f, 0.1f, 0.034f), new Vector3(0.003f, 0f, 0.004f), Steel, -9f);
                    break;
                case ItemKind.Glaive:
                    s.Tube(new Vector3(0f, -0.5f, 0f), new Vector3(0f, 1.02f, 0f), 0.018f, 0.016f, new Color(0.2f, 0.12f, 0.2f), 6).Tube(new Vector3(0f, 0.98f, 0f), new Vector3(0f, 1.06f, 0f), 0.03f, 0.024f, Gold, 6);
                    s.Block(new Vector3(0f, 1.26f, 0.02f), new Vector3(0.014f, 0.42f, 0.07f), new Vector3(0.012f, 0f, 0.14f), Steel).Block(new Vector3(0f, 1.52f, 0.035f), new Vector3(0.012f, 0.12f, 0.14f), new Vector3(0.003f, 0f, 0.01f), Steel, -14f);
                    s.Box(new Vector3(0f, 0.92f, 0.03f), new Vector3(0.02f, 0.16f, 0.05f), new Color(0.2f, 0.5f, 0.6f));
                    break;
                case ItemKind.Crossbow:
                    // The bolt flies along Z.
                    s.Box(new Vector3(0f, 0.04f, 0.1f), new Vector3(0.05f, 0.05f, 0.62f), Wood).Box(new Vector3(0f, -0.04f, 0f), new Vector3(0.035f, 0.13f, 0.045f), Leather, 12f).Box(new Vector3(0f, 0.02f, -0.22f), new Vector3(0.045f, 0.1f, 0.12f), DarkWood);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        s.Tube(new Vector3(0f, 0.05f, 0.38f), new Vector3(0.28f * side, 0.05f, 0.26f), 0.018f, 0.01f, Iron, 5);
                        s.Tube(new Vector3(0.28f * side, 0.05f, 0.26f), new Vector3(0f, 0.07f, 0.02f), 0.004f, 0.004f, Bone, 4);
                    }
                    s.Box(new Vector3(0f, 0.068f, 0.2f), new Vector3(0.012f, 0.006f, 0.4f), Steel);
                    break;
                case ItemKind.Claws:
                    s.Box(new Vector3(0f, 0f, 0f), new Vector3(0.1f, 0.03f, 0.035f), Leather).Box(new Vector3(0f, 0.04f, 0.015f), new Vector3(0.11f, 0.06f, 0.02f), Iron);
                    for (int i = -1; i <= 1; i++) s.Block(new Vector3(i * 0.038f, 0.17f, 0.02f), new Vector3(0.012f, 0.24f, 0.03f), new Vector3(0.004f, 0f, 0.006f), Steel, 8f);
                    break;
                case ItemKind.Potion:
                    s.Ball(new Vector3(0f, 0f, 0f), new Vector3(0.085f, 0.09f, 0.085f), Shape.Shine(new Color(0.85f, 0.12f, 0.18f)), 0f, 5, 8);
                    s.Tube(new Vector3(0f, 0.035f, 0f), new Vector3(0f, 0.075f, 0f), 0.016f, 0.016f, new Color(0.75f, 0.85f, 0.85f), 7);
                    s.Tube(new Vector3(0f, 0.07f, 0f), new Vector3(0f, 0.095f, 0f), 0.013f, 0.016f, Wood, 6);
                    break;
            }
            return s;
        }

        static void Blade(Shape s, float from, float to, float tip, float width, float depth, Color color)
        {
            s.Block(new Vector3(0f, (from + to) / 2f, 0f), new Vector3(width, to - from, depth), new Vector3(width * 0.8f, 0f, depth), color);
            s.Block(new Vector3(0f, to + tip / 2f, 0f), new Vector3(width * 0.8f, tip, depth), new Vector3(0.002f, 0f, depth * 0.3f), color);
        }

        /// <summary>Arrow along Z with the tip in front, starts at the string.</summary>
        public static Shape Arrow()
        {
            var s = new Shape();
            s.Tube(Vector3.zero, new Vector3(0f, 0f, 0.68f), 0.007f, 0.007f, Wood, 5);
            s.Tube(new Vector3(0f, 0f, 0.66f), new Vector3(0f, 0f, 0.75f), 0.02f, 0f, Steel, 4);
            for (int i = 0; i < 3; i++)
                s.Box(Quaternion.Euler(0f, 0f, i * 120f) * new Vector3(0f, 0.022f, 0f) + Vector3.forward * 0.06f, new Vector3(0.003f, 0.035f, 0.11f), new Color(0.75f, 0.2f, 0.2f), 0f, 0f, i * 120f);
            return s;
        }
    }
}
