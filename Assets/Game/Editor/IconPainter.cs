using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Guild.Editor
{
    /// <summary>Photographs models of resources, buildings and things into one texture for menus, draws runes next to them.</summary>
    public static class IconPainter
    {
        public const string Path = Kit.Art + "/Icons.png";
        const int Size = 128, Layer = 31;

        static Camera view;
        static Texture2D sheet;

        public static Texture2D Paint()
        {
            sheet = new Texture2D(Size * Icons.Columns, Size * Icons.Columns, TextureFormat.RGBA32, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
            var studio = new GameObject("Studio").transform;
            view = new GameObject("Camera").AddComponent<Camera>();
            view.transform.SetParent(studio, false);
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.clear;
            view.orthographic = true;
            view.cullingMask = 1 << Layer;
            view.nearClipPlane = 0.01f;
            view.farClipPlane = 60f;
            view.allowHDR = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(studio, false);
            sun.type = LightType.Directional;
            sun.intensity = 1.7f;
            sun.transform.rotation = Quaternion.Euler(42f, 28f, 0f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.78f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.58f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.4f, 0.36f, 0.34f);

            foreach (Resource kind in Enum.GetValues(typeof(Resource))) Photograph(Icons.Of(kind), root => Look(kind, root), new Vector3(24f, -35f, 0f));
            for (int i = 0; i < Constructions.Count; i++)
            {
                var type = (Structure)i;
                Photograph(Icons.Of(type), root => StructureModels.Look(type, root), new Vector3(18f, 32f, 0f));
            }
            foreach (ItemKind kind in Enum.GetValues(typeof(ItemKind)))
                for (int tier = 1; tier <= Crafts.Tiers && kind != ItemKind.None; tier++)
                {
                    int shown = tier;
                    // Long things lie from corner to corner, the edge to the right.
                    Photograph(Icons.Of(kind, tier), root =>
                    {
                        GameObject made = PrefabFactory.ItemModel(kind, root, shown);
                        made.transform.localRotation = kind switch
                        {
                            ItemKind.Shield => Quaternion.Euler(0f, 205f, 0f), ItemKind.Crossbow => Quaternion.Euler(0f, 130f, 0f), ItemKind.Potion => Quaternion.identity,
                            ItemKind.Sword or ItemKind.Greatsword or ItemKind.Dagger or ItemKind.Claws => Quaternion.Euler(0f, 0f, -45f) * Quaternion.Euler(0f, 20f, 0f),
                            _ => Quaternion.Euler(0f, 0f, -45f) * Quaternion.Euler(0f, 70f, 0f),
                        };
                    }, Vector3.zero);
                }
            foreach (Rune rune in RuneRecognizer.Runes) Draw(Icons.Of(rune), RuneRecognizer.Shape(rune), Spellbook.Info(rune).Color);
            Object.DestroyImmediate(studio.gameObject);
            RenderSettings.fog = fog;

            File.WriteAllBytes(Path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            AssetDatabase.ImportAsset(Path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        }

        static void Photograph(int icon, Action<Transform> build, Vector3 turn)
        {
            var root = new GameObject("Model").transform;
            root.position = new Vector3(0f, -200f, 0f);
            build(root);
            Kit.SetLayer(root.gameObject, Layer);
            view.transform.rotation = Quaternion.Euler(turn);
            // The frame fits the model as the camera sees it.
            Vector3 low = Vector3.one * 1000f, high = -low;
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>())
            {
                if (!(part is MeshRenderer) || part.GetComponent<TextMesh>() != null) continue;
                Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    Vector3 seen = Quaternion.Inverse(view.transform.rotation) * part.transform.TransformPoint(corner);
                    low = Vector3.Min(low, seen);
                    high = Vector3.Max(high, seen);
                }
            }
            Vector3 middle = (low + high) * 0.5f;
            view.orthographicSize = Mathf.Max(0.02f, Mathf.Max(high.x - low.x, high.y - low.y) * 0.53f);
            view.transform.position = view.transform.rotation * new Vector3(middle.x, middle.y, low.z - 2f);
            view.farClipPlane = high.z - low.z + 4f;

            var target = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            view.targetTexture = target;
            view.Render();
            var small = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.filterMode = FilterMode.Bilinear;
            Graphics.Blit(target, small);
            RenderTexture.active = small;
            sheet.ReadPixels(new Rect(0, 0, Size, Size), icon % Icons.Columns * Size, (Icons.Columns - 1 - icon / Icons.Columns) * Size);
            RenderTexture.active = null;
            view.targetTexture = null;
            target.Release();
            small.Release();
            Object.DestroyImmediate(root.gameObject);
        }

        static void Draw(int icon, Vector2[] shape, Color color)
        {
            const float thick = 5.5f;
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                {
                    var point = new Vector3(x, y);
                    float near = float.MaxValue;
                    for (int i = 1; i < shape.Length; i++) near = Mathf.Min(near, Victims.DistanceToSegment(point, On(shape[i - 1]), On(shape[i])));
                    near = Mathf.Min(near, Vector3.Distance(point, On(shape[0])) - 5f); // where to start
                    float line = Mathf.Clamp01(thick - near + 0.5f), halo = Mathf.Clamp01(1f - near / 16f) * 0.35f;
                    Color paint = Color.Lerp(color, Color.white, line * 0.35f);
                    paint.a = Mathf.Max(line, halo);
                    sheet.SetPixel(icon % Icons.Columns * Size + x, (Icons.Columns - 1 - icon / Icons.Columns) * Size + y, paint);
                }

            static Vector3 On(Vector2 p) => new Vector3(Size / 2f + p.x * Size * 0.36f, Size / 2f + p.y * Size * 0.36f);
        }

        // ---------- resources ----------

        static void Look(Resource kind, Transform root)
        {
            Color wood = ItemModels.Wood, bark = ItemModels.DarkWood;
            switch (kind)
            {
                case Resource.Wood:
                    for (int i = 0; i < 3; i++)
                    {
                        var place = new Vector3(i < 2 ? (i - 0.5f) * 0.26f : 0f, i < 2 ? 0f : 0.22f, i * 0.03f);
                        new Shape().Tube(place + Vector3.back * 0.45f, place + Vector3.forward * 0.45f, 0.13f, 0.13f, bark, 9).Tube(place + Vector3.back * 0.455f, place + Vector3.forward * 0.455f, 0.1f, 0.1f, new Color(0.85f, 0.66f, 0.42f), 9).Make("Log " + i, root);
                    }
                    break;
                case Resource.Plank:
                    for (int i = 0; i < 3; i++) new Shape { Grain = 0.12f }.Box(new Vector3(i * 0.05f - 0.05f, i * 0.07f, 0f), new Vector3(0.28f, 0.055f, 1f), new Color(0.78f, 0.55f, 0.32f), 0f, i * 9f - 9f).Make("Plank " + i, root);
                    break;
                case Resource.Food:
                    var berries = new Shape { Grain = 0.05f };
                    for (int i = 0; i < 7; i++) berries.Ball(Quaternion.Euler(0f, i * 51f, 0f) * new Vector3(0.16f + i % 2 * 0.1f, i % 3 * 0.09f, 0f), Vector3.one * 0.17f, new Color(0.85f, 0.12f, 0.2f), 0f, 4, 7);
                    berries.Box(new Vector3(0.05f, 0.24f, 0f), new Vector3(0.36f, 0.02f, 0.16f), new Color(0.3f, 0.6f, 0.22f), 0f, 30f, 15f).Make("Berries", root);
                    break;
                case Resource.Essence:
                    new Shape().Ball(Vector3.zero, new Vector3(0.32f, 0.46f, 0.32f), Shape.Shine(new Color(0.3f, 0.75f, 1f)), 0.05f, 5, 7).Ball(new Vector3(0.2f, 0.22f, -0.1f), Vector3.one * 0.12f, Shape.Shine(new Color(0.7f, 0.95f, 1f)), 0f, 4, 6).Ball(new Vector3(-0.2f, -0.12f, -0.12f), Vector3.one * 0.09f, Shape.Shine(new Color(0.7f, 0.95f, 1f)), 0f, 4, 6).Make("Essence", root);
                    break;
                case Resource.Hide:
                    new Shape { Grain = 0.1f }.Box(Vector3.zero, new Vector3(0.6f, 0.05f, 0.5f), new Color(0.62f, 0.4f, 0.24f)).Box(new Vector3(-0.3f, 0.005f, 0.28f), new Vector3(0.18f, 0.04f, 0.22f), new Color(0.55f, 0.35f, 0.2f), 0f, 35f).Box(new Vector3(0.3f, 0.005f, 0.28f), new Vector3(0.18f, 0.04f, 0.22f), new Color(0.55f, 0.35f, 0.2f), 0f, -35f)
                        .Box(new Vector3(-0.3f, 0.005f, -0.28f), new Vector3(0.18f, 0.04f, 0.22f), new Color(0.55f, 0.35f, 0.2f), 0f, -35f).Box(new Vector3(0.3f, 0.005f, -0.28f), new Vector3(0.18f, 0.04f, 0.22f), new Color(0.55f, 0.35f, 0.2f), 0f, 35f).Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.05f, 0.34f), new Color(0.74f, 0.52f, 0.33f)).Make("Hide", root);
                    break;
                case Resource.Fang:
                    for (int i = 0; i < 2; i++)
                    {
                        var fang = new Shape();
                        for (int k = 0; k < 4; k++) fang.Tube(Bend(k), Bend(k + 1), 0.09f - k * 0.021f, 0.069f - k * 0.021f, ItemModels.Bone, 8);
                        fang.Make("Fang " + i, root, new Vector3(i * 0.24f, i * 0.06f, 0f));
                    }
                    break;
                case Resource.Crystal:
                    for (int i = 0; i < 3; i++) new Shape { Grain = 0.2f }.Ball(Vector3.zero, new Vector3(0.16f, 0.5f - i * 0.1f, 0.16f), Shape.Shine(new Color(0.65f, 0.4f, 0.95f)), 0f, 4, 6).Make("Crystal " + i, root, new Vector3((i - 1) * 0.15f, i % 2 * 0.05f, 0f)).transform.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * 22f);
                    break;
                case Resource.Stone: Rock("Stone", new Color(0.62f, 0.6f, 0.58f)); break;
                case Resource.Coal: Rock("Coal", new Color(0.17f, 0.16f, 0.17f), new Color(0.32f, 0.3f, 0.3f)); break;
                case Resource.Ore: Rock("Iron Ore", new Color(0.5f, 0.42f, 0.4f), new Color(0.72f, 0.34f, 0.24f)); break;
                case Resource.Copper: Rock("Copper Ore", new Color(0.55f, 0.52f, 0.5f), new Color(0.95f, 0.5f, 0.2f)); break;
                case Resource.Iron: Ingot(new Color(0.56f, 0.57f, 0.62f)); break;
                case Resource.Steel: Ingot(new Color(0.78f, 0.86f, 0.95f)); break;
                case Resource.Bronze: Ingot(new Color(0.86f, 0.56f, 0.26f)); break;
                case Resource.Herb: Packs.Put("Nature/Plant_7", root); break;
                case Resource.Fiber: Packs.Put("Props/Rope_1", root); break;
            }

            static Vector3 Bend(int k) => new Vector3(0.05f * k * k * 0.5f, -0.11f * k, 0f);

            void Rock(string name, Color color, Color? veins = null)
            {
                for (int i = 0; i < 3; i++)
                {
                    var rock = new Shape { Grain = 0.14f }.Seed(i * 7 + name.Length);
                    rock.Ball(Vector3.zero, new Vector3(0.5f, 0.36f, 0.44f) * (i == 0 ? 1.15f : 0.85f), color, 0.12f, 4, 7);
                    if (veins != null) for (int k = 0; k < 4; k++) rock.Ball(Quaternion.Euler(0f, k * 90f + i * 30f, 0f) * new Vector3(0.2f, 0.12f, 0f), Vector3.one * 0.11f, veins.Value, 0.2f, 3, 5);
                    rock.Make(name, root, new Vector3((i - 1) * 0.45f, i == 0 ? 0.12f : 0f, i == 1 ? -0.25f : 0f));
                }
            }

            void Ingot(Color color)
            {
                for (int i = 0; i < 3; i++)
                    new Shape { Grain = 0.04f }.Block(Vector3.zero, new Vector3(0.26f, 0.14f, 0.6f), new Vector3(0.18f, 0f, 0.5f), color).Make("Ingot " + i, root, new Vector3(i < 2 ? (i - 0.5f) * 0.3f : 0f, i < 2 ? 0f : 0.145f, 0f));
            }
        }
    }
}
