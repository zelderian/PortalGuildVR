using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Guild.Editor
{
    /// <summary>Import settings for the downloaded models: humanoid skeletons, looped clips, no extra data.</summary>
    public class PackImporter : AssetPostprocessor
    {
        static readonly string[] Humans = { "People/", "Races/", "Anim/", "Beasts/Imp", "Beasts/Puglin" };

        bool Ours => assetPath.StartsWith(Packs.Root);

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            string name = assetPath.Substring(Packs.Root.Length);
            bool human = Humans.Any(name.StartsWith) && !name.Contains("Hair_") && !name.Contains("Eyebrows_");
            bool animated = human || name.StartsWith("Beasts/");
            model.importCameras = model.importLights = model.importBlendShapes = false;
            model.isReadable = false;
            model.importAnimation = animated;
            model.animationType = human ? ModelImporterAnimationType.Human : animated ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (human) model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        void OnPreprocessAnimation()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = Packs.Short(clip.name);
                clip.loopTime = clip.name.EndsWith("_Loop") || clip.name.Contains("Idle") || new[] { "Walk", "WalkSlow", "Run", "Running", "Flying" }.Any(clip.name.EndsWith);
                // The game moves bodies itself: all motion of the root stays in the pose.
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }
            model.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var texture = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith("_Normal")) texture.textureType = TextureImporterType.NormalMap;
            texture.maxTextureSize = name.StartsWith("T_Eye") ? 128 : 1024;
            texture.mipmapEnabled = true;
            texture.anisoLevel = assetPath.Contains("/Ground/") ? 6 : 2;
            if (Packs.CutOut(name))
            {
                // Distant leaves keep their thickness.
                texture.alphaIsTransparency = true;
                texture.mipMapsPreserveCoverage = true;
                texture.alphaTestReferenceValue = 0.4f;
            }
            // Headset chips read ASTC.
            texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6 });
        }
    }

    /// <summary>Access to the downloaded models (see README for sources and licences) and their materials.</summary>
    public static class Packs
    {
        public const string Root = "Assets/Game/Art/Packs/";
        const string Materials = "Assets/Game/Art/Packs/Materials/";

        static readonly string[] Leafy = { "Leaves", "Leaf", "Flowers", "T_VineLeaf" };

        /// <summary>Name of the material in the model - texture (without extension) or a plain colour.</summary>
        static readonly Dictionary<string, (string texture, string color)> Table = new()
        {
            ["Bark_NormalTree"] = ("Nature/Bark_NormalTree", "#C9BBB0"), ["Bark_DeadTree"] = ("Nature/Bark_DeadTree", null), ["Bark_TwistedTree"] = ("Nature/Bark_TwistedTree", null),
            ["Leaves_NormalTree"] = ("Nature/Leaves_NormalTree_C", "#E6F2C8"), ["Leaves_TwistedTree"] = ("Nature/Leaves_TwistedTree_C", null), ["Leaves_Pine"] = ("Nature/Leaf_Pine_C", "#D8E8D0"),
            ["Leaves"] = ("Nature/Leaves", null), ["Grass"] = ("Nature/Grass", null), ["Flowers"] = ("Nature/Flowers", null), ["Mushrooms"] = ("Nature/Mushrooms", null),
            ["PathRocks"] = ("Nature/PathRocks_Diffuse", null), ["Rocks"] = ("Nature/Rocks_Diffuse", null),
            ["MI_Trim_Metal"] = ("Props/T_Trim_Metal", null), ["MI_Trim_Metal_Vertex"] = ("Props/T_Trim_Metal", null), ["MI_Trim_Furniture"] = ("Props/T_Trim_Furniture", null),
            ["MI_Trim_Props"] = ("Props/T_Trim_Props", null), ["MI_Trim_Props_Vertex"] = ("Props/T_Trim_Props", null), ["MI_Trim_Cloth"] = ("Props/T_Trim_Cloth", null),
            ["MI_Banner"] = ("Props/T_Trim_Cloth", null), ["MI_Page_Empty"] = (null, "#C8B48C"),
            ["MI_WoodTrim"] = ("Village/T_WoodTrim", null), ["MI_WoodTrim_Wear"] = ("Village/T_WoodTrim", "#CFC6BC"), ["MI_RockTrim"] = ("Village/T_RockTrim", null), ["MI_Plaster"] = ("Village/T_Plaster", "#DDD6C8"),
            ["MI_Brick"] = ("Village/T_Brick", null), ["MI_UnevenBrick"] = ("Village/T_UnevenBrick", null), ["MI_RedBrick"] = ("Village/T_RedBrick", null), ["MI_RoundTiles"] = ("Village/T_RoundTiles", null),
            ["MI_MetalOrnaments"] = (null, "#3C3A40"), ["MI_WindowGlass"] = (null, "#2A3440"), ["MI_Vine"] = ("Village/T_VineLeaf", "#5B7A35"),
            ["MI_Peasant"] = ("People/T_Peasant", null), ["MI_Ranger"] = ("People/T_Ranger", null), ["MI_Hair_1"] = ("People/T_Hair_1", "#8A5A3A"), ["MI_Hair_2"] = ("People/T_Hair_2", "#B07A48"),
            ["MI_Eyes"] = ("People/T_Eye_Brown", null), ["MI_Superhero_Male"] = ("People/T_Superhero_Male_Ligh", null), ["MI_Superhero_Female"] = ("People/T_Superhero_Female_Light", null),
            ["MI_Elf_Female"] = ("Races/T_Elf_Female", null), ["MI_Elf_Male"] = ("Races/T_Elf_Male", null), ["MI_Orc_Female"] = ("Races/T_Orc_Female", null), ["MI_Orc_Male"] = ("Races/T_Orc_Male", null),
            ["MI_Eyes_Green"] = ("Races/T_Eye_Green", null), ["MI_Eyes_Orc"] = ("Races/T_Eye_Orc", null), ["MI_Eyes_Brown"] = ("Races/T_Eye_Brown", null), ["MI_FantasyHair"] = ("Races/T_FantasyHair", "#6A5040"),
            ["MI_Imp"] = ("Beasts/T_Imp", null), ["MI_Puglin"] = ("Beasts/T_Puglin", null),
        };

        public static string Short(string clip) => clip.Substring(clip.LastIndexOf('|') + 1);

        public static bool CutOut(string texture) => Leafy.Any(texture.StartsWith);

        /// <summary>Creates materials and connects them to the models. Needed once after new models are added.</summary>
        [MenuItem("Guild/Connect Pack Materials")]
        public static void Connect()
        {
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            foreach (string name in Table.Keys) Material(name);
            foreach (string path in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                if (path.Contains("/Anim/") || !(AssetImporter.GetAtPath(path) is ModelImporter model)) continue;
                Material[] inside = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
                bool changed = false;
                // A remap to a material that was made again points nowhere: it is made anew.
                foreach (var pair in model.GetExternalObjectMap())
                    if (pair.Key.type == typeof(Material) && pair.Value == null && Table.ContainsKey(pair.Key.name))
                    {
                        model.AddRemap(pair.Key, Material(pair.Key.name));
                        changed = true;
                    }
                foreach (Material material in inside)
                {
                    if (!Table.ContainsKey(material.name)) continue;
                    model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), Material(material.name));
                    changed = true;
                }
                if (changed) model.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        public static Material Material(string name)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            (string texture, string color) = Table[name];
            material = Make(name, Color(color), texture);
            if (name.EndsWith("_Vertex")) Switch(material, "_VERTEXCOLOR", "_UseColor");
            if (name.StartsWith("Leaves") || name == "Grass" || name == "Flowers" || name == "MI_Vine")
            {
                material.SetFloat("_Cull", 0f);
                material.SetFloat("_Wrap", 0.5f);
                if (name != "Grass") Switch(material, "_CUTOUT", "_UseCutout");
                if (name != "MI_Vine") Switch(material, "_WIND", "_UseWind");
            }
            if (name == "Grass" || name == "Flowers" || name == "Leaves") material.enableInstancing = true;
            if (name.Contains("Metal")) material.SetFloat("_Gloss", 0.6f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>A variant of a pack material with another texture or tint.</summary>
        public static Material Variant(string source, string name, string texture = null, Color? tint = null, Color? glow = null, string glowMap = null)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(Material(source));
            else material.CopyPropertiesFromMaterial(Material(source));
            if (texture != null) material.SetTexture("_BaseMap", Texture(texture));
            if (tint != null) material.SetColor("_BaseColor", tint.Value);
            if (glowMap != null) material.SetTexture("_GlowMap", Texture(glowMap));
            if (glow != null) material.SetColor("_Glow", glow.Value);
            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        public static Material Plain(string name, Color color, float gloss = 0f)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = Make(name, color, null), path);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Gloss", gloss);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Make(string name, Color color, string texture)
        {
            var material = new Material(Shader.Find("Guild/Model")) { name = name };
            material.SetColor("_BaseColor", color);
            if (texture == null) return material;
            material.SetTexture("_BaseMap", Texture(texture) ?? Texture(texture + "_BaseColor") ?? Texture(texture + "_BaseColor_1"));
            if (material.GetTexture("_BaseMap") == null) Debug.LogError($"Texture {texture} not found for {name}");
            Texture2D normal = Texture(texture + "_Normal");
            if (normal == null) return material;
            material.SetTexture("_BumpMap", normal);
            Switch(material, "_NORMALMAP", "_UseNormal");
            return material;
        }

        static void Switch(Material material, string keyword, string property)
        {
            material.EnableKeyword(keyword);
            material.SetFloat(property, 1f);
        }

        static Color Color(string html) => html != null && ColorUtility.TryParseHtmlString(html, out Color color) ? color : UnityEngine.Color.white;

        public static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + name + ".png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + name + ".jpg");

        public static GameObject Source(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + name + ".fbx");
            if (model == null) model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + name + ".glb");
            if (model == null) throw new FileNotFoundException("No model " + name);
            return model;
        }

        /// <summary>Copy of a still model. Models keep their own turn and scale, so they get a holder.</summary>
        public static GameObject Put(string name, Transform parent, Vector3 place = default, float yaw = 0f, float scale = 1f)
        {
            var holder = new GameObject(Path.GetFileName(name));
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = place;
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.transform.localScale = Vector3.one * scale;
            GameObject source = Source(name);
            GameObject copy = Object.Instantiate(source, holder.transform);
            copy.name = "Model";
            copy.transform.localPosition = Vector3.zero;
            return holder;
        }

        public static AnimationClip Clip(string model, string clip)
        {
            string path = AssetDatabase.GetAssetPath(Source(model));
            AnimationClip found = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__") && Short(c.name) == clip);
            if (found == null) found = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name.Contains($"|{clip}|")); // cut names of the older packs
            if (found == null) Debug.LogError($"Clip {clip} not found for {model}");
            return found;
        }
    }
}
