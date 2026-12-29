using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild.Tests
{
    /// <summary>Plays the real scene as a host. Needs the "Play With Mouse" mode, which is on by default.</summary>
    public partial class WorldPlayTests
    {
        static readonly Skill[] Skills = (Skill[])System.Enum.GetValues(typeof(Skill));
        const string Prefix = "Guild.TestSkill.";
        World world;
        PlayerBody player;
        Camera view;

        [UnitySetUp]
        public IEnumerator Load()
        {
            PlayerSkills.Prefix = Prefix;
            AudioListener.volume = 0f; // tests run in the background and must not be heard
            foreach (Skill s in Skills) PlayerPrefs.SetInt(Prefix + s, 0);
            SaveStore.PathOverride = Path.Combine(Application.temporaryCachePath, "test-settlement.json");
            File.Delete(SaveStore.PathOverride);
            VoiceWords.PathOverride = Path.Combine(Application.temporaryCachePath, "test-words.json");
            File.Delete(VoiceWords.PathOverride);
            VoiceWords.ClearMemory();
            yield return Open();
            yield return Found();
        }

        IEnumerator Open()
        {
            yield return SceneManager.LoadSceneAsync("World");
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((World.Instance == null || NetworkPlayer.Local == null) && Time.realtimeSinceStartup < deadline) yield return null;
            world = World.Instance;
            Assert.IsNotNull(world, "host must start by itself");
            player = PlayerBody.Local;
            view = Camera.main;
            if (player.GetComponent<DesktopControls>().enabled == false) Assert.Ignore("XR runtime is active");
            Desktop.ReadInput = false;
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator Close()
        {
            NetworkManager network = NetworkManager.Singleton;
            network.Shutdown();
            while (network.IsListening || network.ShutdownInProgress) yield return null;
            Object.Destroy(network.gameObject);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            yield return Close();
            SaveStore.PathOverride = VoiceWords.PathOverride = null;
            VoiceWords.ClearMemory();
            foreach (Skill s in Skills) PlayerPrefs.DeleteKey(Prefix + s);
            foreach (SkillNode node in SkillTree.Nodes) PlayerPrefs.DeleteKey(Prefix + "Tree." + node.Id);
            PlayerSkills.Prefix = "Guild.Skill.";
        }

        DesktopControls Desktop => player.GetComponent<DesktopControls>();
        Vector3 Ahead(float distance) => Victims.Flat(view.transform.position) + Victims.Flat(view.transform.forward).normalized * distance;
        static Equipment Item(ItemKind kind) => Equipment.Find(kind);
        static Page Open(System.Action menu)
        {
            menu();
            return Panel.Instance.Current;
        }

        /// <summary>Presses a button of the open menu.</summary>
        static void Press(string start)
        {
            PageButton button = Panel.Instance.Current.Buttons.FirstOrDefault(b => b.Text.StartsWith(start));
            Assert.IsTrue(button?.Press != null, $"no button '{start}' among: {string.Join(" | ", Panel.Instance.Current.Buttons.Select(b => b.Text))}");
            Assert.IsTrue(button.Enabled, $"'{start}' must be enabled");
            button.Press();
        }

        void SetPlot(int index, Building type, int level) => world.Plots[index] = new Plot { Type = type, Level = level, Health = Buildings.Health(level) };
        void Give(ItemKind kind, int tier = 2)
        {
            if (kind == ItemKind.Potion) world.Potions.Value = Mathf.Max(1, world.Potions.Value);
            else if (world.Tier(kind) < tier) world.Tiers[(int)kind] = tier;
        }

        /// <summary>Tests of the settlement start where the heart of the fort is already awake.</summary>
        IEnumerator Found()
        {
            Rich();
            world.FoundRpc();
            for (int i = 0; i < Bundle.Kinds; i++) world.Stock[i] = 60;
            world.Potions.Value = 2;
            player.TeleportTo(Places.Instance.home.position);
            yield return new WaitForSeconds(0.3f);
        }

        void Rich()
        {
            for (int i = 0; i < Bundle.Kinds; i++) world.Stock[i] = 500;
        }
        static void Learn(Skill skill, int xp) => PlayerPrefs.SetInt(Prefix + skill, xp);

        /// <summary>Changes one villager on the host.</summary>
        void Edit(int id, System.Func<Villager, Villager> change)
        {
            for (int i = 0; i < world.Villagers.Count; i++) if (world.Villagers[i].Id == id) world.Villagers[i] = change(world.Villagers[i]);
        }

        Villager Awaken(int id, Job job, Rank rank = Rank.D)
        {
            Edit(id, v =>
            {
                v.Awakened = true;
                v.Job = job;
                v.Rank = rank;
                return v;
            });
            world.TryGet(id, out Villager made);
            return made;
        }

        static void KillAll()
        {
            foreach (Enemy mob in Enemy.All.ToArray()) if (mob.Kind != EnemyKind.Dummy) mob.Damage(100000f);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string message)
        {
            float deadline = Time.time + seconds;
            while (!done() && Time.time < deadline) yield return null;
            Assert.IsTrue(done(), message);
        }

        IEnumerator PointAt(Component target)
        {
            view.transform.LookAt(target.GetComponentInChildren<Collider>().bounds.center);
            Desktop.Cursor = view.WorldToScreenPoint(target.GetComponentInChildren<Collider>().bounds.center);
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator Click(Component target)
        {
            yield return PointAt(target);
            Desktop.Use(true);
            Desktop.Use(false);
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator Take(ItemKind kind)
        {
            Give(kind);
            yield return null;
            yield return null;
            Equipment item = Item(kind);
            Assert.IsTrue(item.Owned, $"{kind} must be owned");
            if (item.IsHeld) yield break;
            if (item.Slot < 0) item.PutOnBelt(0);
            Desktop.SwapWithSlot(item.Slot);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(item.IsHeld, $"{kind} must be taken from the belt");
            view.transform.localRotation = Quaternion.identity;
            Desktop.Cursor = new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator Strike(Swing swing)
        {
            Desktop.Attack(swing);
            yield return null;
            while (Desktop.IsSwinging) yield return null;
            yield return null;
        }

        /// <summary>A strong mob that stands still.</summary>
        Enemy Target(float distance, EnemyKind kind = EnemyKind.Boss)
        {
            Enemy mob = world.SpawnEnemy(kind, Rank.S, Ahead(distance), false);
            mob.Stun(60f);
            return mob;
        }

        /// <summary>Blows push mobs away; the player steps closer again.</summary>
        void StepTo(Enemy mob, float distance) => player.TeleportTo(Victims.Flat(mob.transform.position) + Vector3.back * distance);

        /// <summary>Looks at the mob for a while, so that the aim dot and the hand settle.</summary>
        IEnumerator LookAt(Enemy mob, float seconds = 0.3f)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (mob != null) view.transform.LookAt(mob.Chest);
                yield return null;
            }
        }

        // ---------- combat ----------

        [UnityTest]
        public IEnumerator EveryWeaponHitsWithEverySwing([Values(ItemKind.Sword, ItemKind.Axe, ItemKind.Spear, ItemKind.Dagger, ItemKind.Shield, ItemKind.Hammer, ItemKind.Pickaxe, ItemKind.Hatchet,
            ItemKind.Greatsword, ItemKind.Mace, ItemKind.Scythe, ItemKind.Katana, ItemKind.Glaive, ItemKind.Claws)] ItemKind kind)
        {
            yield return Take(kind);
            float distance = kind is ItemKind.Spear or ItemKind.Glaive ? 1.8f : 1.35f;
            Enemy mob = Target(distance);
            yield return LookAt(mob);
            Desktop.Cursor = new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;
            var swings = Item(kind).GetComponent<Weapon>().Chops ? new[] { Guild.Swing.Overhead } : new[] { Guild.Swing.Left, Guild.Swing.Right, Guild.Swing.Overhead, Guild.Swing.Uppercut, Guild.Swing.Thrust };
            string missed = "";
            foreach (Swing swing in swings)
            {
                float before = mob.Health;
                StepTo(mob, distance);
                yield return Strike(swing);
                if (mob.Health >= before) missed += swing + " ";
            }
            Assert.IsEmpty(missed, $"{kind} must hit");
            Desktop.TakeOrDrop();
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(Item(kind).IsHeld);
        }

        [UnityTest]
        public IEnumerator SwingsMakeTechniques()
        {
            Learn(Skill.Combat, 2000);
            yield return Take(ItemKind.Sword);
            Enemy mob = Target(1.35f);
            yield return LookAt(mob);
            (Technique, Swing[])[] chains =
            {
                (Techniques.Cross, new[] { Guild.Swing.Left, Guild.Swing.Right, Guild.Swing.Overhead }),
                (Techniques.Whirl, new[] { Guild.Swing.Right, Guild.Swing.Left, Guild.Swing.Right }),
                (Techniques.Comet, new[] { Guild.Swing.Uppercut, Guild.Swing.Overhead }),
                (Techniques.Rain, new[] { Guild.Swing.Thrust, Guild.Swing.Thrust, Guild.Swing.Thrust }),
            };
            foreach ((Technique technique, Swing[] swings) in chains)
            {
                Swordplay.Reset();
                foreach (Swing swing in swings)
                {
                    StepTo(mob, 1.35f);
                    yield return Strike(swing);
                }
                Assert.AreEqual(technique.Title, Swordplay.Last?.Title, string.Join(" ", Swordplay.Moves));
            }
        }

        [UnityTest]
        public IEnumerator ThrownAxeHitsAndComesBack()
        {
            yield return Take(ItemKind.Axe);
            Desktop.SwapWithSlot(1); // now it has a place on the belt
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, Item(ItemKind.Axe).Slot);
            Desktop.SwapWithSlot(1);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Item(ItemKind.Axe).IsHeld);
            Enemy mob = Target(5f);
            yield return LookAt(mob);
            Desktop.Throw();
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "thrown axe must hit");
            yield return Until(() => Item(ItemKind.Axe).Slot == 1, 4f, "axe must come back to the belt");
        }

        [UnityTest]
        public IEnumerator BowShoots()
        {
            yield return Take(ItemKind.Bow);
            Enemy mob = Target(8f);
            yield return LookAt(mob);
            Desktop.Use(true);
            yield return LookAt(mob, 1.1f);
            Desktop.Use(false);
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "arrow must hit");
        }

        [UnityTest]
        public IEnumerator GuardStopsBlows([Values(ItemKind.Sword, ItemKind.Shield)] ItemKind kind)
        {
            yield return Take(kind);
            Desktop.Blocking = true;
            float lost = 0f;
            player.Health.Damaged += amount => lost += amount;
            int blows = 0;
            Enemy mob = world.SpawnEnemy(EnemyKind.Brute, Rank.E, Ahead(1.6f), false);
            bool was = false;
            for (float t = 0f; t < 7f && blows < 3; t += Time.deltaTime)
            {
                if (was && !mob.WindingUp) blows++;
                was = mob.WindingUp;
                yield return null;
            }
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(blows, 0, "mob must attack");
            float open = Bestiary.Stats(EnemyKind.Brute).Damage * blows;
            Assert.Less(lost, open * (1f - Arsenal.Stats(kind).GuardPower) + 1f, $"{blows} blows");
        }

        [UnityTest]
        public IEnumerator EveryMobHurtsPlayerAndDies([Values(EnemyKind.Goblin, EnemyKind.Brute, EnemyKind.Boss, EnemyKind.Archer, EnemyKind.Wolf, EnemyKind.Shaman, EnemyKind.Bomber,
            EnemyKind.Skeleton, EnemyKind.Shieldbearer, EnemyKind.Wraith, EnemyKind.Imp, EnemyKind.Lich, EnemyKind.Colossus, EnemyKind.Boar, EnemyKind.Spider, EnemyKind.Bat,
            EnemyKind.Bandit, EnemyKind.Marksman, EnemyKind.Slime, EnemyKind.Slimelet, EnemyKind.Treant, EnemyKind.Golem, EnemyKind.Troll)] EnemyKind kind)
        {
            player.TeleportTo(new Vector3(-12f, 0f, 14f)); // far from villagers
            yield return new WaitForSeconds(0.3f);
            Enemy mob = world.SpawnEnemy(kind, Rank.E, Ahead(5f), false, Elite.Vampire);
            yield return null;
            Assert.Greater(mob.Health, 0f);
            if (Bestiary.Stats(kind).Calm) mob.Damage(1f); // it fights only when hurt
            bool hurt = false;
            player.Health.Damaged += _ => hurt = true;
            yield return Until(() => hurt, 14f, $"{kind} must hurt the player");
            if (mob == null || mob.IsDead) yield break; // the bomber is gone with its bomb
            mob.Damage(100000f);
            yield return Until(() => mob == null, 3f, "dead mob must disappear");
        }

        // ---------- magic ----------

        [UnityTest]
        public IEnumerator EverySpellWorks([ValueSource(typeof(RuneRecognizer), nameof(RuneRecognizer.Runes))] Rune rune)
        {
            yield return Take(ItemKind.Wand);
            var wand = Object.FindAnyObjectByType<Wand>();
            Enemy mob = Target(rune == Rune.Circle ? 2f : 4f);
            yield return LookAt(mob);
            float before = Vector3.Distance(mob.transform.position, player.HeadPosition);
            if (rune == Rune.Peak) player.Health.TakeDamage(60f);
            wand.Cast(rune);
            switch (rune)
            {
                case Rune.Circle:
                    yield return null;
                    Assert.IsTrue(RuneShield.Blocks(mob.Chest, player.HeadPosition + Vector3.down * 0.35f), "shield must stand between");
                    break;
                case Rune.Peak:
                    yield return null;
                    yield return null;
                    Assert.Greater(player.Health.Current, 70f);
                    break;
                default:
                    yield return Until(() => mob.Health < mob.MaxHealth, 3f, $"{rune} must hurt");
                    break;
            }
        }

        [UnityTest]
        public IEnumerator FireballWaitsOnTipUntilSecondClick()
        {
            yield return Take(ItemKind.Wand);
            var wand = Object.FindAnyObjectByType<Wand>();
            Enemy mob = Target(6f);
            var center = new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;
            yield return Draw(center, view.pixelHeight * 0.2f, RuneRecognizer.Shape(Rune.Triangle));
            Assert.AreEqual(Rune.Triangle, wand.Charged, "a drawn fireball waits on the tip");
            yield return LookAt(mob);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(mob.MaxHealth, mob.Health, "nothing flies before the second click");
            yield return Release();
            Assert.AreEqual(Rune.None, wand.Charged);
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "fireball must fly where the player looks");
        }

        [UnityTest]
        public IEnumerator EveryRuneIsDrawnWithMouse([Values] bool running)
        {
            foreach (Rune known in RuneRecognizer.Runes) PlayerPrefs.SetInt(Prefix + "Tree.spell." + known, 1);
            yield return Take(ItemKind.Wand);
            var wand = Object.FindAnyObjectByType<Wand>();
            var center = new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;
            foreach (Rune rune in RuneRecognizer.Runes)
            {
                player.RestoreMana();
                yield return null;
                int trained = PlayerPrefs.GetInt(Prefix + Skill.Magic);
                float mana = 0f;
                runs = running;
                yield return Draw(center, view.pixelHeight * 0.2f, RuneRecognizer.Shape(rune));
                runs = false;
                Assert.AreEqual(Spellbook.Info(rune).Held ? rune : Rune.None, wand.Charged, $"{rune}: only projectiles wait on the tip");
                if (wand.Charged != Rune.None) yield return Release();
                player.TeleportTo(Places.Instance.home.position);
                mana = PlayerBody.MaxMana - player.Mana;
                Assert.AreEqual(trained + 2, PlayerPrefs.GetInt(Prefix + Skill.Magic), $"{rune} must be cast");
                Assert.AreEqual(Spellbook.Info(rune).Mana, mana, 2f, $"another spell was cast instead of {rune}");
                yield return new WaitForSeconds(0.2f);
            }
        }

        [UnityTest]
        public IEnumerator FireballFliesToAimDot()
        {
            Assert.IsNull(Object.FindAnyObjectByType<AimDot>(), "no dot without the wand");
            yield return Take(ItemKind.Wand);
            Enemy mob = Target(6f);
            // The hand is far aside, as after drawing a rune.
            Desktop.Cursor = new Vector2(view.pixelWidth * 0.9f, view.pixelHeight * 0.2f);
            yield return LookAt(mob);
            var aim = Object.FindAnyObjectByType<AimDot>();
            Assert.IsTrue(aim.HasEnemy, "dot must show the enemy");
            Vector3 onScreen = view.WorldToViewportPoint(aim.transform.position);
            Assert.Less(Vector2.Distance(onScreen, Vector2.one * 0.5f), 0.02f, "dot must be in the middle of the view");
            Object.FindAnyObjectByType<Wand>().Cast(Rune.Triangle);
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "fireball must hit what the dot shows");
            Desktop.TakeOrDrop();
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(Object.FindAnyObjectByType<AimDot>(), "dot must disappear with the wand");
        }

        bool runs;

        /// <summary>The second click that throws a spell from the tip.</summary>
        IEnumerator Release()
        {
            Desktop.Use(true);
            yield return null;
            yield return null;
            Desktop.Use(false);
            yield return null;
        }

        IEnumerator Draw(Vector2 center, float size, params Vector2[] shape)
        {
            Desktop.Cursor = center + shape[0] * size;
            yield return new WaitForSeconds(0.3f);
            Desktop.Use(true);
            float perSegment = 1.2f / (shape.Length - 1);
            for (int i = 1; i < shape.Length; i++)
                for (float t = 0f; t < perSegment; t += Time.deltaTime)
                {
                    Desktop.Cursor = center + Vector2.Lerp(shape[i - 1], shape[i], t / perSegment) * size;
                    if (runs)
                    {
                        // Starts, turns and changes direction while drawing.
                        Vector3 way = Mathf.Sin(Time.time * 3f) > 0f ? Vector3.right : Vector3.left;
                        player.GetComponentInChildren<CharacterController>().Move(way * (3f * Time.deltaTime));
                        player.transform.RotateAround(view.transform.position, Vector3.up, Mathf.Cos(Time.time * 2f) * 40f * Time.deltaTime);
                    }
                    yield return null;
                }
            Desktop.Use(false);
            yield return null;
            yield return null;
        }

        // ---------- settlement ----------

        IEnumerator HammerUntil(System.Func<bool> done, Component post)
        {
            yield return Take(ItemKind.Hammer);
            Vector3 place = post.GetComponentInChildren<Collider>().bounds.center;
            player.TeleportTo(Victims.Flat(place) + Vector3.back * 1.2f);
            for (int i = 0; i < 14 && !done(); i++)
            {
                yield return PointAt(post);
                yield return Strike(Guild.Swing.Overhead);
            }
            Assert.IsTrue(done(), "the hammer must finish the work");
        }

        [UnityTest]
        public IEnumerator FarmIsBuiltFromMenuWithHammer()
        {
            BuildSite site = Places.Instance.Site(2);
            player.TeleportTo(Victims.Flat(site.GetComponentInChildren<Collider>().bounds.center) + Vector3.back * 1.6f);
            yield return PointAt(site);
            Desktop.TouchUnderCursor();
            yield return null;
            Assert.IsTrue(Panel.Instance.IsOpen, "touching the post must open the menu");
            // A real click on the button of the panel.
            PanelButton farm = Object.FindObjectsByType<PanelButton>().First(b => b.GetComponentInChildren<TextMesh>().text.StartsWith("Ферма"));
            yield return PointAt(farm);
            Desktop.Use(true);
            Desktop.Use(false);
            yield return null;
            Press("Строить");
            Panel.Close();
            Assert.IsTrue(world.PlotAt(2).UnderWork);
            Assert.AreEqual(Building.Farm, world.PlotAt(2).Type);
            yield return HammerUntil(() => world.PlotAt(2).Level == 1, site);
            Assert.AreEqual(1, world.LevelOf(Building.Farm));
        }

        [UnityTest]
        public IEnumerator HatchetIsMadeByHandAndUpgradedAtAnvil()
        {
            Rich();
            yield return null;
            Assert.IsFalse(world.Owns(ItemKind.Hatchet));
            Open(Menus.OpenBag);
            Press(Crafts.Title(ItemKind.Hatchet, 1));
            Press("Создать");
            yield return null;
            Assert.AreEqual(1, world.Tier(ItemKind.Hatchet));
            Assert.Less(world.Count(Resource.Wood), 500);
            yield return null;
            Assert.IsTrue(Item(ItemKind.Hatchet).Owned);
            Assert.IsNotNull(world.CraftProblem(ItemKind.Hatchet, NetworkPlayer.Local.Chest), "bronze needs an anvil nearby");
            PlaceBuilt(Structure.Anvil, Victims.Flat(NetworkPlayer.Local.Chest) + Vector3.forward * 3f);
            yield return null;
            Open(Menus.OpenBag);
            Press(Crafts.Title(ItemKind.Hatchet, 2));
            Press("Улучшить");
            yield return null;
            Assert.AreEqual(2, world.Tier(ItemKind.Hatchet));
        }

        [UnityTest]
        public IEnumerator EveryMenuFitsTheBoard()
        {
            Rich();
            for (int i = 0; i < Buildings.Choice.Length; i++) SetPlot(2 + i, Buildings.Choice[i], 2);
            VillagerNpc npc = VillagerNpc.Find(world.Villagers[0].Id);
            Awaken(npc.Id, Job.Guardian);
            yield return null;
            string problems = "";
            var pages = new List<(string, System.Action)>
            {
                ("villager", () => Menus.OpenVillager(npc)), ("work", () => { Menus.OpenVillager(npc); Press("Дать работу"); }),
                ("portal", Menus.OpenPortal), ("friends", Menus.OpenFriends), ("words", Menus.OpenWords),
                ("address", () => { Menus.OpenFriends(); Press("Войти по адресу"); }),
                ("bag", Menus.OpenBag), ("tree", Menus.OpenSkills), ("forge", () => Menus.OpenSite(0)),
                ("main", Menus.OpenMain), ("build", Menus.OpenBuild), ("villagers", () => { Menus.OpenMain(); Press("Жители"); }), ("skills", () => { Menus.OpenMain(); Press("Мои навыки"); }),
                ("mastery", () => { Menus.OpenMain(); Press("Оружие и"); }), ("super", () => { Menus.OpenMain(); Press("Оружие и"); Press("Меч"); }),
                ("node", () => Menus.OpenNode(Places.Instance.nodes.First(n => n.kind == NodeKind.Ore))),
            };
            foreach (ItemKind kind in Arsenal.All) Give(kind, 4);
            for (int i = 0; i < 6; i++) world.AddVillager();
            int guest = world.CallGuest();
            yield return null;
            pages.Add(("guest", () => Menus.OpenVillager(VillagerNpc.Find(guest))));
            for (int i = 0; i < Constructions.Count; i++)
            {
                var type = (Structure)i;
                string title = Constructions.Info(type).Title;
                int id = PlaceBuilt(type, new Vector3(-40f + i * 6f, 0f, -24f - 4f * (i % 2)));
                pages.Add(("placed " + type, () => Menus.OpenStructure(id)));
                pages.Add(("structure " + type, () => { Menus.OpenBuild(); Press(title); }));
            }
            yield return null;
            for (int i = 0; i < Buildings.PlotCount; i++)
            {
                int index = i;
                pages.Add(("site " + i, () => Menus.OpenSite(index)));
            }
            foreach ((string name, System.Action open) in pages)
            {
                open();
                yield return null;
                Check(name);
            }
            SetPlot(2, Building.None, 0);
            Menus.OpenSite(2);
            yield return null;
            Check("choice");
            Press("Башня магов");
            yield return null;
            Check("confirm");
            Assert.IsEmpty(problems);

            void Check(string page)
            {
                Transform board = Panel.Instance.transform.Find("Board");
                Bounds plate = Local(board, board.Find("Panel Plate").GetComponent<Renderer>());
                float bottom = float.MaxValue;
                foreach (PanelButton button in board.GetComponentsInChildren<PanelButton>())
                {
                    Bounds face = Local(board, button.GetComponentInChildren<MeshFilter>().GetComponent<Renderer>());
                    TextMesh label = button.GetComponentInChildren<TextMesh>();
                    if (label.text == "") continue;
                    Bounds text = Local(board, label.GetComponent<Renderer>());
                    if (text.size.x > face.size.x) problems += $"{page}: '{label.text}' {text.size.x:F3} > {face.size.x:F3}\n";
                    if (button.name != "Close") bottom = Mathf.Min(bottom, face.min.y);
                    if (button.name != "Close") bodyFloor = Mathf.Max(bodyFloor, face.max.y);
                }
                Bounds body = Local(board, board.Find("Body").GetComponent<Renderer>()), title = Local(board, board.Find("Title").GetComponent<Renderer>());
                if (body.size.x > plate.size.x) problems += $"{page}: body {body.size.x:F3} > {plate.size.x:F3}\n";
                if (title.size.x > plate.size.x) problems += $"{page}: title\n";
                if (body.min.y < bodyFloor && Panel.Instance.Current.Canvas == null) problems += $"{page}: body over buttons {body.min.y:F3} < {bodyFloor:F3}\n";
                if (bottom < plate.min.y) problems += $"{page}: buttons below the board\n";
                bodyFloor = float.MinValue;
            }
        }

        float bodyFloor = float.MinValue;

        static Bounds Local(Transform board, Renderer part)
        {
            Bounds box = part.localBounds;
            var result = new Bounds(board.InverseTransformPoint(part.transform.TransformPoint(box.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                result.Encapsulate(board.InverseTransformPoint(part.transform.TransformPoint(corner)));
            }
            return result;
        }

        [UnityTest]
        public IEnumerator VillagerIsAwakenedHiredAndWorks()
        {
            VillagerNpc npc = VillagerNpc.Find(world.Villagers[0].Id);
            player.TeleportTo(Victims.Flat(npc.transform.position) + Vector3.back * 1.8f);
            yield return PointAt(npc);
            Desktop.TouchUnderCursor();
            yield return null;
            Press("Пробудить");
            Assert.IsTrue(world.TryGet(npc.Id, out Villager v) && v.Awakened);
            yield return null;
            Panel.Close();
            SetPlot(2, Building.Farm, 1);
            world.WorkRpc(npc.Id, Work.Farmer);
            world.TryGet(npc.Id, out v);
            Assert.AreEqual(Work.Farmer, v.Work);
            int food = world.Count(Resource.Food);
            player.TeleportTo(Places.Instance.home.position);
            Time.timeScale = 10f;
            yield return Until(() => Vector3.Distance(npc.transform.position, Places.Instance.Site(2).Chest) < 4f, 30f, "farmer must walk to the farm");
            yield return Until(() => world.Count(Resource.Food) > food, 90f, "farmer must bring food");
            world.SquadRpc(npc.Id);
            world.TryGet(npc.Id, out v);
            Assert.AreEqual(VillagerState.Squad, v.State);
            world.TreatRpc(npc.Id);
            world.TryGet(npc.Id, out Villager treated);
            Assert.Greater(treated.Bond, v.Bond);
        }

        [UnityTest]
        public IEnumerator SquadClearsPortalAlone()
        {
            int id = world.Villagers[0].Id;
            Awaken(id, Job.Fighter, Rank.S);
            world.SquadRpc(id);
            world.OpenPortal(Rank.E);
            world.SendSquadRpc();
            Assert.IsTrue(world.SquadInside.Value);
            Assert.IsFalse(world.CanEnterPortal);
            Time.timeScale = 15f;
            yield return Until(() => !world.SquadInside.Value, 60f, "squad must come back");
            world.TryGet(id, out Villager v);
            Assert.IsTrue(v.State == VillagerState.Wounded || world.Portal.Value == PortalState.Closed, $"unexpected result: {v.State}");
            Assert.Greater(v.Xp + v.Level, 1, "raid must give experience");
        }

        [UnityTest]
        public IEnumerator PotionHeals()
        {
            player.Health.TakeDamage(60f);
            int potions = world.Potions.Value;
            Assert.Greater(potions, 0);
            PotionFlask.Drink();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(potions - 1, world.Potions.Value);
            Assert.Greater(player.Health.Current, 60f);
        }

        // ---------- portal ----------

        [UnityTest]
        public IEnumerator RaidWithPlayerAndAlly([Values] Theme theme)
        {
            int id = world.Villagers[0].Id;
            Awaken(id, Job.Fighter, Rank.S);
            world.SquadRpc(id);
            yield return Take(ItemKind.Sword);
            world.OpenPortal(Rank.E, theme);
            int ore = world.Count(Resource.Ore);

            player.TeleportTo(Places.Instance.portal.position + Vector3.back * 0.5f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(player.InDungeon, "walking into the portal must lead to the dungeon");
            Assert.Less(Vector3.Distance(Item(ItemKind.Sword).transform.position, player.HeadPosition), 2.5f, "held sword must travel too");
            Assert.AreEqual(Bestiary.RaidSize(Rank.E) + 1, world.MobsLeft.Value);
            VillagerNpc ally = VillagerNpc.Find(id);
            Assert.IsTrue(Places.Instance.InDungeon(ally.transform.position), "squad must follow the player");

            DungeonMap map = Places.Instance.Dungeon(theme);
            foreach (Transform spot in map.mobSpots.Append(map.bossSpot).Append(map.start).Append(Object.FindObjectsByType<LootChest>().First(c => c.transform.IsChildOf(map.transform)).transform))
            {
                var path = new UnityEngine.AI.NavMeshPath();
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(spot.position, out UnityEngine.AI.NavMeshHit floor, 1.6f, -1), $"{spot.name} is not on the floor");
                UnityEngine.AI.NavMesh.CalculatePath(map.start.position, floor.position, -1, path);
                Assert.AreEqual(UnityEngine.AI.NavMeshPathStatus.PathComplete, path.status, $"no way to {spot.name} {spot.localPosition}");
            }

            // The order sends the ally to the nearest mob.
            Enemy mob = Enemy.All.Where(e => e.Kind != EnemyKind.Dummy).OrderBy(e => Vector3.Distance(e.transform.position, ally.transform.position)).First();
            float all = Enemy.All.Sum(e => e.Health);
            world.OrderRpc(SquadOrder.Attack, mob.transform.position);
            Time.timeScale = 4f;
            yield return Until(() => Enemy.All.Sum(e => e.Health) < all, 25f, "ally must attack on order");
            Time.timeScale = 1f;

            int essence = world.Count(Resource.Essence);
            world.OpenChestRpc();
            Assert.Greater(world.Count(Resource.Essence), essence, "chest must give loot");
            KillAll();
            yield return Until(() => world.RaidWon.Value, 3f, "raid must be won");
            yield return new WaitForSeconds(7f);
            Assert.IsTrue(player.InDungeon, "there must be time for the chest");
            PortalGate way = Object.FindObjectsByType<PortalGate>().Where(g => g.name == "Victory Gate").OrderBy(g => Vector3.Distance(g.transform.position, map.bossSpot.position)).First();
            player.TeleportTo(map.bossSpot.position + Vector3.left * 2f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(player.InDungeon);
            player.TeleportTo(way.transform.position);
            yield return Until(() => world.Portal.Value == PortalState.Closed, 3f, "the portal must close when everybody has left");
            Assert.IsFalse(player.InDungeon, "the gate next to the boss must lead home");
            Assert.Greater(world.Count(Resource.Ore), ore);
            Assert.AreEqual(4, world.Villagers.Count, "a new villager must come");
        }

        [UnityTest]
        public IEnumerator FallenAllyIsHelpedUpAndFriendSavesPlayer()
        {
            int id = world.Villagers[0].Id;
            Awaken(id, Job.Guardian);
            Edit(id, v =>
            {
                v.Bond = 90;
                return v;
            });
            world.SquadRpc(id);
            world.OpenPortal(Rank.E);
            player.EnterDungeon();
            world.EnterPortalRpc();
            yield return new WaitForSeconds(0.4f);
            VillagerNpc ally = VillagerNpc.Find(id);
            ally.TakeHit(10000f);
            Assert.IsTrue(ally.IsDown);
            yield return null;
            ally.Touch();
            yield return null;
            Assert.IsFalse(ally.IsDown, "touch must help the ally up");

            player.Health.TakeDamage(1000f);
            yield return null;
            Assert.IsTrue(player.InDungeon, "a friend must save the player once");
            Assert.Greater(player.Health.Current, 0f);
            player.Health.TakeDamage(1000f);
            yield return null;
            Assert.IsFalse(player.InDungeon, "the second death leads home");
            Assert.AreEqual(player.Health.Max, player.Health.Current);
            Assert.Less(Victims.Flat(player.HeadPosition - Places.Instance.home.position).magnitude, 1f);
        }

        [UnityTest]
        public IEnumerator SpikesHurt()
        {
            world.OpenPortal(Rank.E, Theme.Cave);
            player.EnterDungeon();
            yield return null;
            SpikeTrap trap = Object.FindObjectsByType<SpikeTrap>().First(t => t.transform.IsChildOf(Places.Instance.Dungeon(Theme.Cave).transform));
            player.TeleportTo(trap.transform.position);
            bool hurt = false;
            player.Health.Damaged += _ => hurt = true;
            yield return Until(() => hurt, 5f, "spikes must hurt");
        }

        [UnityTest]
        public IEnumerator BreachGoesThroughGateToCoreAndEnds([Values(0, 3)] int walls)
        {
            player.TeleportTo(new Vector3(19f, 0f, -20f)); // out of the way
            if (walls > 0) SetPlot(Buildings.WallsPlot, Building.Walls, walls);
            world.OpenPortal(Rank.E);
            world.StartBreach();
            Time.timeScale = 5f;
            float began = Time.time;
            yield return Until(() => world.Core.Value < Rules.CoreHealth, 90f, "mobs must reach the core");
            Debug.Log($"CORE HURT after {Time.time - began:F1} s by " + string.Join(", ", Enemy.All.Select(e => $"{e.Kind} {e.transform.position:F1}")));
            KillAll();
            yield return Until(() => world.Portal.Value == PortalState.Closed, 5f, "breach must end");
            Assert.AreEqual(Rules.CoreHealth, world.Core.Value);
        }

        [UnityTest]
        public IEnumerator TowerShootsBreachMobs()
        {
            player.TeleportTo(new Vector3(19f, 0f, -20f));
            SetPlot(2, Building.WatchTower, 3);
            world.OpenPortal(Rank.E);
            world.StartBreach();
            yield return null;
            int first = Bestiary.BreachSize(Rank.E);
            Time.timeScale = 5f;
            yield return Until(() => world.MobsLeft.Value < first, 90f, "tower must kill");
        }

        [UnityTest]
        public IEnumerator BuildingsAreBrokenAndRepaired()
        {
            Rich();
            SetPlot(3, Building.House, 1);
            int capacity = world.Capacity;
            world.DamagePlot(3, 1000f);
            Assert.IsTrue(world.PlotAt(3).Broken);
            Assert.Less(world.Capacity, capacity);
            world.StartWorkRpc(3, Building.House);
            for (int i = 0; i < 4; i++) world.HammerPlotRpc(3, false);
            Assert.IsTrue(world.PlotAt(3).Works, "four blows must repair");
            Assert.AreEqual(1, world.PlotAt(3).Level);
            world.DemolishRpc(3);
            Assert.AreEqual(Building.None, world.PlotAt(3).Type);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FallenCoreCostsHalfOfSupplies()
        {
            world.Stock[(int)Resource.Ore] = 100;
            world.OpenPortal(Rank.E);
            world.StartBreach();
            world.DamageCore(100000f);
            yield return null;
            Assert.AreEqual(50, world.Count(Resource.Ore));
            Assert.AreEqual(PortalState.Closed, world.Portal.Value);
        }

        [UnityTest]
        public IEnumerator SettlementIsSaved()
        {
            int id = world.Villagers[0].Id;
            Awaken(id, Job.Archer, Rank.B);
            SetPlot(4, Building.Mine, 2);
            world.Stock[(int)Resource.Ore] = 77;
            Give(ItemKind.Bow);
            yield return Close();
            yield return Open();
            Assert.AreEqual(77, world.Count(Resource.Ore));
            Assert.IsTrue(world.TryGet(id, out Villager v) && v.Awakened);
            Assert.AreEqual((Rank.B, Job.Archer), (v.Rank, v.Job));
            Assert.AreEqual(2, world.LevelOf(Building.Mine));
            Assert.IsTrue(world.Owns(ItemKind.Bow));
            Assert.AreEqual(3, world.Villagers.Count);
        }

        [UnityTest]
        public IEnumerator PlayerWalksFreely([Values] bool withSword)
        {
            if (withSword) yield return Take(ItemKind.Sword);
            var body = player.GetComponentInChildren<CharacterController>();
            foreach (Vector3 way in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                player.TeleportTo(Places.Instance.home.position);
                yield return new WaitForSeconds(0.5f);
                Vector3 start = player.HeadPosition;
                for (float t = 0f; t < 0.6f; t += Time.deltaTime)
                {
                    body.Move(way * (3f * Time.deltaTime));
                    yield return null;
                }
                Assert.Greater(Vector3.Dot(player.HeadPosition - start, way), 1.5f, $"something stops the player on the way {way}");
            }
        }

        [UnityTest]
        public IEnumerator HeldItemComesBackFromBehindWall()
        {
            yield return Take(ItemKind.Sword);
            Equipment sword = Item(ItemKind.Sword);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = player.HeadPosition + Vector3.back * 2f;
            wall.transform.localScale = new Vector3(6f, 6f, 0.5f);
            sword.GetComponent<Rigidbody>().position = sword.transform.position = player.HeadPosition + Vector3.back * 4f;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.6f);
            Object.Destroy(wall);
            Assert.IsTrue(sword.IsHeld);
            Assert.Less(Vector3.Distance(sword.transform.position, player.HeadPosition), 2f);
        }
    }
}
