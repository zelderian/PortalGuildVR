using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Grass and flowers around the player. Nothing is stored in the scene: every square of land grows its plants
    /// from its own seed when somebody comes near, the graphics card draws thousands of them at once.
    /// </summary>
    public class Meadow : MonoBehaviour
    {
        [System.Serializable]
        public class Plant
        {
            public Mesh mesh;
            public Material[] materials;
            public float scale = 1f;
        }

        const float Cell = 8f;

        public Plant[] plants; // see the order in LandBuilder

        // Plant, share of all places, for every biome.
        static readonly (int plant, float share)[][] Mix =
        {
            new[] { (0, 0.56f), (1, 0.2f), (2, 0.04f), (4, 0.05f), (5, 0.04f), (6, 0.07f), (7, 0.04f) }, // meadow
            new[] { (0, 0.3f), (3, 0.32f), (7, 0.2f), (8, 0.1f), (2, 0.08f) },                            // forest
            new[] { (2, 0.25f), (1, 0.5f), (8, 0.25f) },                                                   // swamp
            new[] { (0, 0.6f), (2, 0.4f) },                                                                // peaks
            new[] { (2, 1f) },                                                                             // waste
            new[] { (0, 0.4f), (1, 0.2f), (2, 0.2f), (5, 0.1f), (4, 0.1f) },                              // grove
        };
        static readonly float[] Density = { 1f, 0.7f, 0.55f, 0.28f, 0.22f, 0.85f };
        static readonly Color[] Tints =
        {
            new Color(0.8f, 0.76f, 1.2f), new Color(0.58f, 0.64f, 1f), new Color(0.72f, 0.62f, 0.9f), new Color(0.78f, 0.78f, 1.5f), new Color(0.78f, 0.62f, 0.9f), new Color(1.05f, 0.76f, 0.9f),
        };
        static readonly int Tint = Shader.PropertyToID("_Tint"), Root = Shader.PropertyToID("_Root");

        class Patch
        {
            public Matrix4x4[][] places;
            public Biome biome;
            public Bounds bounds;
        }

        readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
        readonly List<Vector2Int> old = new List<Vector2Int>();
        readonly Plane[] sides = new Plane[6];
        MaterialPropertyBlock[] blocks;
        float range = 44f;
        int perCell = 78;

        void Awake()
        {
            if (Application.isMobilePlatform) (range, perCell) = (18f, 22); // a standalone headset draws far less
            blocks = new MaterialPropertyBlock[Tints.Length];
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = new MaterialPropertyBlock();
                blocks[i].SetColor(Tint, Tints[i]);
                blocks[i].SetColor(Root, new Color(0.5f, 0.48f, 0.4f, 0.8f)); // darker near the ground
            }
        }

        void Update()
        {
            Camera eye = Camera.main;
            if (eye == null || eye.transform.position.z > Relief.Half + 100f) return;
            Vector3 from = eye.transform.position;
            GeometryUtility.CalculateFrustumPlanes(eye, sides);
            int reach = Mathf.CeilToInt(range / Cell), cx = Mathf.FloorToInt(from.x / Cell), cz = Mathf.FloorToInt(from.z / Cell), made = 0;
            for (int x = cx - reach; x <= cx + reach; x++)
                for (int z = cz - reach; z <= cz + reach; z++)
                {
                    float distance = new Vector2((x + 0.5f) * Cell - from.x, (z + 0.5f) * Cell - from.z).magnitude;
                    if (distance > range) continue;
                    var key = new Vector2Int(x, z);
                    if (!patches.TryGetValue(key, out Patch patch))
                    {
                        if (made > 2 && distance > 14f) continue; // a few squares per frame
                        made++;
                        patches[key] = patch = Grow(key);
                    }
                    if (patch.places == null || !GeometryUtility.TestPlanesAABB(sides, patch.bounds)) continue;
                    Draw(patch, distance);
                }
            if (patches.Count < 400) return;
            foreach (Vector2Int key in patches.Keys) if (Mathf.Abs(key.x - cx) > reach + 2 || Mathf.Abs(key.y - cz) > reach + 2) old.Add(key);
            foreach (Vector2Int key in old) patches.Remove(key);
            old.Clear();
        }

        void Draw(Patch patch, float distance)
        {
            for (int i = 0; i < plants.Length; i++)
            {
                Matrix4x4[] places = patch.places[i];
                if (places == null) continue;
                // Far away only a part is left: it thins out instead of ending at a line.
                int count = Mathf.CeilToInt(places.Length * Mathf.Clamp01(1.35f - distance / range));
                for (int s = 0; s < plants[i].materials.Length; s++)
                {
                    var look = new RenderParams(plants[i].materials[s]) { matProps = blocks[(int)patch.biome], worldBounds = patch.bounds, receiveShadows = true, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off };
                    Graphics.RenderMeshInstanced(look, plants[i].mesh, s, places, count);
                }
            }
        }

        Patch Grow(Vector2Int key)
        {
            var random = new System.Random(key.x * 7919 + key.y * 104729);
            float Next() => (float)random.NextDouble();
            var middle = new Vector3((key.x + 0.5f) * Cell, 0f, (key.y + 0.5f) * Cell);
            var patch = new Patch { biome = Relief.BiomeAt(middle.x, middle.z) };
            var lists = new List<Matrix4x4>[plants.Length];
            (int plant, float share)[] mix = Mix[(int)patch.biome];
            float low = float.MaxValue, high = float.MinValue;
            int wanted = Mathf.RoundToInt(perCell * Density[(int)patch.biome]);
            for (int i = 0; i < wanted; i++)
            {
                float x = (key.x + Next()) * Cell, z = (key.y + Next()) * Cell, size = 0.75f + 0.5f * Next(), roll = Next(), turn = Next() * 360f, thin = Next();
                if (Mathf.PerlinNoise(x * 0.09f + 60f, z * 0.09f + 60f) < thin * 0.75f - 0.08f) continue; // glades
                float height = Relief.Height(x, z);
                if (height < Relief.Sea + 0.55f && patch.biome != Biome.Swamp || height < Relief.Sea + 0.02f || height > 10.5f || !Places.Grassy(x, z)) continue;
                if (Relief.Normal(x, z).y < 0.82f) continue;
                int plant = mix[0].plant;
                foreach ((int kind, float share) in mix)
                {
                    plant = kind;
                    roll -= share;
                    if (roll < 0f) break;
                }
                lists[plant] ??= new List<Matrix4x4>();
                lists[plant].Add(Matrix4x4.TRS(new Vector3(x, height - 0.03f, z), Quaternion.Euler(0f, turn, 0f), Vector3.one * (size * plants[plant].scale)));
                low = Mathf.Min(low, height);
                high = Mathf.Max(high, height);
            }
            if (low > high) return patch;
            patch.places = new Matrix4x4[plants.Length][];
            for (int i = 0; i < lists.Length; i++) if (lists[i] != null) patch.places[i] = lists[i].ToArray();
            patch.bounds = new Bounds(new Vector3(middle.x, (low + high) / 2f + 0.5f, middle.z), new Vector3(Cell + 1f, high - low + 2f, Cell + 1f));
            return patch;
        }
    }
}
