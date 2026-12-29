using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Guild.Tests
{
    /// <summary>The open land: gathering, building anywhere, super moves, people and wild mobs.</summary>
    public partial class WorldPlayTests
    {
        int nextId = 5000;

        int PlaceBuilt(Structure type, Vector3 place, bool built = true)
        {
            world.Structures.Add(new Placed { Id = ++nextId, Type = type, Position = place, Built = built, Health = Constructions.Info(type).Health });
            return nextId;
        }

        static HarvestNode NodeOf(NodeKind kind) => Places.Instance.nodes.Where(n => n.kind == kind && !n.Felled).OrderBy(n => n.transform.position.magnitude).First();

        IEnumerator StandBefore(Component target, float distance)
        {
            player.TeleportTo(Relief.At(target.transform.position + Vector3.back * distance) + Vector3.up * 0.05f);
            yield return new WaitForSeconds(0.15f);
            Desktop.Cursor = new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;
            view.transform.LookAt(target.transform.position + Vector3.up * 0.9f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TreesAndRocksAreGathered([Values(NodeKind.Pine, NodeKind.Birch, NodeKind.DeadTree, NodeKind.Boulder, NodeKind.Coal, NodeKind.Ore, NodeKind.Crystal)] NodeKind kind)
        {
            HarvestNode node = NodeOf(kind);
            Give(node.Info.Tree ? ItemKind.Hatchet : ItemKind.Pickaxe, Mathf.Max(1, node.Info.Tier));
            yield return Take(node.Info.Tree ? ItemKind.Hatchet : ItemKind.Pickaxe);
            int before = Enumerable.Range(0, Bundle.Kinds).Sum(i => world.Stock[i]);
            int blows = 0;
            for (; blows < 12 && !node.Felled; blows++)
            {
                yield return StandBefore(node, 1.5f);
                Desktop.Use(true); // a usual click
                Desktop.Use(false);
                yield return null;
                while (Desktop.IsSwinging) yield return null;
                yield return null;
            }
            Assert.IsTrue(node.Felled, $"{kind} must fall: share {node.Share}, node {node.transform.position}, player {player.HeadPosition}, problem {node.Problem(node.Info.Tree ? ItemKind.Hatchet : ItemKind.Pickaxe)}");
            Debug.Log($"GATHERED {kind} in {blows}");
            Assert.Greater(blows, 1);
            Assert.Greater(Enumerable.Range(0, Bundle.Kinds).Sum(i => world.Stock[i]), before);
            yield return new WaitForSeconds(2f);
            Assert.IsFalse(node.whole.activeSelf);
        }

        [UnityTest]
        public IEnumerator PlantsArePickedByHand([Values(NodeKind.Bush, NodeKind.Mushroom, NodeKind.Herb)] NodeKind kind)
        {
            HarvestNode node = NodeOf(kind);
            int before = world.Count(Resource.Food) + world.Count(Resource.Herb);
            yield return StandBefore(node, 1.4f);
            yield return Click(node);
            Assert.IsTrue(node.Felled, $"{kind} at {node.transform.position}, player {player.HeadPosition}");
            Assert.Greater(world.Count(Resource.Food) + world.Count(Resource.Herb), before);
        }

        [UnityTest]
        public IEnumerator DummyTargetBooksAndLessonsTeach()
        {
            int Xp(Skill skill) => PlayerPrefs.GetInt(Prefix + skill);
            StructureView Built(Structure type, float x)
            {
                int id = PlaceBuilt(type, Relief.At(new Vector3(x, 0f, -36f)));
                return StructureSet.Instance.Views.FirstOrDefault(v => v.Data.Id == id);
            }
            yield return Take(ItemKind.Sword);
            Built(Structure.Dummy, 6f);
            yield return null;
            yield return null;
            StructureView dummy = StructureSet.Instance.Views.First(v => v.Data.Type == Structure.Dummy);
            yield return StandBefore(dummy, 1.3f);
            int combat = Xp(Skill.Combat);
            yield return Strike(Guild.Swing.Overhead);
            Assert.Greater(Xp(Skill.Combat), combat, "the dummy teaches combat");

            Built(Structure.Target, 12f);
            Built(Structure.Library, 18f);
            yield return null;
            yield return null;
            Transform target = StructureSet.Instance.Views.First(v => v.Data.Type == Structure.Target).transform;
            int archery = Xp(Skill.Archery);
            Assert.AreEqual(4, Training.Shot(target, target.position + Vector3.up * Training.TargetHeight, false), "the middle is worth most");
            Assert.AreEqual(1, Training.Shot(target, target.position + Vector3.up * (Training.TargetHeight + 0.5f), false));
            Assert.AreEqual(archery + 5, Xp(Skill.Archery));

            StructureView shelf = StructureSet.Instance.Views.First(v => v.Data.Type == Structure.Library);
            int magic = Xp(Skill.Magic);
            Menus.OpenStructure(shelf.Data.Id);
            yield return null;
            Press("Читать: Магия");
            Assert.Greater(Xp(Skill.Magic), magic, "books teach");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Panel.Instance.Current.Buttons.Any(b => b.Text.StartsWith("Магия: через")), "a book is read once in a while");
            Panel.Close();

            VillagerNpc npc = VillagerNpc.Find(world.Villagers[0].Id);
            Awaken(npc.Id, Job.Archer);
            yield return null;
            archery = Xp(Skill.Archery);
            Menus.OpenVillager(npc);
            yield return null;
            Press("Поучиться");
            Assert.Greater(Xp(Skill.Archery), archery, "an archer teaches shooting");
            Panel.Close();
        }

        [UnityTest]
        public IEnumerator WrongToolDoesNothing()
        {
            yield return Take(ItemKind.Sword);
            HarvestNode node = NodeOf(NodeKind.Ore);
            yield return StandBefore(node, 1.4f);
            yield return Strike(Guild.Swing.Overhead);
            Assert.AreEqual(1f, node.Share);
            Assert.AreEqual("Нужна кирка", node.Problem(ItemKind.Sword));
            Assert.AreEqual("Кирка слаба, нужна железная", NodeOf(NodeKind.Crystal).Problem(ItemKind.Pickaxe));
        }

        [UnityTest]
        public IEnumerator EverySuperMoveHurts([Values(ItemKind.Sword, ItemKind.Axe, ItemKind.Spear, ItemKind.Dagger, ItemKind.Shield, ItemKind.Hammer, ItemKind.Pickaxe, ItemKind.Hatchet,
            ItemKind.Greatsword, ItemKind.Mace, ItemKind.Scythe, ItemKind.Katana, ItemKind.Glaive, ItemKind.Claws, ItemKind.Bow, ItemKind.Crossbow)] ItemKind kind)
        {
            yield return Take(kind);
            bool near = kind is ItemKind.Hammer or ItemKind.Pickaxe or ItemKind.Hatchet or ItemKind.Scythe or ItemKind.Claws;
            player.TeleportTo(new Vector3(0f, 0f, 9f));
            yield return new WaitForSeconds(0.2f);
            Enemy mob = Target(near ? 3f : 6f);
            yield return LookAt(mob);
            Supers.Last = ItemKind.None;
            player.AddEnergy(100f);
            float energy = player.Energy, mark = mob.Health;
            Desktop.Use(true);
            yield return LookAt(mob, kind == ItemKind.Bow ? 2.4f : 2f);
            Assert.AreEqual(1f, Desktop.Charge, 0.01f, "must be charged");
            Desktop.Use(false);
            yield return Until(() => Supers.Last == kind, 1.5f, "super move must start");
            Assert.Less(player.Energy, energy);
            yield return Until(() => mob == null || mob.Health < mark - 1f, 4f, $"{kind} must hurt");
            yield return new WaitForSeconds(2.5f);
        }

        [UnityTest]
        public IEnumerator SwordWaveFliesFarAndUsualBlowDoesNot()
        {
            yield return Take(ItemKind.Sword);
            player.TeleportTo(new Vector3(0f, 0f, 2f));
            yield return new WaitForSeconds(0.2f);
            Enemy mob = Target(10f);
            yield return LookAt(mob);
            yield return Strike(Guild.Swing.Left);
            Assert.AreEqual(mob.MaxHealth, mob.Health);
            player.AddEnergy(100f);
            Desktop.Use(true);
            yield return LookAt(mob, 1.4f);
            Desktop.Use(false);
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "the wave must fly ten metres");
        }

        [UnityTest]
        public IEnumerator CrossbowShootsStraight()
        {
            yield return Take(ItemKind.Crossbow);
            player.TeleportTo(new Vector3(0f, 0f, 2f));
            yield return new WaitForSeconds(0.2f);
            Enemy mob = Target(12f);
            yield return LookAt(mob);
            Desktop.Use(true);
            yield return null;
            Desktop.Use(false);
            yield return Until(() => mob.Health < mob.MaxHealth, 2f, "bolt must hit");
        }

        [UnityTest]
        public IEnumerator EveryStructureIsPlacedAndBuilt()
        {
            Rich();
            yield return Take(ItemKind.Hammer);
            string failed = "";
            for (int i = 0; i < Constructions.Count; i++)
            {
                var type = (Structure)i;
                player.TeleportTo(new Vector3(0f, 0f, -34f));
                view.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
                yield return new WaitForSeconds(0.1f);
                Menus.OpenBuild();
                Press(Constructions.Info(type).Title);
                Press("Поставить");
                yield return null;
                Assert.IsTrue(Placement.Active && Placement.Instance.Fits, $"{type} must fit on the road");
                int before = world.Structures.Count;
                Placement.Instance.Confirm();
                Placement.Instance.Cancel();
                yield return null;
                yield return null;
                Assert.AreEqual(before + 1, world.Structures.Count);
                Placed placed = world.Structures[before];
                StructureView made = StructureSet.Instance.Views.First(v => v.Data.Id == placed.Id);
                Assert.IsFalse(Placement.Free(type, placed.Position, placed.Yaw), "the place is taken now");
                for (int blow = 0; blow < 14 && !made.Data.Built; blow++)
                {
                    player.TeleportTo(Victims.Flat(placed.Position) + Vector3.back * (made.Girth + 0.8f));
                    yield return new WaitForSeconds(0.1f);
                    view.transform.LookAt(made.GetComponent<Collider>().bounds.center);
                    yield return null;
                    yield return Strike(Guild.Swing.Overhead);
                }
                if (!made.Data.Built) failed += type + " ";
                world.RemoveStructureRpc(placed.Id);
                yield return null;
            }
            Assert.IsEmpty(failed, "not built with the hammer");
        }

        [UnityTest]
        public IEnumerator SmelterAndBenchWork()
        {
            for (int i = 0; i < Bundle.Kinds; i++) world.Stock[i] = 0;
            world.Stock[(int)Resource.Wood] = 10;
            world.Stock[(int)Resource.Ore] = 4;
            world.Stock[(int)Resource.Coal] = 4;
            int bench = PlaceBuilt(Structure.Bench, new Vector3(0f, 0f, -30f)), smelter = PlaceBuilt(Structure.Smelter, new Vector3(4f, 0f, -30f));
            yield return null;
            Menus.OpenStructure(bench);
            Press("Доски");
            Menus.OpenStructure(smelter);
            Press("Железо");
            Press("Железо");
            Panel.Close();
            Time.timeScale = 8f;
            yield return Until(() => world.Count(Resource.Plank) == 2 && world.Count(Resource.Iron) == 2, 40f, "planks and iron must be made");
            Assert.AreEqual(0, world.Count(Resource.Ore));
        }

        [UnityTest]
        public IEnumerator VillagerGathersAlone([Values(Work.Woodcutter, Work.Miner, Work.Forager)] Work work)
        {
            for (int i = 0; i < Bundle.Kinds; i++) world.Stock[i] = 0;
            int id = world.Villagers[0].Id;
            world.WorkRpc(id, work);
            player.TeleportTo(Places.Instance.home.position);
            Time.timeScale = 10f;
            bool Got() => work switch
            {
                Work.Woodcutter => world.Count(Resource.Wood) >= 3,
                Work.Miner => world.Count(Resource.Stone) + world.Count(Resource.Ore) + world.Count(Resource.Coal) >= 4,
                _ => world.Count(Resource.Food) + world.Count(Resource.Herb) >= 2,
            };
            float began = Time.time;
            yield return Until(Got, 200f, $"{work} must bring something, now at {VillagerNpc.Find(id).transform.position}");
            Debug.Log($"GATHERER {work}: {Time.time - began:F0} s");
        }

        [UnityTest]
        public IEnumerator BuilderFinishesBlueprints()
        {
            int id = world.Villagers[0].Id;
            world.WorkRpc(id, Work.Builder);
            int tent = PlaceBuilt(Structure.Tent, new Vector3(6f, 0f, -30f), false);
            int capacity = world.Capacity;
            SetPlot(2, Building.Farm, 0);
            Plot plot = world.Plots[2];
            plot.UnderWork = true;
            world.Plots[2] = plot;
            Time.timeScale = 10f;
            yield return Until(() => world.TryGetStructure(tent, out Placed p) && p.Built, 150f, "builder must finish the tent");
            Assert.AreEqual(capacity + 1, world.Capacity);
            yield return Until(() => world.PlotAt(2).Level == 1, 150f, "builder must finish the farm");
        }

        [UnityTest]
        public IEnumerator OrderToWorkAtPlace()
        {
            HarvestNode node = Places.Instance.nodes.Where(n => n.kind == NodeKind.Ore).OrderBy(n => Vector3.Distance(n.transform.position, new Vector3(50f, 0f, 0f))).First();
            int id = world.Villagers[0].Id;
            string name = world.Villagers[0].Name;
            Menus.OpenNode(node);
            Press(name);
            Assert.AreEqual(Work.Miner, world.Villagers[0].Work);
            Time.timeScale = 10f;
            yield return Until(() => Vector3.Distance(VillagerNpc.Find(id).transform.position, node.transform.position) < 18f, 60f, "must walk to the place");
        }

        [UnityTest]
        public IEnumerator GuestIsInvited()
        {
            int count = world.Villagers.Count, id = world.CallGuest();
            yield return null;
            VillagerNpc guest = VillagerNpc.Find(id);
            Time.timeScale = 10f;
            yield return Until(() => Vector3.Distance(guest.transform.position, Places.Instance.guestSpot.position) < 3f, 60f, "guest must come to the gate");
            Time.timeScale = 1f;
            world.Stock[(int)Resource.Food] = 50;
            Menus.OpenVillager(guest);
            Press("Позвать");
            world.TryGet(id, out Villager v);
            Assert.AreEqual(VillagerState.Home, v.State);
            Assert.AreEqual(count + 1, world.Villagers.Count);
        }

        [UnityTest]
        public IEnumerator EveryCampIsCleared()
        {
            Assert.AreEqual(7, Places.Instance.camps.Length);
            for (int i = 0; i < 3; i++) PlaceBuilt(Structure.Tent, new Vector3(-6f + i * 6f, 0f, -30f));
            foreach (Camp camp in Places.Instance.camps)
            {
                int people = world.Villagers.Count, crystals = world.Count(Resource.Crystal);
                player.TeleportTo(camp.transform.position + (Victims.Flat(-camp.transform.position)).normalized * 22f);
                yield return Until(() => Enemy.All.Count(e => e.Lair != null && Vector3.Distance(e.Lair.Value, camp.transform.position) < 0.5f) == camp.guards.Length, 4f, $"{camp.title}: guards must stand");
                camp.Touch();
                yield return null;
                Assert.IsFalse(world.CampOpened(camp.index), "guards protect it");
                KillAll();
                yield return new WaitForSeconds(0.5f);
                KillAll();
                yield return new WaitForSeconds(0.5f);
                player.TeleportTo(camp.transform.position + Victims.Flat(-camp.transform.position).normalized * 2.4f);
                yield return new WaitForSeconds(0.2f);
                yield return Click(camp);
                Assert.IsTrue(world.CampOpened(camp.index), camp.title);
                if (camp.treasure) Assert.Greater(world.Count(Resource.Crystal), crystals);
                else Assert.AreEqual(people + 1, world.Villagers.Count);
            }
        }

        [UnityTest]
        public IEnumerator WildPacksAppearAndForget()
        {
            WildZone[] zones = Places.Instance.zones;
            var seen = new bool[zones.Length];
            bool Seen(int index)
            {
                for (int i = 0; i < zones.Length; i++)
                    seen[i] |= Enemy.All.Count(e => e.Lair != null && Vector3.Distance(e.Lair.Value, zones[i].transform.position) < 0.5f) == zones[i].kinds.Length;
                return seen[index];
            }
            for (int i = 0; i < zones.Length; i++)
            {
                int index = i;
                player.TeleportTo(zones[i].transform.position + Victims.Flat(-zones[i].transform.position).normalized * 25f);
                yield return Until(() => Seen(index), 4f, $"pack at {zones[i].transform.position}");
                KillAll();
                yield return new WaitForSeconds(0.3f);
            }
            player.TeleportTo(Places.Instance.home.position);
            yield return Until(() => Enemy.All.All(e => e.Lair == null || e.Lair.Value.magnitude < 75f), 5f, "distant packs must be forgotten");
        }

        [UnityTest]
        public IEnumerator SlimeSplitsAndDeerRuns()
        {
            player.TeleportTo(new Vector3(-12f, 0f, 14f));
            yield return new WaitForSeconds(0.2f);
            Enemy slime = world.SpawnEnemy(EnemyKind.Slime, Rank.E, Ahead(5f), false);
            yield return null;
            slime.Damage(10000f);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(2, Enemy.All.Count(e => e.Kind == EnemyKind.Slimelet));
            KillAll();
            player.TeleportTo(new Vector3(0f, 0f, -40f));
            Enemy deer = world.SpawnEnemy(EnemyKind.Deer, Rank.E, new Vector3(0f, 0f, -35f), false, Elite.None, new Vector3(0f, 0f, -35f));
            yield return new WaitForSeconds(2.5f);
            Assert.Greater(Victims.Flat(deer.transform.position - player.HeadPosition).magnitude, 8f, "deer must run away");
        }

        [UnityTest]
        public IEnumerator EveryPlaceOfTheLandIsReachable()
        {
            Places map = Places.Instance;
            var path = new NavMeshPath();
            string lost = "";
            foreach (Transform spot in map.camps.Select(c => c.spots[0]).Concat(map.zones.Select(z => z.transform)).Concat(map.watchSpots).Append(map.guestRoad).Append(map.guestSpot))
            {
                if (!NavMesh.SamplePosition(spot.position, out NavMeshHit floor, 2f, -1) || !NavMesh.CalculatePath(map.home.position, floor.position, -1, path) || path.status != NavMeshPathStatus.PathComplete) lost += $"{spot.name} {spot.position}\n";
            }
            Assert.IsEmpty(lost);
            Assert.Greater(map.nodes.Length, 400);
            for (int i = 0; i < map.nodes.Length; i++) Assert.AreEqual(i, map.nodes[i].index);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LandIsSaved()
        {
            int id = PlaceBuilt(Structure.Smelter, new Vector3(5f, 0f, -30f));
            Give(ItemKind.Pickaxe, 3);
            world.Goal.Value = 7;
            yield return Close();
            yield return Open();
            Assert.IsTrue(world.TryGetStructure(id, out Placed placed) && placed.Built);
            Assert.AreEqual(new Vector3(5f, 0f, -30f), placed.Position);
            Assert.AreEqual((3, 7), (world.Tier(ItemKind.Pickaxe), world.Goal.Value));
            yield return null;
            Assert.IsTrue(StructureSet.Instance.Views.Any(v => v.Data.Id == id));
        }

        [UnityTest]
        public IEnumerator EveryThingHitsCentreOfScreen([Values(ItemKind.Sword, ItemKind.Crossbow, ItemKind.Wand)] ItemKind kind)
        {
            yield return Take(kind);
            player.TeleportTo(new Vector3(0f, 0f, 2f));
            yield return new WaitForSeconds(0.2f);
            foreach (float side in new[] { -3f, 0f, 3f })
            {
                Enemy mob = world.SpawnEnemy(EnemyKind.Goblin, Rank.S, new Vector3(side, 0f, 11f), false);
                mob.Stun(60f);
                yield return LookAt(mob);
                player.AddEnergy(100f);
                player.RestoreMana();
                if (kind == ItemKind.Wand) Object.FindAnyObjectByType<Wand>().Cast(Rune.Triangle);
                else
                {
                    Desktop.Use(true);
                    yield return LookAt(mob, kind == ItemKind.Sword ? 1.4f : 0.1f);
                    Desktop.Use(false);
                }
                yield return Until(() => mob == null || mob.Health < mob.MaxHealth, 2f, $"{kind} must hit the centre, mob at {side}");
                KillAll();
                yield return new WaitForSeconds(1.6f);
            }
        }
    }
}
