using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Guild
{
    /// <summary>The land around the settlement: trees and rocks, wild packs, camps, raids at night, wanderers.</summary>
    public partial class World
    {
        const float SpawnFrom = 20f, SpawnTo = 46f, ForgetRange = 70f, PackPause = 240f, CampPause = 900f;
        const float FirstGuest = 240f, GuestPause = 420f, GuestPauseWithBeacon = 170f;
        const int WildLimit = 16;


        public readonly NetworkVariable<int> Camps = new(); // bits of opened ones
        public NetworkList<uint> Felled;                    // bits of gathered nodes

        readonly Dictionary<int, float> nodeHealth = new Dictionary<int, float>(), regrow = new Dictionary<int, float>();
        readonly List<int> grown = new List<int>();
        readonly List<Enemy> raiders = new List<Enemy>();
        List<Enemy>[] packs, guards;
        float[] packReady, campReady;
        float wildTick, guestAt;
        bool raidedTonight;

        void StartNature()
        {
            Places map = Places.Instance;
            for (int i = 0; i < map.nodes.Length; i += 32) Felled.Add(0u);
            packs = Lists(map.zones.Length);
            guards = Lists(map.camps.Length);
            packReady = new float[packs.Length];
            campReady = new float[guards.Length];
            guestAt = Time.time + FirstGuest;

            static List<Enemy>[] Lists(int count)
            {
                var made = new List<Enemy>[count];
                for (int i = 0; i < count; i++) made[i] = new List<Enemy>();
                return made;
            }
        }

        void UpdateNature()
        {
            if (Time.time < wildTick) return;
            wildTick = Time.time + 1f;
            Regrow();
            for (int i = 0; i < packs.Length; i++) UpdatePack(i);
            for (int i = 0; i < guards.Length; i++) UpdateCamp(i);
            CheckGoal();
            UpdateRaiders();
            if (Founded.Value) UpdateGuests();
        }

        // ---------- trees and rocks ----------

        public bool IsFelled(int node) => node >> 5 < Felled.Count && (Felled[node >> 5] & (1u << (node & 31))) != 0;

        void SetFelled(int node, bool felled)
        {
            uint bit = 1u << (node & 31);
            Felled[node >> 5] = felled ? Felled[node >> 5] | bit : Felled[node >> 5] & ~bit;
        }

        [Rpc(SendTo.Server)]
        public void HarvestRpc(int node, float damage, Vector3 from)
        {
            if (node < 0 || node >= Places.Instance.nodes.Length || !Harvest(node, damage, from)) return;
            Bundle loot = LootOf(node);
            Add(loot);
            LootRpc(node, loot[FirstKind(loot)], (byte)FirstKind(loot));
            Deed deed = Places.Instance.nodes[node].Info.Tree ? Deed.Chop : Places.Instance.nodes[node].Info.Rock ? Deed.Mine : Deed.Pick;
            Progress(deed, (int)Places.Instance.nodes[node].kind);
        }

        static int FirstKind(Bundle bundle)
        {
            int best = 0;
            for (int i = 1; i < Bundle.Kinds; i++) if (bundle[i] > bundle[best]) best = i;
            return best;
        }

        /// <summary>One blow at a tree or a rock. Host only.</summary>
        /// <returns>True when it is gathered.</returns>
        public bool Harvest(int node, float damage, Vector3 from)
        {
            if (IsFelled(node) || damage <= 0f) return false;
            NodeInfo info = Places.Instance.nodes[node].Info;
            float left = (nodeHealth.TryGetValue(node, out float health) ? health : info.Health) - damage;
            nodeHealth[node] = left;
            NodeHitRpc(node, Mathf.Max(0f, left / info.Health), from);
            if (left > 0f) return false;
            nodeHealth.Remove(node);
            SetFelled(node, true);
            regrow[node] = Time.time + info.Respawn;
            return true;
        }

        /// <summary>Sawmills and mines make every tree and vein give more.</summary>
        public Bundle LootOf(int node)
        {
            NodeInfo info = Places.Instance.nodes[node].Info;
            int level = info.Tree ? LevelOf(Building.Sawmill) : info.Rock ? LevelOf(Building.Mine) : 0;
            return info.Loot * (1f + 0.2f * level);
        }

        /// <summary>A villager brought a full bag. Host only.</summary>
        public void Deliver(int villager, Bundle load, Vector3 place)
        {
            Add(load);
            int kind = FirstKind(load);
            DepositRpc(place + Vector3.up * 0.8f, load[kind], (byte)kind);
            Change(villager, x => Rules.AddXp(x, 2, Roll));
        }

        [Rpc(SendTo.ClientsAndHost)]
        void NodeHitRpc(int node, float share, Vector3 from)
        {
            HarvestNode target = Places.Instance.nodes[node];
            target.Hit(share);
            if (share <= 0f) target.SetFelled(true, from);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void LootRpc(int node, int amount, byte kind) => ShowLoot(Places.Instance.nodes[node].transform.position + Vector3.up * 1.4f, amount, kind);

        static void ShowLoot(Vector3 place, int amount, int kind) =>
            Fx.Number(place, $"+{amount} {Bundle.Name((Resource)kind)}", new Color(0.7f, 1f, 0.6f), 1.1f);

        [Rpc(SendTo.ClientsAndHost)]
        public void DepositRpc(Vector3 place, int amount, byte kind) => ShowLoot(place, amount, kind);

        void Regrow()
        {
            grown.Clear();
            foreach ((int node, float time) in regrow)
                if (Time.time >= time && !NearPlayer(Places.Instance.nodes[node].transform.position, 9f)) grown.Add(node);
            foreach (int node in grown)
            {
                regrow.Remove(node);
                SetFelled(node, false);
            }
        }

        // ---------- wild mobs ----------

        static bool NearPlayer(Vector3 place, float range)
        {
            foreach (NetworkPlayer player in NetworkPlayer.All)
                if (!player.InDungeon && Victims.Flat(player.Chest - place).magnitude < range) return true;
            return false;
        }

        /// <summary>The wilderness grows stronger together with the settlement.</summary>
        Rank WildRank(int danger) => (Rank)Mathf.Clamp(closed / 5 + danger, 0, (int)Rank.S);

        int WildCount()
        {
            int count = raiders.Count;
            foreach (List<Enemy> pack in packs) count += pack.Count;
            foreach (List<Enemy> band in guards) count += band.Count;
            return count;
        }

        Enemy SpawnWild(EnemyKind kind, Rank rank, Vector3 place, Vector3 lair)
        {
            if (!NavMesh.SamplePosition(place, out NavMeshHit spot, 6f, NavMesh.AllAreas)) return null;
            return SpawnEnemy(kind, rank, spot.position, false, Bestiary.RollElite(rank, () => Roll() * 1.6f), lair);
        }

        static void Forget(List<Enemy> mobs)
        {
            foreach (Enemy mob in mobs) if (mob != null && mob.IsSpawned && !mob.IsDead) mob.NetworkObject.Despawn();
            mobs.Clear();
        }

        void UpdatePack(int index)
        {
            WildZone zone = Places.Instance.zones[index];
            List<Enemy> pack = packs[index];
            bool had = pack.Count > 0;
            pack.RemoveAll(m => m == null || m.IsDead);
            Vector3 center = zone.transform.position;
            if (had && pack.Count == 0) packReady[index] = Time.time + PackPause * (Daylight.IsNight ? 0.4f : 1f);
            if (pack.Count > 0)
            {
                if (!NearPlayer(center, ForgetRange)) Forget(pack);
                return;
            }
            if (Time.time < packReady[index] || WildCount() + zone.kinds.Length > WildLimit || !NearPlayer(center, SpawnTo) || NearPlayer(center, SpawnFrom)) return;
            foreach (EnemyKind kind in zone.kinds) Join(pack, kind, WildRank(zone.danger), center, 5f);
        }

        void Join(List<Enemy> mobs, EnemyKind kind, Rank rank, Vector3 center, float spread)
        {
            Vector2 side = Random.insideUnitCircle * spread;
            Enemy mob = SpawnWild(kind, rank, center + new Vector3(side.x, 0f, side.y), center);
            if (mob != null) mobs.Add(mob);
        }

        /// <summary>Small slimes of a killed big one, helpers of a wild shaman.</summary>
        public void CallWild(EnemyKind kind, Vector3 place, Enemy parent)
        {
            Enemy mob = SpawnWild(kind, parent.Rank, place, parent.Lair ?? place);
            if (mob == null) return;
            foreach (List<Enemy> band in guards)
                if (band.Contains(parent))
                {
                    band.Add(mob);
                    return;
                }
            raiders.Add(mob);
        }

        // ---------- camps ----------

        public bool CampOpened(int index) => (Camps.Value & (1 << index)) != 0;

        void UpdateCamp(int index)
        {
            Camp camp = Places.Instance.camps[index];
            List<Enemy> band = guards[index];
            band.RemoveAll(m => m == null || m.IsDead);
            bool opened = CampOpened(index);
            if (opened && Time.time > campReady[index] && !NearPlayer(camp.transform.position, ForgetRange))
            {
                Camps.Value &= ~(1 << index); // new prisoners, new guards
                campReady[index] = 0f;
                return;
            }
            if (band.Count > 0)
            {
                if (!NearPlayer(camp.transform.position, ForgetRange)) Forget(band);
                return;
            }
            // Beaten guards do not come back until the cage is opened and forgotten.
            if (opened || campReady[index] < 0f || !NearPlayer(camp.transform.position, SpawnTo)) return;
            campReady[index] = -1f;
            for (int i = 0; i < camp.guards.Length; i++)
            {
                Enemy mob = SpawnWild(camp.guards[i], WildRank(camp.danger), camp.spots[i % camp.spots.Length].position, camp.transform.position);
                if (mob != null) band.Add(mob);
            }
        }

        [Rpc(SendTo.Server)]
        public void OpenCampRpc(int index)
        {
            if (index < 0 || index >= guards.Length || CampOpened(index)) return;
            Camp camp = Places.Instance.camps[index];
            guards[index].RemoveAll(m => m == null || m.IsDead);
            if (guards[index].Count > 0)
            {
                Say($"Сначала перебей стражу: осталось {guards[index].Count}");
                return;
            }
            if (!camp.treasure && !Founded.Value)
            {
                Say("Пленнику некуда идти: сначала разбуди сердце крепости");
                return;
            }
            if (!camp.treasure && Villagers.Count >= Capacity)
            {
                Say("В поселении нет места. Построй дом или палатку и вернись");
                return;
            }
            Camps.Value |= 1 << index;
            campReady[index] = Time.time + CampPause;
            if (camp.treasure)
            {
                Bundle loot = new Bundle(essence: 25, crystal: 4, iron: 8, steel: 4) * (1f + 0.25f * (int)WildRank(0));
                Add(loot);
                Say($"{camp.title}: {loot}");
                Progress(Deed.Lair);
            }
            else
            {
                // Prisoners are tougher people than those who come by themselves.
                int id = AddVillager(camp.transform.position + Vector3.back * 1.5f, Roll() < 0.5f);
                TryGet(id, out Villager v);
                Add(new Bundle(ore: 8, food: 6, hide: 2));
                Say($"{v.Name} на свободе и идёт в поселение!");
                Cheer(id, 20, 20);
                Progress(Deed.Free);
            }
            Save();
        }

        // ---------- night raids ----------

        void UpdateRaiders()
        {
            raiders.RemoveAll(m => m == null || m.IsDead);
            if (!Daylight.IsNight)
            {
                raidedTonight = false;
                return;
            }
            if (raidedTonight || !Founded.Value || Portal.Value == PortalState.Breach || NetworkPlayer.InRaid() != null || Daylight.Now < 0.78f) return;
            raidedTonight = true;
            if (Roll() < 0.35f) return;
            var road = Places.Instance.guestRoad.position;
            if (LitNear(Places.Instance.guestSpot.position, 12f) && Roll() < 0.6f) return; // torches at the gate
            EnemyKind[] kinds = Roll() < 0.5f ? new[] { EnemyKind.Wolf, EnemyKind.Wolf, EnemyKind.Wolf } : new[] { EnemyKind.Bandit, EnemyKind.Bandit, EnemyKind.Marksman };
            foreach (EnemyKind kind in kinds)
            {
                Vector2 side = Random.insideUnitCircle * 4f;
                // Their lair is the heart of the settlement, so they come to it.
                Enemy mob = SpawnWild(kind, WildRank(0), road + new Vector3(side.x, 0f, side.y), Places.Instance.shelter.position);
                if (mob != null) raiders.Add(mob);
            }
            Say("Ночной налёт! Враги идут с южной дороги");
            SoundRpc(Sound.Howl, Vector3.zero);
        }

        // ---------- wanderers ----------

        void UpdateGuests()
        {
            foreach (Villager v in Copy())
            {
                if (v.State != VillagerState.Guest) continue;
                Change(v.Id, x =>
                {
                    x.Timer -= 1f;
                    return x;
                });
                if (v.Timer > 0f) return;
                Say($"{v.Name} уходит: никто не позвал");
                RemoveVillager(v.Id);
                return;
            }
            if (Time.time < guestAt || Daylight.IsNight || Portal.Value == PortalState.Breach) return;
            guestAt = Time.time + (CountOf(Structure.Beacon) > 0 ? GuestPauseWithBeacon : GuestPause);
            if (Villagers.Count < Capacity) CallGuest();
        }

        public int CallGuest()
        {
            int id = AddVillager(Places.Instance.guestRoad.position, Roll() < 0.2f, true);
            TryGet(id, out Villager v);
            Say($"У южных ворот странник: {v.Name}. Поговори, пока не ушёл");
            SoundRpc(Sound.Order, Places.Instance.guestSpot.position);
            return id;
        }

        [Rpc(SendTo.Server)]
        public void InviteRpc(int id)
        {
            if (!TryGet(id, out Villager v) || v.State != VillagerState.Guest) return;
            if (!Pay(new Bundle(food: Rules.InviteCost))) return;
            SetState(id, VillagerState.Home);
            Cheer(id, 10, 5);
            Say($"{v.Name} остаётся в поселении");
            SoundRpc(Sound.Built, Places.Instance.guestSpot.position);
            Progress(Deed.Invite);
            Save();
        }
    }
}
