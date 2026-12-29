using System.Collections.Generic;
using UnityEngine;

namespace Guild.Editor
{
    /// <summary>Trees, rocks and plants to gather, made of the nature pack.</summary>
    public static class NatureModels
    {
        static readonly Dictionary<string, Mesh> Saved = new Dictionary<string, Mesh>();

        public static void ClearCache() => Saved.Clear();

        static readonly Color CopperColor = new Color(0.9f, 0.45f, 0.2f), Verdigris = new Color(0.25f, 0.62f, 0.5f), Rust = new Color(0.62f, 0.27f, 0.16f);

        /// <summary>The part that disappears when gathered. Its own scale is 1: the game animates it.</summary>
        public static GameObject Look(NodeKind kind, int index, Biome biome, Transform parent)
        {
            Transform root = new GameObject("Whole").transform;
            root.SetParent(parent, false);
            int k = index % 3;
            switch (kind)
            {
                case NodeKind.Pine: Put("Nature/Pine_" + (1 + index % 5), 1.05f); break;
                case NodeKind.Birch:
                    GameObject tree = Put("Nature/CommonTree_" + (1 + index % 5), 0.95f);
                    if (biome == Biome.Grove) Repaint(tree, "Leaves_NormalTree", Packs.Variant("Leaves_NormalTree", "Leaves Gold " + (1 + k), null, new[] { new Color(2f, 0.82f, 0.8f), new Color(2.1f, 1.12f, 0.9f), new Color(1.75f, 0.5f, 0.7f) }[k]));
                    break;
                case NodeKind.DeadTree: Put("Nature/DeadTree_" + (1 + index % 5), 0.6f); break;
                case NodeKind.Boulder: Rock(0.62f, null); break;
                case NodeKind.Coal:
                    Rock(0.55f, Packs.Variant("Rocks", "Rocks Coal", null, new Color(0.5f, 0.5f, 0.55f)));
                    Lumps(new Color(0.06f, 0.06f, 0.08f), new Color(0.12f, 0.12f, 0.15f));
                    break;
                case NodeKind.Ore:
                    Rock(0.6f, Packs.Variant("Rocks", "Rocks Iron", "Nature/Rocks_Desert_Diffuse", new Color(0.75f, 0.68f, 0.66f)));
                    Lumps(Rust, new Color(0.75f, 0.42f, 0.28f));
                    break;
                case NodeKind.Copper:
                    Rock(0.55f, null);
                    Lumps(CopperColor, Verdigris);
                    break;
                case NodeKind.Crystal:
                    Put("Nature/Rock_Medium_" + (1 + k), 0.4f);
                    Own("Crystals " + k, s =>
                    {
                        Color glow = Shape.Shine(k == 1 ? new Color(0.8f, 0.45f, 1f) : new Color(0.4f, 0.8f, 1f));
                        for (int i = 0; i < 7; i++)
                        {
                            Vector3 way = Quaternion.Euler(0f, i * 51f + k * 20f, 0f) * new Vector3(0f, 1f, 0.2f + i % 3 * 0.18f), at = new Vector3(way.x, 0f, way.z) * 0.7f + Vector3.up * 0.35f;
                            float tall = 0.5f + i * 37 % 5 * 0.16f;
                            s.Tube(at, at + way * tall, 0.13f, 0.1f, glow, 6).Tube(at + way * tall, at + way * (tall + 0.22f), 0.1f, 0f, glow, 6);
                        }
                    });
                    break;
                case NodeKind.Bush:
                    Put("Nature/Bush_Common_Flowers", 0.62f, Vector3.up * 0.1f, Packs.Variant("Leaves_NormalTree", "Leaves Berry", null, new Color(0.55f, 0.75f, 0.4f)));
                    Own("Berries", s =>
                    {
                        for (int i = 0; i < 22; i++)
                        {
                            Vector3 way = Quaternion.Euler(-5f - i * 17 % 70, i * 137f, 0f) * Vector3.forward;
                            s.Ball(new Vector3(0f, 0.42f, 0f) + Vector3.Scale(way, new Vector3(0.6f, 0.52f, 0.6f)), Vector3.one * 0.085f, new Color(0.85f, 0.06f, 0.16f), 0f, 4, 6);
                        }
                    });
                    break;
                case NodeKind.Mushroom: Put("Nature/Mushroom_Common", 0.8f); break;
                case NodeKind.Herb: Put(k == 0 ? "Nature/Flower_4_Group" : "Nature/Flower_3_Group", 0.32f); break;
                case NodeKind.Flax: Put("Nature/Plant_1", 0.75f); break;
                case NodeKind.Branch:
                {
                    Material bark = Packs.Material("Bark_NormalTree");
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 from = new Vector3(-0.42f, 0.06f + i * 0.05f, i * 0.16f - 0.08f), to = new Vector3(0.4f, 0.07f, 0.12f - i * 0.2f);
                        Log(from, to, 0.04f, 0.026f);
                        Log(Vector3.Lerp(from, to, 0.55f), Vector3.Lerp(from, to, 0.55f) + new Vector3(0.2f, 0.1f, 0.18f - i * 0.4f), 0.022f, 0.008f);
                    }
                    break;

                    void Log(Vector3 from, Vector3 to, float bottom, float top)
                    {
                        string name = $"Stick {from} {to}";
                        GameObject made = TreeModels.Log("Stick", from, to, bottom, top, bark, null, 6);
                        MeshFilter filter = made.GetComponent<MeshFilter>();
                        if (Saved.TryGetValue(name, out Mesh mesh) && mesh != null)
                        {
                            Object.DestroyImmediate(filter.sharedMesh, true);
                            filter.sharedMesh = mesh;
                        }
                        else Saved[name] = filter.sharedMesh;
                        made.transform.SetParent(root, false);
                    }
                }
                case NodeKind.Pebble:
                    for (int i = 0; i < 3; i++) Put("Nature/Pebble_Square_" + (1 + (index + i) % 6), 0.7f + i * 0.15f, Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.02f, 0.17f));
                    break;
            }
            return root.gameObject;

            GameObject Put(string model, float scale, Vector3 place = default, Material leaves = null)
            {
                GameObject made = Packs.Put(model, root, place, index * 67f, scale);
                if (leaves != null) Repaint(made, "Leaves_NormalTree", leaves);
                return made;
            }

            void Rock(float scale, Material stone)
            {
                GameObject rock = Put("Nature/Rock_Medium_" + (1 + k), scale, Vector3.down * 0.05f);
                if (stone != null) Repaint(rock, "Rocks", stone);
            }

            void Own(string name, System.Action<Shape> build)
            {
                if (!Saved.TryGetValue(name, out Mesh mesh) || mesh == null)
                {
                    var shape = new Shape { Grain = 0.08f }.Seed(index + 3);
                    build(shape);
                    Saved[name] = mesh = shape.Save(name);
                }
                Shape.Make(mesh, root);
            }

            void Lumps(Color one, Color two) => Own(kind + " Lumps", s =>
            {
                for (int i = 0; i < 16; i++)
                {
                    Vector3 way = Quaternion.Euler(-4f - i * 29 % 62, i * 137f, 0f) * Vector3.forward;
                    s.Ball(new Vector3(0.05f, 0.42f, 0.1f) + Vector3.Scale(way, new Vector3(0.82f, 0.78f, 0.78f)), Vector3.one * (0.22f + i % 4 * 0.05f), i % 3 == 0 ? two : one, 0.25f, 4, 6);
                }
            });
        }

        static void Repaint(GameObject model, string from, Material to)
        {
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                Material[] all = part.sharedMaterials;
                for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].name == from) all[i] = to;
                part.sharedMaterials = all;
            }
        }

        public static GameObject Stump(NodeKind kind, Transform parent)
        {
            string name = kind + " Stump";
            Material bark = Packs.Material(kind == NodeKind.DeadTree ? "Bark_DeadTree" : "Bark_NormalTree"), cut = Packs.Plain("Cut Wood", new Color(0.72f, 0.55f, 0.36f));
            GameObject made;
            if (Saved.TryGetValue(name, out Mesh mesh) && mesh != null)
            {
                made = Shape.Make(mesh, null);
                made.GetComponent<MeshRenderer>().sharedMaterials = new[] { bark, cut };
            }
            else
            {
                made = TreeModels.Log(name, new Vector3(0f, -0.3f, 0f), new Vector3(0f, 0.38f, 0f), 0.36f, 0.27f, bark, cut);
                Saved[name] = made.GetComponent<MeshFilter>().sharedMesh;
                made.transform.position = new Vector3(0f, -0.3f, 0f);
            }
            made.transform.SetParent(parent, false);
            made.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            return made;
        }
    }
}
