using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>Personal items in the scene and all prefabs.</summary>
    public static class PrefabFactory
    {
        static readonly int ItemKinds = Enum.GetValues(typeof(ItemKind)).Length;
        static readonly Dictionary<(ItemKind, int), Mesh> ItemMeshes = new();

        public static Material Glowing => Glow("Glow", Color.white);

        /// <summary>Looks of an item without any behaviour: from the packs where there is one, otherwise made of simple solids.</summary>
        public static GameObject ItemModel(ItemKind kind, Transform parent, int tier)
        {
            var root = new GameObject($"{kind} {tier}");
            root.transform.SetParent(parent, false);
            // Grip of the model goes to zero: shift in metres of the model, then scale.
            (string model, float shift, Vector3 scale, float yaw) = kind switch
            {
                ItemKind.Sword => ("Sword_Bronze", 0.11f, Vector3.one * 0.91f, 0f),
                ItemKind.Greatsword => ("Sword_Bronze", 0.02f, new Vector3(1.55f, 1.42f, 1.55f), 0f),
                ItemKind.Dagger => ("Sword_Bronze", 0f, new Vector3(0.6f, 0.39f, 0.6f), 0f),
                ItemKind.Hatchet when tier > 1 => ("Axe_Bronze", 0.15f, Vector3.one * 0.82f, -90f),
                ItemKind.Axe => ("Axe_Bronze", 0.15f, new Vector3(1.35f, 1.2f, 1.2f), -90f),
                ItemKind.Pickaxe when tier > 1 => ("Pickaxe_Bronze", 0.2f, Vector3.one * 0.68f, -90f),
                ItemKind.Shield => ("Shield_Wooden", 0f, Vector3.one * 0.97f, 0f),
                _ => (null, 0f, Vector3.one, 0f),
            };
            if (model == null || (kind == ItemKind.Dagger && tier == 1))
            {
                if (!ItemMeshes.TryGetValue((kind, tier), out Mesh mesh)) ItemMeshes[(kind, tier)] = mesh = ItemModels.Build(kind, tier).Save($"{kind} {tier}");
                Shape.Make(mesh, root.transform);
                return root;
            }
            Transform made = Packs.Put("Props/" + model, root.transform, new Vector3(0f, shift * scale.y, 0f), yaw).transform;
            made.localScale = scale;
            Material metal = tier switch
            {
                1 => Packs.Variant("MI_Trim_Metal", "Metal Leather", null, new Color(0.75f, 0.5f, 0.34f)),
                2 => kind == ItemKind.Shield ? Packs.Variant("MI_Trim_Metal", "Metal Bronze", null, new Color(1.75f, 1.25f, 0.6f)) : null,
                3 => Packs.Variant("MI_Trim_Metal", "Metal Iron", null, new Color(0.95f, 0.97f, 1f)),
                _ => Packs.Variant("MI_Trim_Metal", "Metal Steel", null, new Color(1.5f, 1.75f, 2f)),
            };
            Color? recolour = tier switch { 1 => new Color(0.62f, 0.6f, 0.57f), 3 => new Color(0.66f, 0.68f, 0.72f), 4 => new Color(0.85f, 0.93f, 1.05f), _ => null };
            foreach (Renderer part in made.GetComponentsInChildren<Renderer>())
                part.sharedMaterials = Array.ConvertAll(part.sharedMaterials, m => m.name.StartsWith("MI_Trim_Metal") && metal != null ? metal
                    : m.name == "MI_Trim_Props_Vertex" && recolour != null ? Recoloured(tier, recolour.Value) : m);
            return root;
        }

        static Material Recoloured(int tier, Color colour)
        {
            Material made = Packs.Variant("MI_Trim_Props_Vertex", $"Props {Crafts.Material(tier)}");
            made.SetColor("_Metal", new Color(colour.r, colour.g, colour.b, 1f));
            EditorUtility.SetDirty(made);
            return made;
        }

        /// <summary>All tiers in one object, only one is seen.</summary>
        static GameObject ItemLooks(ItemKind kind, Transform parent)
        {
            var root = new GameObject(kind.ToString());
            root.transform.SetParent(parent, false);
            var look = root.AddComponent<TierLook>();
            look.looks = new GameObject[kind == ItemKind.Potion ? 1 : Crafts.Tiers];
            for (int i = 0; i < look.looks.Length; i++)
            {
                look.looks[i] = ItemModel(kind, root.transform, i + 1);
                look.looks[i].SetActive(i == 0);
            }
            return root;
        }

        // ---------- personal items in the scene ----------

        /// <summary>Everything the players can ever own waits under the ground until it is made.</summary>
        public static void AllItems(Transform root)
        {
            var place = new Vector3(0f, -30f, 0f);
            foreach (ItemKind kind in Enum.GetValues(typeof(ItemKind)))
                switch (kind)
                {
                    case ItemKind.None: break;
                    case ItemKind.Wand: Wand(root, place); break;
                    case ItemKind.Bow: Bow(root, place); break;
                    case ItemKind.Crossbow: Crossbow(root, place); break;
                    case ItemKind.Potion: Potion(root, place); break;
                    default: MeleeWeapon(kind, root, place); break;
                }
        }

        static GameObject Item(ItemKind kind, Transform parent, Vector3 position, float mass, Vector3 center, Vector3 size)
        {
            GameObject root = ItemLooks(kind, parent);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
            BoxCollider box = Collider(root, center, size);
            var body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Transform attach = Point("Attach", root.transform, Vector3.zero);
            attach.localRotation = Quaternion.Euler(-Arsenal.Tilt(kind), 0f, 0f);
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.attachTransform = attach;
            grab.farAttachMode = InteractableFarAttachMode.Near;
            grab.colliders.Add(box);
            root.AddComponent<HoverHighlight>();
            Set(root.AddComponent<Equipment>(), ("kind", kind));
            return root;
        }

        public static void MeleeWeapon(ItemKind kind, Transform parent, Vector3 position)
        {
            (float mass, Vector3 center, Vector3 size, Vector3 from, Vector3 to, float radius) = kind switch
            {
                ItemKind.Sword => (1.2f, new Vector3(0f, 0.4f, 0f), new Vector3(0.06f, 1.1f, 0.04f), new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.94f, 0f), 0.04f),
                ItemKind.Hammer => (1.5f, new Vector3(0f, 0.2f, 0f), new Vector3(0.12f, 0.6f, 0.1f), new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.46f, 0f), 0.08f),
                ItemKind.Axe => (2f, new Vector3(0f, 0.3f, 0f), new Vector3(0.08f, 0.9f, 0.2f), new Vector3(0f, 0.4f, 0.1f), new Vector3(0f, 0.72f, 0.1f), 0.07f),
                ItemKind.Spear => (1.4f, new Vector3(0f, 0.45f, 0f), new Vector3(0.06f, 1.9f, 0.06f), new Vector3(0f, 0.7f, 0f), new Vector3(0f, 1.45f, 0f), 0.04f),
                ItemKind.Dagger => (0.4f, new Vector3(0f, 0.14f, 0f), new Vector3(0.06f, 0.42f, 0.04f), new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.36f, 0f), 0.04f),
                ItemKind.Pickaxe => (1.8f, new Vector3(0f, 0.25f, 0f), new Vector3(0.08f, 0.8f, 0.3f), new Vector3(0f, 0.6f, 0.12f), new Vector3(0f, 0.55f, 0.32f), 0.07f),
                ItemKind.Hatchet => (1f, new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.65f, 0.16f), new Vector3(0f, 0.36f, 0.09f), new Vector3(0f, 0.5f, 0.1f), 0.07f),
                ItemKind.Greatsword => (3f, new Vector3(0f, 0.5f, 0f), new Vector3(0.1f, 1.65f, 0.05f), new Vector3(0f, 0.25f, 0f), new Vector3(0f, 1.34f, 0f), 0.07f),
                ItemKind.Mace => (2f, new Vector3(0f, 0.28f, 0f), new Vector3(0.15f, 0.85f, 0.15f), new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0.66f, 0f), 0.1f),
                ItemKind.Scythe => (2f, new Vector3(0f, 0.4f, 0.1f), new Vector3(0.06f, 1.6f, 0.3f), new Vector3(0f, 1.12f, 0.08f), new Vector3(0f, 0.95f, 0.62f), 0.08f),
                ItemKind.Katana => (0.9f, new Vector3(0f, 0.42f, -0.03f), new Vector3(0.05f, 1.15f, 0.1f), new Vector3(0f, 0.2f, 0f), new Vector3(0f, 1f, -0.09f), 0.04f),
                ItemKind.Glaive => (1.8f, new Vector3(0f, 0.5f, 0f), new Vector3(0.06f, 2f, 0.1f), new Vector3(0f, 1f, 0.03f), new Vector3(0f, 1.55f, 0.04f), 0.07f),
                ItemKind.Claws => (0.5f, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.12f, 0.34f, 0.06f), new Vector3(0f, 0.08f, 0.02f), new Vector3(0f, 0.29f, 0.03f), 0.07f),
                _ => (2.2f, new Vector3(0f, 0f, 0.07f), new Vector3(0.5f, 0.6f, 0.1f), new Vector3(0f, -0.2f, 0.12f), new Vector3(0f, 0.25f, 0.12f), 0.12f), // shield
            };
            GameObject root = Item(kind, parent, position, mass, center, size);
            GameObject aura = Shape.Make(new Shape().Box(Vector3.zero, Vector3.one, Color.white).Save(kind + " Aura"), root.transform, (from + to) / 2f, Glowing);
            aura.transform.localScale = new Vector3(0.1f, (to - from).magnitude * 1.08f, 0.05f);
            if (kind == ItemKind.Shield) aura.transform.localScale = new Vector3(0.56f, 0.66f, 0.02f);
            else aura.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            aura.GetComponent<MeshRenderer>().enabled = false;
            Set(root.AddComponent<Weapon>(), ("edgeRadius", radius), ("aura", aura.GetComponent<Renderer>()),
                ("edgeStart", Point("Edge Start", root.transform, from)), ("edgeEnd", Point("Edge End", root.transform, to)));
            SetLayer(root, ItemLayer);
        }

        public static void Bow(Transform parent, Vector3 position)
        {
            GameObject root = Item(ItemKind.Bow, parent, position, 0.7f, new Vector3(0f, 0f, -0.04f), new Vector3(0.05f, 1.15f, 0.14f));
            Transform nock = Point("Nock", root.transform, new Vector3(0f, 0f, -0.14f));
            var grip = Point("String Grip", nock, Vector3.zero).gameObject;
            var ball = grip.AddComponent<SphereCollider>();
            ball.radius = 0.08f;
            var pull = grip.AddComponent<XRSimpleInteractable>();
            pull.colliders.Add(ball);
            GameObject arrow = Shape.Make(AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Arrow.prefab").GetComponent<MeshFilter>().sharedMesh, root.transform);
            arrow.SetActive(false);
            LineRenderer line = Line("String", root.transform, 0.005f);
            line.positionCount = 3;
            line.startColor = line.endColor = new Color(0.9f, 0.88f, 0.8f);
            Set(root.AddComponent<Bow>(), ("stringGrip", pull), ("stringLine", line), ("nock", nock), ("arrow", arrow),
                ("top", Point("Top", root.transform, new Vector3(0f, 0.58f, -0.14f))), ("bottom", Point("Bottom", root.transform, new Vector3(0f, -0.58f, -0.14f))));
            SetLayer(root, ItemLayer);
        }

        public static void Crossbow(Transform parent, Vector3 position)
        {
            GameObject root = Item(ItemKind.Crossbow, parent, position, 1.5f, new Vector3(0f, 0.02f, 0.08f), new Vector3(0.12f, 0.14f, 0.7f));
            root.transform.rotation = Quaternion.identity; // lies on the table, the grip hangs down
            GameObject bolt = Shape.Make(AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Arrow.prefab").GetComponent<MeshFilter>().sharedMesh, root.transform, new Vector3(0f, 0.085f, 0.02f));
            bolt.transform.localScale = new Vector3(1.2f, 1.2f, 0.6f);
            Set(root.AddComponent<Crossbow>(), ("muzzle", Point("Muzzle", root.transform, new Vector3(0f, 0.085f, 0.45f))), ("bolt", bolt));
            SetLayer(root, ItemLayer);
        }

        static LineRenderer Line(string name, Transform parent, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.widthMultiplier = width;
            line.numCornerVertices = 2;
            line.sharedMaterial = Glowing;
            line.shadowCastingMode = ShadowCastingMode.Off;
            return line;
        }

        public static void Wand(Transform parent, Vector3 position)
        {
            GameObject root = Item(ItemKind.Wand, parent, position, 0.3f, new Vector3(0f, 0.13f, 0f), new Vector3(0.05f, 0.46f, 0.05f));
            LineRenderer trail = Line("Trail", root.transform, 0.012f);
            trail.startColor = new Color(0.3f, 0.6f, 1f, 0.8f);
            trail.endColor = new Color(0.8f, 0.95f, 1f);
            Set(root.AddComponent<Wand>(), ("tip", Point("Tip", root.transform, new Vector3(0f, 0.34f, 0f))), ("trail", trail));
            SetLayer(root, ItemLayer);
        }

        public static void Potion(Transform parent, Vector3 position)
        {
            GameObject root = Item(ItemKind.Potion, parent, position, 0.3f, new Vector3(0f, 0.02f, 0f), new Vector3(0.1f, 0.16f, 0.1f));
            TextMesh label = Text("Count", root.transform, new Vector3(0f, 0.14f, 0f), 0.006f, true);
            Set(root.AddComponent<PotionFlask>(), ("label", label));
            SetLayer(root, ItemLayer);
        }

        // ---------- prefabs ----------

        static T Load<T>(string name) where T : Component => AssetDatabase.LoadAssetAtPath<T>($"{Prefabs}/{name}.prefab");

        /// <returns>World prefab; player prefab and the list for NetworkManager through out parameters.</returns>
        public static World CreateAll(out GameObject player, out NetworkPrefabsList list)
        {
            Shape.ClearAssets();
            BuildingModels.ClearCache();
            NatureModels.ClearCache();
            StructureModels.ClearCache();
            ItemMeshes.Clear();
            RigModels.ClearCache();
            EffectPrefabs();

            GameObject enemy = EnemyPrefab(), villager = VillagerPrefab();
            player = PlayerPrefab();

            var worldObject = new GameObject("World");
            worldObject.AddComponent<NetworkObject>();
            Set(worldObject.AddComponent<World>(), ("enemyPrefab", enemy.GetComponent<Enemy>()), ("villagerPrefab", villager.GetComponent<VillagerNpc>()));
            GameObject world = Save(worldObject);

            foreach (GameObject prefab in new[] { enemy, villager, player, world }) AssignNetworkId(prefab);
            string listPath = $"{Prefabs}/NetworkPrefabs.asset";
            AssetDatabase.DeleteAsset(listPath);
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            foreach (GameObject prefab in new[] { enemy, villager, player, world }) list.Add(new NetworkPrefab { Prefab = prefab });
            AssetDatabase.CreateAsset(list, listPath);
            return world.GetComponent<World>();
        }

        static void EffectPrefabs()
        {
            GameObject arrow = ItemModels.Arrow().Make("Arrow", null);
            arrow.AddComponent<Missile>();
            Save(arrow);
            GameObject ball = Shape.Make(new Shape { Grain = 0.2f }.Ball(Vector3.zero, Vector3.one * 0.24f, Color.white, 0.06f, 5, 8).Save("Ball"), null, default, Glowing);
            ball.AddComponent<Missile>();
            Save(ball);

            var shield = new GameObject("Shield");
            shield.AddComponent<RuneShield>();
            Collider(shield, Vector3.zero, new Vector3(1.1f, 1.3f, 0.08f)).isTrigger = true;
            var wall = new Shape { Grain = 0.25f };
            for (int x = 0; x < 4; x++) for (int y = 0; y < 5; y++) wall.Box(new Vector3((x - 1.5f) * 0.27f, (y - 2f) * 0.26f, 0f), new Vector3(0.25f, 0.24f, 0.02f), Color.white);
            Shape.Make(wall.Save("Shield Wall"), shield.transform, default, Glow("Shield", new Color(0.3f, 0.7f, 1f, 0.35f)));
            Save(shield);

            var blade = new Shape();
            blade.Block(new Vector3(0f, 0.25f, 0f), new Vector3(0.06f, 0.6f, 0.02f), new Vector3(0.005f, 0f, 0.005f), Color.white).Box(new Vector3(0f, -0.06f, 0f), new Vector3(0.18f, 0.03f, 0.03f), Color.white);
            Save(Shape.Make(blade.Save("Ghost Blade"), null, default, Glow("Ghost", new Color(0.6f, 1f, 0.95f, 0.75f))));

            TextMesh number = Text("Number", null, Vector3.zero, 0.035f, false);
            number.fontStyle = FontStyle.Bold;
            Save(number.gameObject);
        }

        public static void Effects(Transform parent)
        {
            var holder = new GameObject("Effects");
            holder.transform.SetParent(parent, false);
            Set(holder.AddComponent<Fx>(), ("glow", Glowing), ("arrowPrefab", Load<Missile>("Arrow")), ("ballPrefab", Load<Missile>("Ball")), ("numberPrefab", Load<TextMesh>("Number")));
            Set(holder.AddComponent<Spells>(), ("shieldPrefab", Load<RuneShield>("Shield")), ("bladePrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Ghost Blade.prefab")));
        }

        // Netcode computes the id in OnValidate, which does not run when a script creates the prefab.
        static void AssignNetworkId(GameObject prefab)
        {
            var networkObject = prefab.GetComponent<NetworkObject>();
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(networkObject, null);
            if (networkObject.PrefabIdHash == 0) Debug.LogError($"{prefab.name} has no network id");
            EditorUtility.SetDirty(networkObject);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        static GameObject Creature(string name, int layer, out TextMesh label)
        {
            var root = new GameObject(name);
            label = Text("Label", root.transform, new Vector3(0f, 2.25f, 0f), 0.022f, false);
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * 0.9f;
            capsule.height = 1.8f;
            capsule.radius = 0.32f;
            root.AddComponent<Rigidbody>().isKinematic = true;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.8f;
            agent.acceleration = 13f;
            agent.angularSpeed = 300f;
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            SetLayer(root, layer);
            return root;
        }

        public static Meter Bar(string name, Transform parent, Vector3 position, Vector2 size)
        {
            Transform root = Point(name, parent, position);
            Mesh mesh = new Shape { Grain = 0f }.Box(new Vector3(0.5f, 0f, 0f), new Vector3(1f, 1f, 0.001f), Color.white).Save("Bar");
            Renderer Part(string part, float grow, int order)
            {
                Transform holder = Point(part + " Holder", root, new Vector3(-size.x / 2f - grow, 0f, 0f));
                holder.localScale = new Vector3(size.x + 2f * grow, size.y + 2f * grow, 1f);
                var made = Shape.Make(mesh, holder, default, Glowing).GetComponent<MeshRenderer>();
                made.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                made.sortingOrder = order;
                return made;
            }
            var meter = root.gameObject.AddComponent<Meter>();
            Set(meter, ("back", Part("Back", size.y * 0.18f, 1)), ("fill", Part("Fill", 0f, 2)));
            return meter;
        }

        static GameObject EnemyPrefab()
        {
            var looks = new Puppet[Bestiary.Count];
            for (int i = 0; i < looks.Length; i++)
            {
                Puppet look = RigModels.Enemy((EnemyKind)i);
                look.name = "Look " + (EnemyKind)i;
                looks[i] = Save(look.gameObject).GetComponent<Puppet>();
            }
            GameObject root = Creature("Enemy", EnemyLayer, out TextMesh label);
            Set(root.AddComponent<Enemy>(), ("looks", looks), ("label", label), ("bar", Bar("Health Bar", label.transform, new Vector3(0f, -0.2f, 0f), new Vector2(0.9f, 0.09f))));
            return Save(root);
        }

        static GameObject VillagerPrefab()
        {
            // The item layer makes hands see villagers and lets players walk through them.
            GameObject root = Creature("Villager", ItemLayer, out TextMesh label);
            var looks = new VillagerLook[RigModels.VillagerLooks];
            for (int i = 0; i < looks.Length; i++) looks[i] = RigModels.Villager(i, root.transform);
            GameObject mark = new Shape().Ball(Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), ItemModels.Magic, 0f, 4, 4).Make("Squad Mark", root.transform, new Vector3(0f, 2.65f, 0f));
            mark.SetActive(false);
            root.AddComponent<XRSimpleInteractable>().colliders.Add(root.GetComponent<CapsuleCollider>());
            Set(root.AddComponent<VillagerNpc>(), ("looks", looks), ("label", label), ("bar", Bar("Health Bar", label.transform, new Vector3(0f, -0.24f, 0f), new Vector2(0.7f, 0.07f))), ("squadMark", mark));
            return Save(root);
        }

        static GameObject PlayerPrefab()
        {
            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();
            var looks = new PlayerLook[3];
            for (int i = 0; i < looks.Length; i++) looks[i] = RigModels.Player(i, root.transform);
            Transform left = Hand("Left", out GameObject[] leftItems), right = Hand("Right", out GameObject[] rightItems);
            Set(root.AddComponent<NetworkPlayer>(), ("looks", looks), ("left", left), ("right", right), ("leftItems", leftItems), ("rightItems", rightItems));
            return Save(root);

            Transform Hand(string name, out GameObject[] items)
            {
                Transform hand = Point(name, root.transform, Vector3.zero);

                items = new GameObject[ItemKinds - 1]; // ItemKind order without None
                for (int i = 0; i < items.Length; i++)
                {
                    var kind = (ItemKind)(i + 1);
                    items[i] = ItemLooks(kind, hand);
                    items[i].transform.localRotation = Quaternion.Euler(Arsenal.Tilt(kind), 0f, 0f);
                    items[i].SetActive(false);
                }
                return hand;
            }
        }
    }
}
