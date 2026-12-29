using UnityEngine;

namespace Guild
{
    public enum Biome : byte { Meadow, Forest, Swamp, Peaks, Waste, Grove }

    /// <summary>
    /// Shape of the island as pure functions of x and z. The editor makes the mesh from them, the game
    /// uses them for grass and for a place to start. The old fort stands in the middle on flat land at height 0.
    /// </summary>
    public static class Relief
    {
        public const float Half = 160f, Sea = -2.5f, Wade = -3.7f;
        const float Shore = 134f;

        /// <summary>Roads: every point has its own height, so they climb gently wherever the land goes.</summary>
        static readonly Vector3[][] Roads =
        {
            new[] { new Vector3(0f, 0f, -14f), new Vector3(0f, 0f, -34f), new Vector3(6f, 0.8f, -62f), new Vector3(-4f, 0.6f, -88f), new Vector3(8f, -1.4f, -108f) },   // the ship
            new[] { new Vector3(6f, 0.8f, -62f), new Vector3(36f, 1.6f, -66f), new Vector3(66f, 1.8f, -62f) },                                                          // the farm
            new[] { new Vector3(20f, 0f, -4f), new Vector3(36f, 0f, -4f), new Vector3(58f, 2f, 8f), new Vector3(76f, 2.6f, 26f), new Vector3(92f, 3f, 38f) },               // the graveyard
            new[] { new Vector3(36f, 0f, -4f), new Vector3(44f, 2f, 26f), new Vector3(40f, 6f, 56f), new Vector3(30f, 11f, 76f), new Vector3(18f, 15f, 92f) },             // the troll
            new[] { new Vector3(-20f, 0f, -4f), new Vector3(-36f, 0f, -4f), new Vector3(-62f, 1.6f, 8f), new Vector3(-90f, 2.6f, 26f) },                                  // the goblins
            new[] { new Vector3(-62f, 1.6f, 8f), new Vector3(-58f, 3.4f, 42f), new Vector3(-46f, 6f, 76f) },                                                            // the stones
            new[] { new Vector3(-36f, 0f, -4f), new Vector3(-50f, -0.6f, -34f), new Vector3(-76f, -1.6f, -62f) },                                                        // the temple
        };

        /// <summary>Flat places: camps of the island. The order is the order of LandBuilder.</summary>
        public static readonly Vector3[] Clearings =
        {
            new(66f, 1.8f, -62f), new(-90f, 2.6f, 26f), new(92f, 3f, 38f), new(18f, 15f, 92f), new(-76f, -1.6f, -62f), new(-46f, 6f, 76f), new(8f, -1.4f, -108f),
        };

        static float Smooth(float from, float to, float x)
        {
            x = Mathf.Clamp01((x - from) / (to - from));
            return x * x * (3f - 2f * x);
        }

        static float Noise(float x, float z, float size, float shift) => Mathf.PerlinNoise(x / size + 100f + shift, z / size + 100f + shift * 0.7f);

        static float Near(float x, float z, float cx, float cz, float radius, float edge)
        {
            float wave = (Noise(x, z, 26f, 11f) - 0.5f) * 22f;
            float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) + wave;
            return 1f - Smooth(radius - edge, radius + edge, d);
        }

        static float Mountain(float x, float z) => Near(x, z, 12f, 104f, 46f, 22f);
        static float Marsh(float x, float z) => Near(x, z, -82f, -66f, 42f, 12f);

        /// <summary>How green and still the water is.</summary>
        public static float Muddy(float x, float z) => Mathf.Clamp01(Marsh(x, z) * 1.5f) * Smooth(0.75f, 0.95f, Island(x, z));

        /// <summary>1 inside the island, 0 in the open sea.</summary>
        static float Island(float x, float z)
        {
            float a = Mathf.Atan2(z, x), shore = Shore + 9f * Mathf.Sin(3f * a + 1f) + 6f * Mathf.Sin(5f * a + 2.1f) + (Noise(x, z, 17f, 3f) - 0.5f) * 14f;
            return 1f - Smooth(shore - 26f, shore + 12f, Mathf.Sqrt(x * x + z * z));
        }

        public static float ToRoad(float x, float z) => ToRoad(x, z, out _);

        public static float ToRoad(float x, float z, out float height)
        {
            float best = float.MaxValue;
            height = 0f;
            foreach (Vector3[] road in Roads)
                for (int i = 1; i < road.Length; i++)
                {
                    Vector3 a = road[i - 1], b = road[i];
                    float dx = b.x - a.x, dz = b.z - a.z, t = Mathf.Clamp01(((x - a.x) * dx + (z - a.z) * dz) / (dx * dx + dz * dz));
                    float px = a.x + dx * t - x, pz = a.z + dz * t - z, d = px * px + pz * pz;
                    if (d >= best) continue;
                    best = d;
                    height = Mathf.Lerp(a.y, b.y, t);
                }
            // Trodden paths are never straight.
            return Mathf.Max(0f, Mathf.Sqrt(best) + (Noise(x, z, 9f, 21f) - 0.5f) * 1.6f);
        }

        public static float Height(float x, float z)
        {
            float far = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            if (far < 25f) return 0f;
            float hills = (Noise(x, z, 46f, 0f) - 0.36f) * 10f + (Noise(x, z, 15f, 5f) - 0.5f) * 2.2f + (Noise(x, z, 4.5f, 8f) - 0.5f) * 0.35f;
            hills = Mathf.Max(hills, -1.1f + 0.3f * hills);
            float mountain = Mountain(x, z);
            if (mountain > 0f)
            {
                float ridge = 1f - Mathf.Abs(Noise(x, z, 30f, 15f) * 2f - 1f), rough = 1f - Mathf.Abs(Noise(x, z, 11f, 17f) * 2f - 1f);
                hills += mountain * (9f + 24f * ridge * ridge + 5f * rough);
            }
            float marsh = Marsh(x, z);
            if (marsh > 0f) hills = Mathf.Lerp(hills, -2.35f + (Noise(x, z, 8f, 25f) - 0.42f) * 2.4f, marsh);
            float height = Mathf.Lerp(-8f, hills, Island(x, z));

            float road = ToRoad(x, z, out float level);
            if (road < 11f) height = Mathf.Lerp(level, height, Smooth(2f, 11f, road));
            foreach (Vector3 flat in Clearings)
            {
                float d = Mathf.Sqrt((x - flat.x) * (x - flat.x) + (z - flat.z) * (z - flat.z));
                if (d < 24f) height = Mathf.Lerp(flat.y, height, Smooth(13f, 24f, d));
            }
            return far < 46f ? Mathf.Lerp(0f, height, Smooth(26f, 46f, far)) : height;
        }

        public static Vector3 At(float x, float z) => new Vector3(x, Height(x, z), z);
        public static Vector3 At(Vector3 p) => At(p.x, p.z);

        public static Vector3 Normal(float x, float z)
        {
            const float step = 0.75f;
            return new Vector3(Height(x - step, z) - Height(x + step, z), step * 2f, Height(x, z - step) - Height(x, z + step)).normalized;
        }

        public static Biome BiomeAt(float x, float z)
        {
            if (Marsh(x, z) > 0.45f) return Biome.Swamp;
            if (Mountain(x, z) > 0.3f) return Biome.Peaks;
            if (Near(x, z, 100f, 42f, 48f, 1f) > 0.5f) return Biome.Waste;
            if (Near(x, z, -84f, 44f, 56f, 1f) > 0.5f) return Biome.Forest;
            return Near(x, z, 84f, -56f, 48f, 1f) > 0.5f ? Biome.Grove : Biome.Meadow;
        }

        public static string Title(Biome biome) => biome switch
        {
            Biome.Forest => "Тёмный лес", Biome.Swamp => "Гиблые топи", Biome.Peaks => "Седые горы", Biome.Waste => "Выжженная пустошь", Biome.Grove => "Золотая роща", _ => "Луга",
        };

        /// <summary>A random quiet place to wake up with empty hands.</summary>
        public static Vector3 Landing(System.Func<float> random)
        {
            var best = new Vector3(0f, 0f, -60f);
            for (int i = 0; i < 400; i++)
            {
                float a = random() * Mathf.PI * 2f, r = Mathf.Lerp(58f, 104f, random()), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, height = Height(x, z);
                if (height < -1.2f || height > 7f || Normal(x, z).y < 0.95f || BiomeAt(x, z) is not (Biome.Meadow or Biome.Grove)) continue;
                bool quiet = true;
                foreach (Vector3 camp in Clearings) quiet &= (new Vector2(camp.x - x, camp.z - z)).sqrMagnitude > 34f * 34f;
                if (Places.Instance != null && Places.Instance.zones != null)
                    foreach (WildZone zone in Places.Instance.zones) quiet &= zone.Peaceful || Victims.Flat(zone.transform.position - new Vector3(x, 0f, z)).magnitude > 22f;
                if (!quiet) continue;
                return new Vector3(x, height, z);
            }
            return best;
        }
    }
}
