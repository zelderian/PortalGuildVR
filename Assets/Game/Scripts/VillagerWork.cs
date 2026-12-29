using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Work done by hands: cutting trees, breaking rocks, picking plants and carrying it all home, building,
    /// standing guard. Also guests, sleep and small talk. Everything here runs on the host.
    /// </summary>
    public partial class VillagerNpc
    {
        const float SwingPause = 1.2f, Strength = 13f, WorkRange = 60f, PlaceRange = 16f, FollowDistance = 3f;

        int node = -1, guardSpot;
        Bundle carried;
        bool loaded;
        float swingAt, searchAt, chatAt, builderPower, speechUntil;
        string speech = "";

        /// <summary>Where the player told to work. Null means anywhere.</summary>
        public Vector3? WorkPlace { get; set; }

        static bool HandWork(Work work) => work is Work.Woodcutter or Work.Miner or Work.Forager or Work.Builder or Work.Smelter;

        void DropWork()
        {
            node = -1;
            loaded = false;
            Set(Mode.Loaded, false);
        }

        /// <returns>False when there is nothing to do.</returns>
        bool Toil(World world, Villager v)
        {
            agent.speed = loaded ? 2.5f : 3f;
            if (loaded) return Carry(world, v);
            return v.Work switch
            {
                Work.Builder => Build(world, v),
                Work.Smelter => Stoke(),
                _ => Gather(world, v),
            };
        }

        // ---------- gathering ----------

        bool Gather(World world, Villager v)
        {
            if (node >= 0 && (world.IsFelled(node) || Nodes.Info(Places.Instance.nodes[node].kind).Work != v.Work)) node = -1;
            if (node < 0)
            {
                Set(Mode.Working, false);
                if (Time.time < searchAt) return false;
                searchAt = Time.time + 2f;
                node = Choose(world, v.Work);
                if (node < 0) return false;
            }
            HarvestNode target = Places.Instance.nodes[node];
            if (!Go(target.transform.position, target.Info.Girth + 1.1f))
            {
                Set(Mode.Working, false);
                // Somebody built a wall around it, or the way is closed.
                if (!agent.pathPending && agent.hasPath && agent.remainingDistance < 0.3f) node = -1;
                return true;
            }
            agent.ResetPath();
            Face(target.transform.position, 300f);
            Set(Mode.Working, true);
            if (Time.time < swingAt) return true;
            swingAt = Time.time + SwingPause;
            float rate = Rules.WorkRate(v) * (0.8f + 0.2f * Mathf.Max(1, world.Tier(ItemKind.Pickaxe)));
            if (!world.Harvest(node, Strength * rate, transform.position)) return true;
            carried = world.LootOf(node);
            loaded = true;
            Set(Mode.Loaded, true);
            node = -1;
            return true;
        }

        bool Carry(World world, Villager v)
        {
            Set(Mode.Working, false);
            if (!Go(StructureSet.Instance.DepotFor(transform.position), 2.4f)) return true;
            world.Deliver(id.Value, carried, Chest);
            DropWork();
            return true;
        }

        /// <summary>Closest suitable node nobody works on. Miners look for what the settlement lacks.</summary>
        int Choose(World world, Work work)
        {
            HarvestNode[] nodes = Places.Instance.nodes;
            Vector3 center = WorkPlace ?? Places.Instance.core.position;
            int best = -1;
            float lowest = float.MaxValue;
            for (int i = 0; i < nodes.Length; i++)
            {
                NodeInfo info = nodes[i].Info;
                if (info.Work != work || info.Tier > Mathf.Max(1, world.Tier(ItemKind.Pickaxe)) || world.IsFelled(i)) continue;
                Vector3 place = nodes[i].transform.position;
                float fromCenter = Victims.Flat(place - center).magnitude;
                if (fromCenter > (WorkPlace != null ? PlaceRange : WorkRange)) continue;
                float cost = Victims.Flat(place - transform.position).magnitude + fromCenter * 0.5f;
                if (work == Work.Miner && WorkPlace == null) cost += Mathf.Min(60f, world.Count(Main(info.Loot)) * 0.8f);
                if (cost >= lowest || Everyone.Exists(n => n != this && n.node == i) || Enemy.Nearest(place, 12f) != null) continue;
                lowest = cost;
                best = i;
            }
            return best;
        }

        static Resource Main(Bundle loot)
        {
            int best = 0;
            for (int i = 1; i < Bundle.Kinds; i++) if (loot[i] > loot[best]) best = i;
            return (Resource)best;
        }

        // ---------- building ----------

        bool Build(World world, Villager v)
        {
            Vector3 place = default;
            int plot = -1, structure = -1;
            float nearest = float.MaxValue, reach = 0f;
            for (int i = 0; i < world.Plots.Count; i++)
            {
                if (!world.Plots[i].UnderWork) continue;
                Vector3 site = Places.Instance.Site(i).WorkSpot(id.Value).position;
                float distance = Victims.Flat(site - transform.position).magnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                plot = i;
                place = site;
                reach = 0.9f;
            }
            StructureView view = StructureSet.Instance.Nearest(transform.position, Mathf.Min(nearest, WorkRange), s => !s.Data.Built || s.Data.Health < s.Info.Health);
            if (view != null)
            {
                structure = view.Data.Id;
                place = view.transform.position;
                reach = view.Girth + 1.1f;
            }
            if (view == null && plot < 0) return false;
            if (!Go(place, reach))
            {
                Set(Mode.Working, false);
                return true;
            }
            Face(view != null ? view.transform.position : Places.Instance.Site(plot).Chest, 300f);
            Set(Mode.Working, true);
            if (Time.time < swingAt) return true;
            swingAt = Time.time + SwingPause;
            builderPower += 0.35f * Rules.WorkRate(v);
            world.SoundRpc(Sound.Chop, Chest);
            int hits = Mathf.FloorToInt(builderPower);
            if (hits == 0) return true;
            builderPower -= hits;
            if (view != null) world.BuildStructure(structure, hits);
            else world.Build(plot, hits);
            return true;
        }

        /// <summary>Stands at the smelter or the bench: the work there goes faster.</summary>
        bool Stoke()
        {
            StructureView station = StructureSet.Instance.Nearest(transform.position, WorkRange, s => s.Data.Built && s.Data.Type is Structure.Smelter or Structure.Bench);
            if (station == null) return false;
            bool there = Go(station.transform.position, station.Girth + 1f);
            if (there) Face(station.transform.position, 300f);
            Set(Mode.Working, there);
            return true;
        }

        // ---------- guard, squad, guests, night ----------

        void Patrol()
        {
            Set(Mode.Working, false);
            agent.speed = 1.8f;
            if (WorkPlace != null)
            {
                Go(WorkPlace.Value, 1f);
                return;
            }
            Transform[] spots = Places.Instance.watchSpots;
            if (Go(spots[(guardSpot + id.Value) % spots.Length].position, 1f) && Time.time > wanderAt)
            {
                wanderAt = Time.time + 6f;
                guardSpot++;
            }
        }

        /// <summary>Player outside the settlement, whom the squad accompanies.</summary>
        static NetworkPlayer Wanderer()
        {
            foreach (NetworkPlayer player in NetworkPlayer.All)
                if (player.Targetable && !player.InDungeon && !Places.InSettlement(player.Chest)) return player;
            return null;
        }

        void Follow(NetworkPlayer leader)
        {
            float distance = Victims.Flat(leader.Chest - transform.position).magnitude;
            agent.speed = distance > 7f ? 5.8f : 3.6f;
            SquadOrder order = World.Instance.Order.Value;
            if (order == SquadOrder.Hold)
            {
                Go(World.Instance.OrderPoint.Value + Beside(1.2f));
                return;
            }
            if (order == SquadOrder.Retreat)
            {
                Go(Places.Instance.home.position + Beside(1.5f));
                return;
            }
            if (distance > FollowDistance) agent.SetDestination(leader.Chest + Beside(1.6f));
            else if (agent.hasPath && distance < 2f) agent.ResetPath();
        }

        Vector3 Beside(float radius) => Quaternion.Euler(0f, id.Value * 97f, 0f) * Vector3.forward * radius;

        void WaitAtGate()
        {
            Set(Mode.Working, false);
            agent.speed = 2.4f;
            if (Go(Places.Instance.guestSpot.position + Beside(1f)) && Victims.Nearest(transform.position, 8f) is NetworkPlayer host) Face(host.Chest, 200f);
        }

        void Sleep()
        {
            StructureView fire = StructureSet.Instance.Nearest(homeSpot, 30f, s => s.Data.Built && s.Data.Type == Structure.Campfire);
            Set(Mode.Working, false);
            if (loaded)
            {
                DropWork(); // the day is over, the last bag is counted
                World.Instance.Deliver(id.Value, carried, Chest);
            }
            agent.speed = 2.2f;
            if (fire == null) Go(homeSpot);
            else if (Go(fire.transform.position + Beside(1.7f))) Face(fire.transform.position, 200f);
        }

        // ---------- talk ----------

        void Chat(Villager v)
        {
            if (Time.time < chatAt) return;
            chatAt = Time.time + Random.Range(25f, 70f);
            if (Victims.Nearest(transform.position, 12f) is NetworkPlayer || NearPlayer()) SayRpc(Chatter.Aside(v));
        }

        bool NearPlayer()
        {
            foreach (NetworkPlayer player in NetworkPlayer.All) if (Victims.Flat(player.Chest - transform.position).magnitude < 12f) return true;
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void SayRpc(string line)
        {
            speech = line;
            speechUntil = Time.time + 5f;
        }
    }
}
