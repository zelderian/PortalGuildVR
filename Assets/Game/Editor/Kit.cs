using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Guild.Editor
{
    /// <summary>Small helpers for building scenes and prefabs.</summary>
    public static class Kit
    {
        public const string Art = "Assets/Game/Art";
        public const string Prefabs = "Assets/Game/Prefabs";
        public const int PlayerLayer = 8, ItemLayer = 9, EnemyLayer = 10, SmallLayer = Nature.SmallLayer, TreeLayer = Nature.TreeLayer;

        /// <summary>Primitive with a collider.</summary>
        public static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            return shape;
        }

        /// <summary>Primitive without a collider.</summary>
        public static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = Solid(type, name, parent, position, scale, material);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        public static Transform Point(string name, Transform parent, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        public static TextMesh Text(string name, Transform parent, Vector3 position, float size, bool faceCamera)
        {
            var text = new GameObject(name).AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = position;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = size;
            text.font = BuiltinFont;
            text.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial;
            if (faceCamera) text.gameObject.AddComponent<FaceCamera>();
            return text;
        }

        public static GameObject Save(GameObject temporary)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporary, $"{Prefabs}/{temporary.name}.prefab");
            Object.DestroyImmediate(temporary);
            return prefab;
        }

        public static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Fills private serialized fields. Supports references, arrays of references, enums, bools and numbers.</summary>
        public static void Set(Component target, params (string field, object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, object value) in values)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) throw new System.ArgumentException($"{target.GetType().Name} has no field {field}");
                switch (value)
                {
                    case Object reference: property.objectReferenceValue = reference; break;
                    case bool flag: property.boolValue = flag; break;
                    case int whole: property.intValue = whole; break;
                    case float number: property.floatValue = number; break;
                    case System.Enum choice: property.intValue = System.Convert.ToInt32(choice); break;
                    case System.Array items:
                        property.arraySize = items.Length;
                        for (int i = 0; i < items.Length; i++)
                            property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)items.GetValue(i);
                        break;
                    default: throw new System.ArgumentException($"Unsupported value for {field}");
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Painted by vertex colours; one material for almost everything.</summary>
        public static Material LowPoly => Asset("LowPoly", "Guild/LowPoly");

        public static Material Glow(string name, Color color)
        {
            Material material = Asset(name, "Guild/Glow");
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Material TextMaterial
        {
            get
            {
                Material material = Asset("Text", "Guild/Text");
                material.mainTexture = BuiltinFont.material.mainTexture;
                return material;
            }
        }

        static Font BuiltinFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static BoxCollider Collider(GameObject target, Vector3 center, Vector3 size)
        {
            var box = target.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        public static Material Asset(string name, string shader)
        {
            string path = $"{Art}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
