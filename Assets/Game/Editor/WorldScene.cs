using System.IO;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using static Guild.Editor.Kit;

namespace Guild.Editor
{
    /// <summary>Builds the whole game scene and prefabs. Running it again overwrites them.</summary>
    public static class WorldScene
    {
        public const string ScenePath = "Assets/Scenes/World.unity";
        const string NavMeshPath = "Assets/Scenes/WorldNavMesh.asset";
        const string RigPath = "Assets/Samples/XR Interaction Toolkit/3.6.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";

        /// <summary>Batch mode entry point: settings, then scene.</summary>
        public static void SetupAll()
        {
            ProjectConfig.Apply();
            Build();
        }

        [MenuItem("Guild/Rebuild World Scene")]
        public static void BuildFromMenu()
        {
            if (EditorUtility.DisplayDialog("World", "Сцена World и префабы будут созданы заново, ручные правки в них пропадут.", "Создать", "Отмена"))
                Build();
        }

        static void Build()
        {
            foreach (string folder in new[] { Art, Prefabs, "Assets/Scenes" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            World world = PrefabFactory.CreateAll(out GameObject player, out NetworkPrefabsList list);

            Light sun = BuildLight();
            var places = new GameObject("Places").AddComponent<Places>();
            SettlementBuilder.Build(places);
            LandBuilder.Build(places);
            places.dungeons = new DungeonMap[3];
            for (int i = 0; i < 3; i++) places.dungeons[i] = DungeonBuilder.Build((Theme)i, new Vector3((i - 1) * 60f, 0f, 700f));
            BakeNavMesh();
            PrefabFactory.Effects(null);
            var atmosphere = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            Set(atmosphere, ("sun", sun));
            BuildPicture(atmosphere);
            BuildPanel();
            BuildRig(places.home.position);
            BuildNetwork(world, player, list);

            EditorUtility.SetDirty(places);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("World scene is ready");
        }

        static Light BuildLight()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.82f, 0.68f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(38f, -50f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.58f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.17f);
            RenderSettings.skybox = Asset("Sky", "Guild/Sky");
            // The same fog mode as in the game, or its shader variants would be missing in builds.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0062f;
            RenderSettings.fogColor = new Color(0.45f, 0.35f, 0.42f);
            return sun;
        }

        /// <summary>Glow, contrast and darker corners for a PC. A standalone headset has no power for it.</summary>
        static void BuildPicture(Atmosphere atmosphere)
        {
            string path = Art + "/Picture.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.6f);
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var colors = Add<ColorAdjustments>();
            colors.postExposure.Override(0.25f);
            colors.contrast.Override(12f);
            colors.saturation.Override(8f);
            var balance = Add<WhiteBalance>();
            balance.temperature.Override(6f);
            var vignette = Add<Vignette>();
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            var volume = atmosphere.gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            Set(atmosphere, ("picture", volume));

            T Add<T>() where T : VolumeComponent
            {
                T made = profile.Add<T>();
                made.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(made, profile);
                return made;
            }
        }

        public static void Walkable(GameObject floor) =>
            floor.AddComponent<TeleportationArea>().interactionLayers = 1 << 31; // "Teleport" layer of the XRI rig

        public static Transform Gate(string name, Transform root, Vector3 position, bool leadsHome)
        {
            Transform gate = Point(name, root, position);
            Color stone = new Color(0.3f, 0.28f, 0.38f), rune = Shape.Shine(leadsHome ? new Color(0.4f, 0.8f, 1f) : new Color(0.75f, 0.4f, 1f));
            var s = new Shape { Grain = 0.1f };
            const int blocks = 11;
            for (int i = 0; i < blocks; i++)
            {
                float a = Mathf.Lerp(-35f, 215f, i / (blocks - 1f));
                Vector3 spot = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f) * 1.6f + Vector3.up * 1.55f;
                s.Box(spot, new Vector3(0.5f, 0.82f, 0.55f), stone, 0f, 0f, a);
                if (i % 2 == 1) s.Box(spot, new Vector3(0.12f, 0.35f, 0.6f), rune, 0f, 0f, a);
            }
            s.Box(new Vector3(-1.5f, 0.2f, 0f), new Vector3(1.1f, 0.6f, 0.9f), stone).Box(new Vector3(1.5f, 0.2f, 0f), new Vector3(1.1f, 0.6f, 0.9f), stone);
            GameObject arch = s.Make(name + " Arch", gate);
            Collider(arch, new Vector3(-1.75f, 1.5f, 0f), new Vector3(0.6f, 3f, 0.6f));
            Collider(arch, new Vector3(1.75f, 1.5f, 0f), new Vector3(0.6f, 3f, 0.6f));

            Material swirl = Asset(leadsHome ? "Way Home" : "Portal Swirl", "Guild/Portal");
            swirl.SetColor("_BaseColor", leadsHome ? new Color(0.15f, 0.45f, 0.95f) : new Color(0.5f, 0.15f, 0.95f));
            EditorUtility.SetDirty(swirl);
            GameObject surface = Part(PrimitiveType.Quad, "Surface", gate, new Vector3(0f, 1.5f, 0f), new Vector3(2.75f, 2.95f, 1f), swirl);
            Set(gate.gameObject.AddComponent<PortalGate>(), ("leadsHome", leadsHome), ("surface", surface),
                ("label", Text("Label", gate, new Vector3(0f, 3.85f, 0f), leadsHome ? 0.04f : 0.06f, true)));
            return gate;
        }

        /// <summary>Way home next to the boss, without an arch: it appears in the air after the victory.</summary>
        public static void VictoryGate(Transform root, Vector3 position)
        {
            Transform gate = Point("Victory Gate", root, position);
            GameObject surface = Part(PrimitiveType.Quad, "Surface", gate, new Vector3(0f, 1.3f, 0f), new Vector3(2.2f, 2.5f, 1f), Asset("Way Home", "Guild/Portal"));
            surface.SetActive(false);
            Set(gate.gameObject.AddComponent<PortalGate>(), ("leadsHome", true), ("afterVictory", true), ("surface", surface),
                ("label", Text("Label", gate, new Vector3(0f, 2.9f, 0f), 0.04f, true)));
        }

        static void BakeNavMesh()
        {
            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1; // Default: no items, no players
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            // Wild packs on a ledge nobody can reach would only stand there.
            Places places = Object.FindAnyObjectByType<Places>();
            if (places != null)
            {
                var path = new NavMeshPath();
                places.zones = System.Array.FindAll(places.zones, zone =>
                {
                    bool reachable = NavMesh.SamplePosition(zone.transform.position, out NavMeshHit floor, 2f, -1) && NavMesh.CalculatePath(places.home.position, floor.position, -1, path)
                        && path.status == NavMeshPathStatus.PathComplete;
                    if (!reachable) Object.DestroyImmediate(zone.gameObject);
                    return reachable;
                });
                EditorUtility.SetDirty(places);
            }
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        // ---------- menu ----------

        static void BuildPanel()
        {
            var holder = new GameObject("Panel");
            Transform board = Point("Board", holder.transform, Vector3.zero);
            // Glowing colours: the menu must be readable next to any lamp.
            // Dark wood with a golden edge; keys are a little lighter and warmer.
            Mesh box = new Shape { Grain = 0f }.Box(Vector3.zero, Vector3.one, Shape.Shine(new Color(0.085f, 0.07f, 0.06f))).Save("Panel Plate");
            Mesh edge = new Shape { Grain = 0f }.Box(Vector3.zero, Vector3.one, Shape.Shine(new Color(0.62f, 0.45f, 0.2f))).Save("Panel Rim");
            Mesh key = new Shape { Grain = 0f }.Box(Vector3.zero, Vector3.one, Shape.Shine(new Color(0.25f, 0.2f, 0.15f))).Save("Panel Key");
            GameObject plate = Shape.Make(box, board);
            GameObject rim = Shape.Make(edge, board);
            rim.name = "Panel Rim";
            TextMesh title = Text("Title", board, Vector3.zero, 0.0055f, false), body = Text("Body", board, Vector3.zero, 0.0038f, false);
            title.color = new Color(1f, 0.85f, 0.5f);
            body.anchor = TextAnchor.UpperCenter;
            TextMesh hint = Text("Hint", board, Vector3.zero, 0.0038f, false);
            hint.color = new Color(1f, 0.9f, 0.65f);
            Texture2D icons = IconPainter.Paint();
            Material pictures = Asset("Icons", "Guild/Icon");
            pictures.SetTexture("_BaseMap", icons);
            EditorUtility.SetDirty(pictures);
            var buttons = new PanelButton[72];
            for (int i = 0; i < buttons.Length; i++) buttons[i] = Key($"Key {i + 1}");
            var texts = new TextMesh[14];
            for (int i = 0; i < texts.Length; i++) texts[i] = Text($"Text {i + 1}", board, Vector3.zero, 0.0036f, false);
            var lines = new LineRenderer[48];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new GameObject($"Line {i + 1}").AddComponent<LineRenderer>();
                lines[i].transform.SetParent(board, false);
                lines[i].useWorldSpace = false;
                lines[i].positionCount = 2;
                lines[i].widthMultiplier = 0.005f;
                lines[i].alignment = LineAlignment.TransformZ;
                lines[i].sharedMaterial = PrefabFactory.Glowing;
                lines[i].shadowCastingMode = ShadowCastingMode.Off;
            }
            Set(holder.AddComponent<Panel>(), ("board", board.gameObject), ("plate", plate.transform), ("rim", rim.transform), ("title", title), ("body", body), ("hint", hint), ("texts", texts), ("lines", lines),
                ("buttons", buttons), ("close", Key("Close")), ("icons", icons));

            PanelButton Key(string name)
            {
                Transform root = Point(name, board, Vector3.zero);
                GameObject face = Shape.Make(key, root);
                var area = root.gameObject.AddComponent<BoxCollider>();
                root.gameObject.AddComponent<XRSimpleInteractable>().colliders.Add(area);
                TextMesh label = Text("Text", root, new Vector3(0f, 0f, -0.012f), 0.0036f, false);
                var picture = Part(PrimitiveType.Quad, "Picture", root, new Vector3(0f, 0f, -0.0115f), Vector3.one, pictures).GetComponent<MeshRenderer>();
                picture.shadowCastingMode = ShadowCastingMode.Off;
                picture.enabled = false;
                var button = root.gameObject.AddComponent<PanelButton>();
                Set(button, ("plate", face.GetComponent<MeshRenderer>()), ("picture", picture), ("box", area), ("label", label));
                SetLayer(root.gameObject, ItemLayer);
                return button;
            }
        }

        // ---------- player rig and network ----------

        static void BuildRig(Vector3 position)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
            rig.transform.position = position;
            foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.layer == 0) t.gameObject.layer = PlayerLayer;
            rig.AddComponent<Health>();
            Camera camera = rig.GetComponentInChildren<Camera>(true);
            camera.farClipPlane = 330f; // the sea ends behind the fog, the dungeons are further
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Set(rig.AddComponent<PlayerBody>(), ("head", camera.transform));
            rig.AddComponent<Belt>();
            rig.AddComponent<DesktopControls>();
            rig.AddComponent<DesktopHud>();
            GameObject veil = Part(PrimitiveType.Quad, "Pain", camera.transform, new Vector3(0f, 0f, 0.3f), Vector3.one * 1.4f, Glow("Pain", new Color(0.6f, 0f, 0f, 0f)));
            veil.layer = PlayerLayer;
            Set(rig.AddComponent<PainView>(), ("veil", veil.GetComponent<Renderer>()));
            // By default the hands see only the Default layer.
            foreach (var caster in rig.GetComponentsInChildren<SphereInteractionCaster>(true))
                caster.physicsLayerMask |= 1 << ItemLayer;
            foreach (var caster in rig.GetComponentsInChildren<CurveInteractionCaster>(true))
                caster.raycastMask |= 1 << ItemLayer;

            Transform wrist = rig.GetComponentInChildren<XRInputModalityManager>(true).leftController.transform;
            TextMesh hud = Text("Wrist Status", wrist, new Vector3(0f, 0.12f, 0.03f), 0.0026f, false);
            hud.transform.localRotation = Quaternion.Euler(50f, 0f, 0f);
            hud.anchor = TextAnchor.LowerCenter;
            Transform list = Point("Spells", hud.transform, new Vector3(0f, 0.25f, 0f));
            GameObject sheet = new Shape { Grain = 0f }.Box(Vector3.zero, new Vector3(0.15f, 0.27f, 0.002f), Shape.Shine(new Color(0.08f, 0.07f, 0.12f))).Make("Sheet", list, new Vector3(0f, 0f, 0.004f));
            sheet.layer = PlayerLayer;
            var lines = new LineRenderer[RuneRecognizer.Runes.Length];
            var names = new TextMesh[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 0.116f - i * 0.029f;
                lines[i] = SettlementBuilder.RuneLine(list, RuneRecognizer.Runes[i], new Vector3(-0.055f, y, 0f), 0.011f, 0.0018f);
                names[i] = Text("Name", list, new Vector3(-0.035f, y, 0f), 0.0021f, false);
                names[i].anchor = TextAnchor.MiddleLeft;
            }
            Set(list.gameObject.AddComponent<RuneBoard>(), ("lines", lines), ("labels", names), ("compact", true));
            list.gameObject.SetActive(false);
            Set(hud.gameObject.AddComponent<Hud>(), ("spells", list.gameObject),
                ("health", PrefabFactory.Bar("Health", hud.transform, new Vector3(0f, -0.012f, 0f), new Vector2(0.18f, 0.012f))),
                ("mana", PrefabFactory.Bar("Mana", hud.transform, new Vector3(0f, -0.03f, 0f), new Vector2(0.18f, 0.012f))));

            Transform orders = Point("Orders", wrist, new Vector3(0f, 0.02f, -0.08f));
            orders.localRotation = Quaternion.Euler(60f, 0f, 0f);
            string[] titles = { "За мной", "Держать", "В атаку", "Назад" };
            for (int i = 0; i < titles.Length; i++)
                SettlementBuilder.Button(orders, titles[i], new Vector3((i % 2 - 0.5f) * 0.1f, (0.5f - i / 2) * 0.045f, 0f), new Vector2(0.09f, 0.038f), 0.0022f, TouchButton.Action.Follow + i);
            foreach (Transform button in orders) button.localScale = new Vector3(1f, 1f, 0.3f);
            orders.gameObject.SetActive(false);
            Set(rig.AddComponent<VrControls>(), ("leftHand", wrist), ("orders", orders.gameObject));
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
        }

        static void BuildNetwork(World world, GameObject player, NetworkPrefabsList list)
        {
            var holder = new GameObject("Network");
            var transport = holder.AddComponent<UnityTransport>();
            var network = holder.AddComponent<NetworkManager>();
            network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = player,
                ConnectionApproval = true,
                EnableSceneManagement = false, // one scene, all network objects are spawned by the host
            };
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            Set(holder.AddComponent<Session>(), ("worldPrefab", world));
        }
    }
}
