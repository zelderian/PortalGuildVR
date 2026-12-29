using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Guild.Editor
{
    /// <summary>Bodies with skeletons from the asset packs: people, monsters and animals for Rig.</summary>
    public static class RigModels
    {
        const string Folder = Kit.Art + "/Animation/";
        const float Person = 1.85f; // height of the human models

        /// <summary>One model of a body. All humans of the packs share the same skeleton, so parts can be mixed.</summary>
        public class Piece
        {
            public string Model;
            public bool HeadOnly, Arms;              // Arms: also forearms with hands
            public string Skip;                      // meshes with this in the name are left out
            public Dictionary<string, Material> Paint; // other materials by the name of the original
        }

        public class Moves
        {
            public AnimationClip Idle, Walk, Run, Windup, Stun, Down, Death, Hit, Aim, Chop, Kneel, Gather;
            public float WalkSpeed = 1.35f, RunSpeed = 3.4f, SprintSpeed = 5.6f;
            public AnimationClip Sprint;
            public float Peak = 0.14f;      // share of the blow when the hand is back
            public float Strike = 0.65f;    // seconds of the blow after it
            public float DownAt;            // share of the Down clip when the body lies
            public bool Hands;              // the controller moves hands to given points (other players)
        }

        static AnimationClip One(string clip) => Packs.Clip("Anim/Library1", clip);
        static AnimationClip Two(string clip) => Packs.Clip("Anim/Library2", clip);

        public static Moves Fighter => new()
        {
            Idle = One("Idle_Loop"), Walk = One("Walk_Loop"), Run = One("Jog_Fwd_Loop"), Sprint = One("Sprint_Loop"), Windup = One("Sword_Attack"), Stun = Two("Zombie_Idle_Loop"), Down = Two("LayToIdle"),
            Death = One("Death01"), Hit = One("Hit_Chest"), Aim = One("Pistol_Aim_Neutral"), Chop = Two("TreeChopping_Loop"), Kneel = One("Fixing_Kneeling"), Gather = Two("Farm_Harvest"),
        };

        static Moves With(Action<Moves> change)
        {
            Moves moves = Fighter;
            change(moves);
            return moves;
        }

        static Moves Caster => With(m => (m.Windup, m.Peak, m.Strike, m.Aim) = (One("Spell_Simple_Shoot"), 0.02f, 0.5f, One("Spell_Simple_Idle_Loop")));
        static Moves Thrower => With(m => (m.Windup, m.Peak, m.Strike) = (Two("OverhandThrow"), 0.15f, 0.6f));
        static Moves Shambler => With(m => (m.Idle, m.Walk, m.Windup, m.Peak, m.Strike) = (Two("Zombie_Idle_Loop"), Two("Zombie_Walk_Fwd_Loop"), Two("Zombie_Scratch"), 0.3f, 0.75f));
        static Moves Guarded => With(m => m.Idle = Two("Idle_Shield_Loop"));

        static readonly Dictionary<string, AnimatorController> Controllers = new();

        public static void ClearCache()
        {
            Controllers.Clear();
            AssetDatabase.DeleteAsset(Folder.TrimEnd('/'));
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        static AnimatorController Controller(string name, Moves m)
        {
            if (Controllers.TryGetValue(name, out AnimatorController made)) return made;
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath($"{Folder}{name}.controller");
            c.AddParameter(new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float });
            c.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            c.AddParameter(new AnimatorControllerParameter { name = "Wind", type = AnimatorControllerParameterType.Float });
            AnimatorState move = c.CreateBlendTreeInController("Move", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(m.Idle, 0f);
            tree.AddChild(m.Walk, m.WalkSpeed);
            tree.AddChild(m.Run, m.RunSpeed);
            if (m.Sprint != null) tree.AddChild(m.Sprint, m.SprintSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "Pace";
            AnimatorStateMachine states = c.layers[0].stateMachine;
            states.defaultState = move;
            AnimatorState wind = Add("Windup", m.Windup);
            wind.timeParameterActive = true;
            wind.timeParameter = "Wind";
            Add("Strike", m.Windup);
            Add("Stun", m.Stun);
            Add("Down", m.Down).speed = 0f;
            Add("Death", m.Death);
            Add("Hit", m.Hit);
            Add("Aim", m.Aim ?? m.Idle);
            Add("Chop", m.Chop ?? m.Idle);
            Add("Kneel", m.Kneel ?? m.Idle).speed = 0.8f;
            Add("Gather", m.Gather ?? m.Idle);
            if (m.Hands)
            {
                AnimatorControllerLayer[] layers = c.layers;
                layers[0].iKPass = true;
                c.layers = layers;
            }
            Controllers[name] = c;
            return c;

            AnimatorState Add(string state, AnimationClip clip)
            {
                AnimatorState added = states.AddState(state);
                added.motion = clip;
                return added;
            }
        }

        static Rig Finish(GameObject root, Animator animator, string controller, Moves moves, float unit, float hover = 0f)
        {
            animator.runtimeAnimatorController = Controller(controller, moves);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var rig = root.AddComponent<Rig>();
            Kit.Set(rig, ("animator", animator), ("unit", unit), ("runSpeed", moves.Sprint != null ? moves.SprintSpeed : moves.RunSpeed), ("peak", moves.Peak),
                ("strikeFrom", moves.Windup.length * moves.Peak), ("strikeTime", moves.Strike), ("hover", hover));
            return rig;
        }

        // ---------- people ----------

        /// <param name="girth">Width of the body, 1 is usual.</param>
        public static Rig Human(string name, Transform parent, string controller, Moves moves, float height, float girth, float hover, params Piece[] pieces)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            GameObject model = Object.Instantiate(Packs.Source(pieces[0].Model), root.transform);
            model.name = "Model";
            float raw = pieces[0].Model.EndsWith("Puglin") ? 1.1f : Person, size = height / raw;
            model.transform.localScale = new Vector3(size * girth, size, size * girth);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // the packs look back
            foreach (Renderer skin in model.GetComponentsInChildren<Renderer>()) Object.DestroyImmediate(skin.gameObject);
            Merge(name, model.transform, pieces);
            return Finish(root, model.GetComponent<Animator>(), controller, moves, height / 1.8f, hover);
        }

        /// <summary>Joins all parts into one mesh on one skeleton: a body costs one draw call per material.</summary>
        static void Merge(string name, Transform model, Piece[] pieces)
        {
            Dictionary<string, Transform> bones = model.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var slots = new List<(Transform bone, Matrix4x4 pose)>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var faces = new Dictionary<Material, List<int>>();
            foreach (Piece piece in pieces)
            {
                GameObject source = Packs.Source(piece.Model);
                foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
                {
                    if (piece.Skip != null && piece.Skip.Split(',').Any(renderer.name.Contains) || renderer.name == "Size") continue;
                    var skin = renderer as SkinnedMeshRenderer;
                    Mesh mesh = skin != null ? skin.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                    int[] map;
                    BoneWeight[] old;
                    if (skin != null && mesh.boneWeights.Length > 0)
                    {
                        Matrix4x4[] poses = mesh.bindposes;
                        map = skin.bones.Select((b, i) => Slot(bones[b.name], poses[i])).ToArray();
                        old = mesh.boneWeights;
                    }
                    else
                    {
                        // Hair without weights sits on the head.
                        Transform holder = renderer.transform.parent;
                        Transform head = bones["Head"];
                        map = new[] { Slot(head, source.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head").worldToLocalMatrix * renderer.transform.localToWorldMatrix) };
                        old = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, mesh.vertexCount).ToArray();
                    }
                    bool[] keep = old.Select(w => !piece.HeadOnly || Heady(map, w, piece.Arms)).ToArray();
                    int start = vertices.Count;
                    vertices.AddRange(mesh.vertices);
                    normals.AddRange(mesh.normals);
                    tangents.AddRange(mesh.tangents.Length == mesh.vertexCount ? mesh.tangents : new Vector4[mesh.vertexCount]);
                    uv.AddRange(mesh.uv);
                    weights.AddRange(old.Select(w => new BoneWeight
                    {
                        boneIndex0 = map[w.boneIndex0], boneIndex1 = map[w.boneIndex1], boneIndex2 = map[w.boneIndex2], boneIndex3 = map[w.boneIndex3],
                        weight0 = w.weight0, weight1 = w.weight1, weight2 = w.weight2, weight3 = w.weight3,
                    }));
                    Material[] materials = renderer.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        Material material = materials[Mathf.Min(s, materials.Length - 1)];
                        if (piece.Paint != null && piece.Paint.TryGetValue(material.name, out Material other)) material = other;
                        if (!faces.TryGetValue(material, out List<int> list)) faces[material] = list = new List<int>();
                        int[] triangles = mesh.GetTriangles(s);
                        for (int i = 0; i < triangles.Length; i += 3)
                        {
                            if (!keep[triangles[i]] || !keep[triangles[i + 1]] || !keep[triangles[i + 2]]) continue;
                            for (int k = 0; k < 3; k++) list.Add(start + triangles[i + k]);
                        }
                    }
                }
            }

            // Vertices that no face uses are thrown away.
            var place = Enumerable.Repeat(-1, vertices.Count).ToArray();
            var used = new List<int>();
            foreach (List<int> list in faces.Values)
                for (int i = 0; i < list.Count; i++)
                {
                    if (place[list[i]] < 0)
                    {
                        place[list[i]] = used.Count;
                        used.Add(list[i]);
                    }
                    list[i] = place[list[i]];
                }
            var made = new Mesh { name = name + " Body", indexFormat = used.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            made.SetVertices(used.Select(i => vertices[i]).ToList());
            made.SetNormals(used.Select(i => normals[i]).ToList());
            made.SetTangents(used.Select(i => tangents[i]).ToList());
            made.SetUVs(0, used.Select(i => uv[i]).ToList());
            made.boneWeights = used.Select(i => weights[i]).ToArray();
            made.bindposes = slots.Select(s => s.pose).ToArray();
            Material[] all = faces.Where(f => f.Value.Count > 0).Select(f => f.Key).ToArray();
            made.subMeshCount = all.Length;
            for (int s = 0; s < all.Length; s++) made.SetTriangles(faces[all[s]], s);
            made.RecalculateBounds();
            Shape.Store(made);

            var body = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            body.transform.SetParent(model, false);
            body.sharedMesh = made;
            body.sharedMaterials = all;
            body.bones = slots.Select(s => s.bone).ToArray();
            body.rootBone = bones.TryGetValue("pelvis", out Transform pelvis) ? pelvis : model;
            body.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f / Mathf.Max(0.01f, body.rootBone.lossyScale.x / model.lossyScale.x));
            body.quality = SkinQuality.Bone2;

            int Slot(Transform bone, Matrix4x4 pose)
            {
                for (int i = 0; i < slots.Count; i++) if (slots[i].bone == bone && Same(slots[i].pose, pose)) return i;
                slots.Add((bone, pose));
                return slots.Count - 1;
            }

            bool Heady(int[] map, BoneWeight w, bool arms)
            {
                string bone = slots[map[w.boneIndex0]].bone.name;
                return bone == "Head" || bone == "neck_01" || arms && new[] { "lowerarm", "hand", "index", "middle", "ring", "pinky", "thumb" }.Any(bone.StartsWith);
            }
        }

        static bool Same(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 0.0005f * Mathf.Max(1f, Mathf.Abs(a[i]))) return false;
            return true;
        }

        public static Transform Bone(Rig rig, HumanBodyBones bone) => rig.GetComponentInChildren<Animator>().GetBoneTransform(bone);

        /// <summary>Puts an item (grip at zero, goes up along Y) into the fist of a body that stands with arms apart.</summary>
        public static GameObject Hold(Rig rig, bool right, GameObject item, Vector3 turn = default)
        {
            if (!rig.GetComponentInChildren<Animator>().isHuman)
            {
                // The hero skeleton of the older pack.
                Transform[] all = rig.GetComponentsInChildren<Transform>();
                string side = right ? ".R" : ".L";
                Transform fist = all.First(t => t.name == "Middle1" + side), wrist = all.First(t => t.name == "LowerArm" + side);
                item.transform.SetPositionAndRotation(fist.position, Quaternion.LookRotation((fist.position - wrist.position).normalized, Vector3.forward) * Quaternion.Euler(turn));
                item.transform.SetParent(fist, true);
                return item;
            }
            Transform hand = Bone(rig, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand), elbow = Bone(rig, right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Vector3 arm = (hand.position - elbow.position).normalized;
            float size = (hand.position - elbow.position).magnitude;
            item.transform.SetPositionAndRotation(hand.position + arm * size * 0.32f + Vector3.down * size * 0.1f, Quaternion.LookRotation(arm, Vector3.forward) * Quaternion.Euler(turn));
            item.transform.SetParent(hand, true);
            return item;
        }

        /// <summary>Shield on the left forearm, its face looks where the back of the hand does.</summary>
        public static GameObject Strap(Rig rig, GameObject item)
        {
            Transform hand = Bone(rig, HumanBodyBones.LeftHand), elbow = Bone(rig, HumanBodyBones.LeftLowerArm);
            item.transform.SetPositionAndRotation(Vector3.Lerp(elbow.position, hand.position, 0.8f) + Vector3.up * 0.04f, Quaternion.LookRotation(Vector3.up, Vector3.forward));
            item.transform.SetParent(hand, true);
            return item;
        }

        /// <summary>Anything fixed to a bone at a distance from it in the standing pose.</summary>
        public static GameObject Fix(Rig rig, HumanBodyBones bone, GameObject item, Vector3 offset, Vector3 turn = default)
        {
            Transform joint = Bone(rig, bone);
            item.transform.SetPositionAndRotation(joint.position + offset, Quaternion.Euler(turn));
            item.transform.SetParent(joint, true);
            return item;
        }

        static GameObject Made(string name, Action<Shape> build, Material material = null)
        {
            var shape = new Shape();
            build(shape);
            GameObject made = shape.Make(name, null);
            if (material != null) made.GetComponent<MeshRenderer>().sharedMaterial = material;
            return made;
        }

        static GameObject Prop(string model, float scale, Vector3 shift = default, Vector3 turn = default)
        {
            var holder = new GameObject(System.IO.Path.GetFileName(model));
            Transform inner = Packs.Put(model, holder.transform, shift * scale, 0f, scale).transform;
            inner.localRotation = Quaternion.Euler(turn);
            return holder;
        }

        static GameObject Item(ItemKind kind, float scale = 1f)
        {
            GameObject made = PrefabFactory.ItemModel(kind, null, 3);
            made.transform.localScale = Vector3.one * scale;
            return made;
        }

        // ---------- villagers ----------

        static Dictionary<string, Material> Paint(params (string from, Material to)[] pairs) => pairs.ToDictionary(p => p.from, p => p.to);

        static Material Peasant(int k) => k == 1 ? Packs.Material("MI_Peasant") : Packs.Variant("MI_Peasant", "Peasant " + k, $"People/T_Peasant_{k}_BaseColor");
        static Material Ranger(int k) => k == 1 ? Packs.Material("MI_Ranger") : Packs.Variant("MI_Ranger", "Ranger " + k, $"People/T_Ranger_{k}_BaseColor");
        static Material Hair(string name, string color) => Packs.Variant("MI_Hair_1", "Hair " + name, null, ColorUtility.TryParseHtmlString(color, out Color c) ? c : Color.white);

        static Piece[] Person_(int look)
        {
            Piece Wear(string model, Material cloth, string skip = null) => new() { Model = "People/" + model, Skip = skip, Paint = Paint(("MI_Peasant", cloth), ("MI_Ranger", cloth)) };
            Piece Head(string model, Material skin = null, Material hair = null) => new() { Model = model, HeadOnly = true, Arms = look is 0 or 2, Paint = Paint(("MI_Superhero_Male", skin ?? Packs.Material("MI_Superhero_Male")), ("MI_Superhero_Female", skin ?? Packs.Material("MI_Superhero_Female")), ("MI_FantasyHair", hair ?? Packs.Material("MI_FantasyHair")), ("MI_Hair_1", hair ?? Packs.Material("MI_Hair_1")), ("MI_Hair_2", hair ?? Packs.Material("MI_Hair_2"))) };
            Piece Top(string model, Material hair) => new() { Model = "People/" + model, Paint = Paint(("MI_Hair_1", hair), ("MI_Hair_2", hair)) };
            Material tanned = Packs.Variant("MI_Superhero_Male", "Skin Dark", "People/T_Superhero_Male_Dark"), dusky = Packs.Variant("MI_Superhero_Female", "Skin Dusky", "People/T_Superhero_Female_Dark_BaseColor");
            Material brown = Hair("Brown", "#6E4630"), fair = Hair("Fair", "#D8AE6A"), red = Hair("Red", "#B0502A"), black = Hair("Black", "#33292A"), grey = Hair("Grey", "#A8A49C");
            return look switch
            {
                0 => new[] { Head("People/Superhero_Male_FullBody", null, brown), Wear("Male_Peasant", Peasant(1)), Top("Hair_SimpleParted", brown) },
                1 => new[] { Head("People/Superhero_Female_FullBody", null, red), Wear("Female_Peasant", Peasant(2)), Top("Hair_Long", red) },
                2 => new[] { Head("People/Superhero_Male_FullBody", tanned, black), Wear("Male_Peasant", Peasant(3)), Top("Hair_Buzzed", black), Top("Hair_Beard", black) },
                3 => new[] { Wear("Female_Ranger", Ranger(2), "Hood"), Head("People/Superhero_Female_FullBody", dusky, black), Top("Hair_Buns", black) },
                4 => new[] { Wear("Male_Ranger", Ranger(3), "Hood,Pauldron"), Head("People/Superhero_Male_FullBody", null, grey), Top("Hair_SimpleParted", grey), Top("Hair_Beard", grey) },
                _ => new[] { Head("Races/Elf_Female", null, fair), Wear("Female_Peasant", Peasant(3)) },
            };
        }

        public const int VillagerLooks = 6;

        public static VillagerLook Villager(int index, Transform parent)
        {
            bool woman = index is 1 or 3 or 5;
            Rig rig = Human("Villager " + (index + 1), parent, "Fighter", Fighter, woman ? 1.7f : 1.8f, 1f, 0f, Person_(index));
            var look = rig.gameObject.AddComponent<VillagerLook>();
            look.puppet = rig;
            look.clothes = new Renderer[] { rig.GetComponentInChildren<SkinnedMeshRenderer>() };
            look.kits = new GameObject[12];
            look.kits[(int)Job.Fighter] = Hold(rig, true, Item(ItemKind.Sword));
            look.kits[(int)Job.Mage] = Hold(rig, true, Staff(new Color(0.35f, 0.8f, 1f)));
            look.kits[(int)Job.Smith] = Hold(rig, true, Item(ItemKind.Hammer, 1.2f));
            look.kits[(int)Job.Guardian] = Strap(rig, Item(ItemKind.Shield, 1.2f));
            look.kits[(int)Job.Archer] = Hold(rig, false, Item(ItemKind.Bow));
            look.kits[(int)Job.Healer] = Hold(rig, true, Staff(new Color(0.5f, 1f, 0.5f)));
            var cloth = new Color(0.16f, 0.2f, 0.5f);
            look.kits[(int)Job.Mage + 6] = Fix(rig, HumanBodyBones.Head, Made("Mage Hat", s => s.Tube(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.025f, 0f), 0.27f, 0.25f, cloth, 14).Tube(new Vector3(0f, 0.02f, 0f), new Vector3(0.02f, 0.2f, -0.04f), 0.13f, 0.08f, cloth, 12).Tube(new Vector3(0.02f, 0.19f, -0.04f), new Vector3(0.06f, 0.36f, -0.14f), 0.08f, 0f, cloth, 10)), new Vector3(0f, 0.17f, 0f));
            look.kits[(int)Job.Guardian + 6] = Fix(rig, HumanBodyBones.Head, Helmet(), new Vector3(0f, 0.12f, 0.01f));
            for (int i = 0; i < look.kits.Length; i++)
            {
                if (look.kits[i] == null) look.kits[i] = Kit.Point("No Hat", rig.transform, Vector3.zero).gameObject;
                look.kits[i].SetActive(false);
            }
            look.tools = new[] { ItemKind.Hatchet, ItemKind.Pickaxe, ItemKind.Hammer }.Select(kind => Hold(rig, true, Item(kind))).ToArray();
            foreach (GameObject tool in look.tools) tool.SetActive(false);
            look.load = Fix(rig, HumanBodyBones.Chest, Prop("Props/Bag", 0.55f), new Vector3(0f, -0.18f, -0.3f));
            look.load.SetActive(false);
            return look;
        }

        public static PlayerLook Player(int index, Transform parent)
        {
            int person = index switch { 0 => 2, 1 => 3, _ => 4 };
            Rig rig = Human("Player Look " + (index + 1), parent, "Player", Fighter, index == 1 ? 1.75f : 1.82f, 1f, 0f, Person_(person));
            var look = rig.gameObject.AddComponent<PlayerLook>();
            look.animator = rig.GetComponentInChildren<Animator>();
            look.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            look.gripLeft = Hold(rig, false, new GameObject("Grip")).transform;
            look.gripRight = Hold(rig, true, new GameObject("Grip")).transform;
            look.GetComponentInChildren<SkinnedMeshRenderer>().updateWhenOffscreen = true;
            Object.DestroyImmediate(rig);
            return look;
        }

        static GameObject Staff(Color light) => Made("Staff", s =>
        {
            s.Tube(new Vector3(0f, -0.7f, 0f), new Vector3(0f, 0.75f, 0f), 0.022f, 0.018f, ItemModels.DarkWood, 8);
            for (int i = 0; i < 4; i++) s.Tube(new Vector3(0f, 0.72f, 0f), Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0.09f, 0.92f, 0f), 0.014f, 0.004f, ItemModels.DarkWood, 5);
            s.Ball(new Vector3(0f, 0.88f, 0f), new Vector3(0.1f, 0.15f, 0.1f), Shape.Shine(light), 0f, 5, 8);
        });

        static GameObject Helmet() => Made("Helmet", s =>
        {
            s.Tube(new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.05f, 0f), 0.135f, 0.13f, ItemModels.Iron, 14).Tube(new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.15f, 0f), 0.13f, 0.05f, ItemModels.Steel, 14).Tube(new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.2f, 0f), 0.05f, 0f, ItemModels.Steel, 10);
            s.Box(new Vector3(0f, -0.03f, 0.135f), new Vector3(0.025f, 0.14f, 0.02f), ItemModels.Steel);
        });

        // ---------- monsters ----------

        static Material Skin(string source, string name, int k, Color? tint = null, Color? glow = null, bool emissive = false)
        {
            string file = source.Substring(3);
            string folder = file is "Imp" or "Puglin" ? "Beasts/" : "Races/";
            return Packs.Variant(source, name, $"{folder}T_{file}_BaseColor_{k}", tint, glow, emissive ? $"{folder}T_{file}_Emissive" : null);
        }

        static Rig Goblin(string name, int k, float height, Moves moves, string controller, Color? tint, bool stick) => Human(name, null, controller, moves, height, 1f, 0f,
            new Piece { Model = "Beasts/Puglin", Skip = stick ? null : "Stick", Paint = Paint(("MI_Puglin", Skin("MI_Puglin", name + " Skin", k, tint, Color.white * 1.6f, true))) });

        static Rig Orc(string name, bool woman, int k, float height, float girth, Color? tint = null)
        {
            string model = woman ? "Orc_Female" : "Orc_Male";
            return Human(name, null, "Fighter", Fighter, height, girth, 0f, new Piece { Model = "Races/" + model, Paint = Paint(("MI_" + model, Skin("MI_" + model, name + " Skin", k, tint))) });
        }

        static Rig Hooded(string name, bool woman, Material cloth, string controller, Moves moves, float height, Color eyes, float hover = 0f)
        {
            Rig rig = Human(name, null, controller, moves, height, 1f, hover,
                new Piece { Model = woman ? "People/Female_Ranger" : "People/Male_Ranger", Paint = Paint(("MI_Ranger", cloth)) },
                new Piece { Model = woman ? "People/Superhero_Female_FullBody" : "People/Superhero_Male_FullBody", HeadOnly = true, Paint = Paint(("MI_Superhero_Male", Shade), ("MI_Superhero_Female", Shade), ("MI_Eyes", Shade), ("MI_Hair_1", Shade), ("MI_Hair_2", Shade)) });
            float k = height / Person;
            Fix(rig, HumanBodyBones.Head, Made("Eyes", s => { foreach (float x in new[] { -0.033f, 0.033f }) s.Ball(new Vector3(x, 0f, 0f), new Vector3(0.026f, 0.014f, 0.02f), Shape.Shine(eyes), 0f, 4, 6); }), new Vector3(0f, 0.085f, 0.105f) * k);
            return rig;
        }

        static Material Shade => Packs.Plain("Shade", new Color(0.06f, 0.05f, 0.07f));

        static GameObject Club(float length) => Made("Club", s =>
        {
            s.Tube(new Vector3(0f, -0.15f, 0f), new Vector3(0f, length * 0.4f, 0f), 0.03f, 0.04f, ItemModels.DarkWood, 8).Tube(new Vector3(0f, length * 0.38f, 0f), new Vector3(0f, length, 0f), 0.05f, 0.11f, ItemModels.Wood, 9).Tube(new Vector3(0f, length, 0f), new Vector3(0f, length + 0.05f, 0f), 0.11f, 0.06f, ItemModels.Wood, 9);
            for (int i = 0; i < 9; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 137f, 0f) * Vector3.forward, at = new Vector3(0f, length * (0.62f + i % 3 * 0.15f), 0f);
                s.Tube(at + way * 0.07f, at + way * 0.17f, 0.018f, 0f, ItemModels.Bone, 5);
            }
        });

        static GameObject Crown(Color metal, Color gem) => Made("Crown", s =>
        {
            s.Tube(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.05f, 0f), 0.115f, 0.12f, metal, 12);
            for (int i = 0; i < 7; i++) s.Tube(Quaternion.Euler(0f, i * 360f / 7f, 0f) * new Vector3(0f, 0.04f, 0.115f), Quaternion.Euler(0f, i * 360f / 7f, 0f) * new Vector3(0f, 0.15f, 0.14f), 0.025f, 0f, metal, 5);
            s.Ball(new Vector3(0f, 0.035f, 0.12f), Vector3.one * 0.045f, Shape.Shine(gem), 0f, 4, 6);
        });

        /// <summary>A giant of rocks or logs: the skeleton of a person moves separate pieces.</summary>
        static Rig Giant(string name, float height, string controller, Moves moves, Action<Rig, Action<HumanBodyBones, HumanBodyBones, float>> build)
        {
            Rig rig = Human(name, null, controller, moves, height, 1.15f, 0f, new Piece { Model = "Races/Orc_Male", Skip = "Body,Eyes,Hair" });
            Object.DestroyImmediate(rig.GetComponentInChildren<SkinnedMeshRenderer>().gameObject);
            build(rig, null);
            return rig;
        }

        static readonly (HumanBodyBones from, HumanBodyBones to, float wide)[] Limbs =
        {
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.3f), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.3f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.34f), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.34f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.34f), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.34f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.36f), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.36f),
        };

        /// <summary>A model stretched between two points and fixed to a bone.</summary>
        static void Block(Rig rig, HumanBodyBones bone, string model, Vector3 from, Vector3 to, float wide, float turn, Material material = null, float longer = 1.25f)
        {
            GameObject holder = new GameObject("Block");
            GameObject made = Packs.Put(model, holder.transform);
            Renderer[] parts = made.GetComponentsInChildren<Renderer>();
            Bounds b = parts[0].bounds;
            foreach (Renderer part in parts)
            {
                b.Encapsulate(part.bounds);
                if (material != null) part.sharedMaterials = part.sharedMaterials.Select(_ => material).ToArray();
            }
            made.transform.localPosition = -b.center;
            holder.transform.localScale = new Vector3(wide / b.size.x, (to - from).magnitude * longer / b.size.y, wide / b.size.z);
            holder.transform.SetPositionAndRotation((from + to) / 2f, Quaternion.FromToRotation(Vector3.up, to - from) * Quaternion.Euler(0f, turn, 0f));
            holder.transform.SetParent(Bone(rig, bone), true);
        }

        static Rig Golem(string name, float height, Material stone, Color light) => Giant(name, height, "Fighter", Fighter, (rig, _) =>
        {
            float k = height / Person;
            for (int i = 0; i < Limbs.Length; i++) Block(rig, Limbs[i].from, $"Nature/Rock_Medium_{1 + i % 3}", Bone(rig, Limbs[i].from).position, Bone(rig, Limbs[i].to).position, Limbs[i].wide * k, i * 70f, stone);
            Vector3 hips = Bone(rig, HumanBodyBones.Hips).position, chest = Bone(rig, HumanBodyBones.Chest).position, head = Bone(rig, HumanBodyBones.Head).position;
            Block(rig, HumanBodyBones.Hips, "Nature/Rock_Medium_2", hips + Vector3.down * 0.12f * k, hips + Vector3.up * 0.2f * k, 0.52f * k, 20f, stone);
            Block(rig, HumanBodyBones.Chest, "Nature/Rock_Medium_1", chest + Vector3.down * 0.08f * k, chest + Vector3.up * 0.42f * k, 0.95f * k, 180f, stone);
            Block(rig, HumanBodyBones.Head, "Nature/Rock_Medium_3", head + Vector3.up * 0.0f * k, head + Vector3.up * 0.24f * k, 0.36f * k, 90f, stone);
            foreach ((HumanBodyBones hand, HumanBodyBones elbow) in new[] { (HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm), (HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm) })
            {
                Vector3 at = Bone(rig, hand).position, way = (at - Bone(rig, elbow).position).normalized;
                Block(rig, hand, "Nature/Rock_Medium_2", at - way * 0.05f * k, at + way * 0.25f * k, 0.38f * k, 45f, stone);
            }
            foreach (HumanBodyBones foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                Block(rig, foot, "Nature/Rock_Medium_1", Bone(rig, foot).position + new Vector3(0f, -0.1f, 0.06f) * k, Bone(rig, foot).position + new Vector3(0f, 0.06f, 0.06f) * k, 0.4f * k, 0f, stone);
            Fix(rig, HumanBodyBones.Head, Made("Eyes", s => { foreach (float x in new[] { -0.07f, 0.07f }) s.Ball(new Vector3(x, 0f, 0f) * k, new Vector3(0.07f, 0.035f, 0.05f) * k, Shape.Shine(light), 0f, 4, 6); }), new Vector3(0f, 0.13f, 0.17f) * k);
            Fix(rig, HumanBodyBones.Chest, Made("Heart", s => { for (int i = 0; i < 5; i++) s.Tube(Vector3.zero, Quaternion.Euler(i * 40f - 80f, i * 25f - 50f, 0f) * new Vector3(0f, 0f, 0.16f) * k, 0.05f * k, 0f, Shape.Shine(light), 5); }), new Vector3(0f, 0.2f, 0.38f) * k);
        });

        static Rig Treant(string name, float height) => Giant(name, height, "Shambler", Shambler, (rig, _) =>
        {
            float k = height / Person;
            Material bark = Packs.Material("Bark_TwistedTree"), leaves = Packs.Material("Leaves_NormalTree");
            for (int i = 0; i < Limbs.Length; i++) Log(Limbs[i].from, Bone(rig, Limbs[i].from).position, Bone(rig, Limbs[i].to).position, Limbs[i].wide * k * 0.27f, Limbs[i].wide * k * 0.24f);
            Vector3 hips = Bone(rig, HumanBodyBones.Hips).position, chest = Bone(rig, HumanBodyBones.Chest).position, head = Bone(rig, HumanBodyBones.Head).position;
            Log(HumanBodyBones.Hips, hips + Vector3.down * 0.1f * k, hips + Vector3.up * 0.25f * k, 0.15f * k, 0.19f * k);
            Log(HumanBodyBones.Chest, chest + Vector3.down * 0.1f * k, chest + Vector3.up * 0.42f * k, 0.19f * k, 0.26f * k);
            Log(HumanBodyBones.Head, head + Vector3.down * 0.06f * k, head + Vector3.up * 0.24f * k, 0.12f * k, 0.09f * k);
            foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                for (int i = 0; i < 4; i++)
                {
                    Vector3 at = Bone(rig, hand).position, way = new Vector3(Mathf.Sign(at.x), 0.1f, (i - 1.5f) * 0.45f).normalized;
                    Log(hand, at, at + way * 0.3f * k, 0.035f * k, 0.006f * k);
                }
            for (int i = 0; i < 5; i++) Log(HumanBodyBones.Head, head + Vector3.up * 0.18f * k, head + (Quaternion.Euler(0f, i * 72f, 0f) * new Vector3(0f, 0.5f + i % 2 * 0.12f, 0.2f)) * k, 0.035f * k, 0.005f * k);
            foreach ((HumanBodyBones bone, Vector3 at, float size) in new[] { (HumanBodyBones.LeftUpperArm, new Vector3(-0.02f, 0.16f, 0f), 0.34f), (HumanBodyBones.RightUpperArm, new Vector3(0.02f, 0.18f, 0f), 0.38f), (HumanBodyBones.Head, new Vector3(0f, 0.36f, -0.06f), 0.3f), (HumanBodyBones.Hips, new Vector3(0f, 0.02f, -0.1f), 0.3f) })
                Fix(rig, bone, Prop("Nature/Bush_Common_Flowers", size * k, Vector3.down * 0.6f), at * k);
            Fix(rig, HumanBodyBones.Head, Made("Eyes", s => { foreach (float x in new[] { -0.045f, 0.045f }) s.Ball(new Vector3(x, 0f, 0f) * k, new Vector3(0.05f, 0.03f, 0.04f) * k, Shape.Shine(new Color(0.6f, 1f, 0.3f)), 0f, 4, 6); }), new Vector3(0f, 0.12f, 0.105f) * k);

            void Log(HumanBodyBones bone, Vector3 from, Vector3 to, float bottom, float top)
            {
                GameObject log = TreeModels.Log("Log", from, to, bottom, top, bark);
                log.transform.SetParent(Bone(rig, bone), true);
            }
        });

        public static Puppet Enemy(EnemyKind kind)
        {
            string name = kind.ToString();
            switch (kind)
            {
                case EnemyKind.Goblin: return Goblin(name, 1, 1.5f, Fighter, "Fighter", null, true);
                case EnemyKind.Archer:
                {
                    Rig rig = Goblin(name, 2, 1.45f, Fighter, "Fighter", null, false);
                    Hold(rig, false, Item(ItemKind.Bow, 0.9f));
                    return rig;
                }
                case EnemyKind.Shaman:
                {
                    Rig rig = Goblin(name, 3, 1.5f, Caster, "Caster", null, false);
                    Hold(rig, true, Staff(new Color(0.4f, 1f, 0.4f)));
                    Fix(rig, HumanBodyBones.Head, Made("Horns", s => { foreach (float x in new[] { -1f, 1f }) s.Tube(new Vector3(x * 0.12f, 0f, 0f), new Vector3(x * 0.3f, 0.18f, 0f), 0.05f, 0.03f, ItemModels.Bone, 7).Tube(new Vector3(x * 0.3f, 0.18f, 0f), new Vector3(x * 0.26f, 0.4f, 0.04f), 0.03f, 0f, ItemModels.Bone, 7); }), new Vector3(0f, 0.2f, 0f));
                    return rig;
                }
                case EnemyKind.Bomber:
                {
                    Rig rig = Goblin(name, 2, 1.4f, Thrower, "Thrower", new Color(1.2f, 0.75f, 0.6f), false);
                    Fix(rig, HumanBodyBones.Chest, Prop("Props/Barrel", 0.7f), new Vector3(0f, -0.25f, -0.5f), new Vector3(-8f, 0f, 0f));
                    Fix(rig, HumanBodyBones.Chest, Made("Fuse", s => s.Tube(Vector3.zero, new Vector3(0.03f, 0.14f, 0f), 0.012f, 0.01f, ItemModels.Bone, 5).Ball(new Vector3(0.03f, 0.16f, 0f), Vector3.one * 0.08f, Shape.Shine(new Color(1f, 0.6f, 0.1f)), 0.2f, 4, 6)), new Vector3(0f, 0.38f, -0.56f));
                    return rig;
                }
                case EnemyKind.Brute:
                {
                    Rig rig = Orc(name, false, 1, 1.85f, 1.3f);
                    Hold(rig, true, Club(0.95f));
                    return rig;
                }
                case EnemyKind.Boss:
                {
                    Rig rig = Orc(name, false, 2, 1.9f, 1.25f);
                    Hold(rig, true, Item(ItemKind.Greatsword, 1f));
                    Fix(rig, HumanBodyBones.Head, Crown(ItemModels.Gold, new Color(1f, 0.25f, 0.2f)), new Vector3(0f, 0.17f, 0f));
                    Armour(rig, ItemModels.Iron, ItemModels.Gold);
                    return rig;
                }
                case EnemyKind.Troll:
                {
                    Rig rig = Orc(name, false, 3, 1.9f, 1.5f, new Color(0.75f, 0.85f, 0.95f));
                    Hold(rig, true, Club(1.15f));
                    for (int i = 0; i < 5; i++) Fix(rig, i < 3 ? HumanBodyBones.Chest : HumanBodyBones.Hips, Prop("Nature/Rock_Medium_" + (1 + i % 3), 0.09f + i % 2 * 0.03f), new Vector3((i % 3 - 1) * 0.17f, i < 3 ? 0.15f : 0.02f, -0.2f), new Vector3(-70f, i * 50f, 0f));
                    return rig;
                }
                case EnemyKind.Wolf: return Beast(name, "Beasts/Wolf", 0.95f, 5.2f, new[] { "Idle", "Walk", "Gallop", "Attack", "Idle_HitReact_Left", "Death" }, 0.3f, 0.5f, c => c * 0.8f);
                case EnemyKind.Deer: return Beast(name, "Beasts/Stag", 1.75f, 7f, new[] { "Eating", "Walk", "Gallop", "Attack_Headbutt", "Idle_HitReact_Left", "Death" }, 0.3f, 0.5f);
                case EnemyKind.Boar: return Beast(name, "Beasts/Bull", 1.45f, 6f, new[] { "Eating", "Walk", "Gallop", "Attack_Headbutt", "Idle_HitReact_Left", "Death" }, 0.3f, 0.5f, c => c * 0.55f);
                case EnemyKind.Spider: return Beast(name, "Beasts/Spider", 0.95f, 3.5f, new[] { "Spider_Idle", "Spider_Walk", "Spider_Walk", "Spider_Attack", "Spider_Idle", "Spider_Death" }, 0.3f, 0.5f);
                case EnemyKind.Bat: return Beast(name, "Beasts/Bat", 1.1f, 4f, new[] { "Bat_Flying", "Bat_Flying", "Bat_Flying", "Bat_Attack", "Bat_Hit", "Bat_Death" }, 0.25f, 0.5f, null, 0.5f);
                case EnemyKind.Slime: case EnemyKind.Slimelet:
                    return Beast(name, "Beasts/Slime", 0.9f, 2f, new[] { "Slime_Idle", "Slime_Walk", "Slime_Walk", "Slime_Attack", "Slime_Idle", "Slime_Death" }, 0.3f, 0.4f, c => kind == EnemyKind.Slime ? Color.Lerp(c, new Color(0.15f, 0.4f, 0.2f), 0.6f) : Color.Lerp(c, new Color(0.2f, 0.5f, 0.5f), 0.6f));
                case EnemyKind.Skeleton:
                {
                    Rig rig = Bones(name, 1.6f);
                    Hold(rig, true, Item(ItemKind.Sword));
                    return rig;
                }
                case EnemyKind.Shieldbearer:
                {
                    Rig rig = Bones(name, 1.75f);
                    Hold(rig, true, Item(ItemKind.Mace));
                    // The bent arm carries the shield in front of the body.
                    Transform fist = rig.GetComponentsInChildren<Transform>().First(t => t.name == "Middle1.L");
                    GameObject shield = Item(ItemKind.Shield, 1.7f);
                    shield.transform.SetPositionAndRotation(fist.position + new Vector3(0.05f, 0.1f, 0.12f), Quaternion.Euler(0f, -15f, 0f));
                    shield.transform.SetParent(fist, true);
                    return rig;
                }
                case EnemyKind.Wraith: return Hooded(name, true, Packs.Variant("MI_Ranger", "Wraith Cloth", null, new Color(0.45f, 0.65f, 1.1f), new Color(0.02f, 0.06f, 0.12f), "Beasts/T_Imp_Emissive"), "Shambler", Shambler, 1.8f, new Color(0.5f, 0.95f, 1f), 0.25f);
                case EnemyKind.Lich:
                {
                    Rig rig = Hooded(name, false, Packs.Variant("MI_Ranger", "Lich Cloth", "People/T_Ranger_3_BaseColor", new Color(0.6f, 0.45f, 0.95f)), "Caster", Caster, 1.95f, new Color(0.4f, 1f, 0.9f), 0.25f);
                    Hold(rig, true, Staff(new Color(0.4f, 0.95f, 1f)));
                    Fix(rig, HumanBodyBones.Head, Crown(ItemModels.Bone, new Color(0.4f, 0.95f, 1f)), new Vector3(0f, 0.24f, -0.03f));
                    return rig;
                }
                case EnemyKind.Imp: return Human(name, null, "Thrower", Thrower, 1.6f, 1f, 0.25f, new Piece { Model = "Beasts/Imp", Paint = Paint(("MI_Imp", Skin("MI_Imp", "Imp Skin", 1, null, Color.white * 2f, true))) });
                case EnemyKind.Bandit:
                {
                    Rig rig = Hooded(name, false, Packs.Variant("MI_Ranger", "Bandit Cloth", "People/T_Ranger_2_BaseColor"), "Fighter", Fighter, 1.8f, new Color(0.9f, 0.85f, 0.7f));
                    Hold(rig, true, Item(ItemKind.Katana));
                    return rig;
                }
                case EnemyKind.Marksman:
                {
                    Rig rig = Hooded(name, true, Packs.Variant("MI_Ranger", "Marksman Cloth", "People/T_Ranger_3_BaseColor"), "Fighter", Fighter, 1.72f, new Color(0.9f, 0.85f, 0.7f));
                    Hold(rig, false, Item(ItemKind.Bow));
                    return rig;
                }
                case EnemyKind.Treant: return Treant(name, 2f);
                case EnemyKind.Golem: return Golem(name, 1.9f, Packs.Material("Rocks"), new Color(1f, 0.6f, 0.15f));
                case EnemyKind.Colossus: return Golem(name, 2f, Packs.Variant("Rocks", "Dark Rocks", "Nature/Rocks_Desert_Diffuse", new Color(0.6f, 0.55f, 0.7f)), new Color(0.7f, 0.35f, 1f));
                default:
                {
                    // Straw dummy for training.
                    var puppet = new GameObject(name).AddComponent<Puppet>();
                    puppet.body = Kit.Point("Body", puppet.transform, Vector3.zero);
                    Packs.Put("Props/Dummy", puppet.body);
                    return puppet;
                }
            }
        }

        static void Armour(Rig rig, Color plate, Color rim)
        {
            foreach ((HumanBodyBones bone, float x) in new[] { (HumanBodyBones.LeftUpperArm, -1f), (HumanBodyBones.RightUpperArm, 1f) })
                Fix(rig, bone, Made("Pauldron", s =>
                {
                    s.Ball(Vector3.zero, new Vector3(0.3f, 0.2f, 0.3f), plate, 0f, 6, 10).Tube(new Vector3(0f, -0.04f, 0f), new Vector3(0f, -0.01f, 0f), 0.155f, 0.155f, rim, 12);
                    for (int i = 0; i < 3; i++) s.Tube(new Vector3(x * 0.02f, 0.08f, (i - 1) * 0.08f), new Vector3(x * 0.1f, 0.2f, (i - 1) * 0.11f), 0.025f, 0f, ItemModels.Bone, 6);
                }), new Vector3(x * 0.03f, 0.06f, 0f));
            Fix(rig, HumanBodyBones.Hips, Made("Belt", s => s.Tube(new Vector3(0f, -0.03f, 0f), new Vector3(0f, 0.06f, 0f), 0.22f, 0.21f, ItemModels.Leather, 14).Box(new Vector3(0f, 0.015f, 0.21f), new Vector3(0.12f, 0.12f, 0.03f), rim)), new Vector3(0f, 0.05f, 0f));
        }

        static Rig Bones(string name, float height)
        {
            Rig rig = Beast(name, "Beasts/Skeleton", height, 3.2f, new[] { "Idle", "Walk", "Run", "Sword", "HitReact", "Death" }, 0.25f, 0.5f, c => c * new Color(0.85f, 0.8f, 0.68f));
            foreach (Transform dagger in rig.GetComponentsInChildren<Transform>().Where(t => t.name == "Weapon_Dagger").ToArray()) dagger.gameObject.SetActive(false);
            return rig;
        }

        // ---------- animals ----------

        /// <param name="clips">Standing, walk, run, blow, pain, death.</param>
        static Rig Beast(string name, string file, float height, float run, string[] clips, float peak, float strike, Func<Color, Color> dye = null, float hover = 0f)
        {
            var root = new GameObject(name);
            GameObject model = Object.Instantiate(Packs.Source(file), root.transform);
            model.name = "Model";
            foreach (Animation old in model.GetComponentsInChildren<Animation>()) Object.DestroyImmediate(old);
            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();
            Bounds b = parts[0].bounds;
            foreach (Renderer part in parts) b.Encapsulate(part.bounds);
            float size = height / b.size.y;
            model.transform.localScale *= size;
            model.transform.localPosition = new Vector3(0f, -b.min.y * size, 0f);
            foreach (Renderer part in parts) part.sharedMaterials = part.sharedMaterials.Select(m => Painted(name, m, dye)).ToArray();

            AnimationClip Get(int i, bool loop)
            {
                AnimationClip copy = Object.Instantiate(Packs.Clip(file, clips[i]));
                copy.name = $"{name} {clips[i]}{(loop ? "" : " Once")}";
                string path = $"{Folder}{copy.name}.anim";
                var ready = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (ready != null) return ready;
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                AssetDatabase.CreateAsset(copy, path);
                return copy;
            }
            var moves = new Moves
            {
                Idle = Get(0, true), Walk = Get(1, true), Run = Get(2, true), Windup = Get(3, false), Stun = Get(4, true), Hit = Get(4, true), Down = Get(5, false), Death = Get(5, false),
                WalkSpeed = run * 0.28f, RunSpeed = run, Peak = peak, Strike = strike,
            };
            return Finish(root, animator, name, moves, 1f, hover);
        }

        static Material Painted(string owner, Material source, Func<Color, Color> dye)
        {
            Color color = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
            bool eye = source.name.Contains("Eye");
            Material made = Packs.Plain($"{owner} {source.name}", dye != null && !eye ? dye(color) : color, eye ? 0.8f : 0.05f);
            if (source.HasProperty("baseColorTexture")) made.SetTexture("_BaseMap", source.GetTexture("baseColorTexture"));
            return made;
        }
    }
}
