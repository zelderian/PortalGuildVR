using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    // New kinds go to the end: the number is stored in the scene.
    public enum NodeKind { Pine, Birch, DeadTree, Boulder, Coal, Ore, Crystal, Bush, Mushroom, Herb, Branch, Pebble, Flax, Copper }

    public class NodeInfo
    {
        public string Title;
        public float Health = 100f, Respawn = 300f, Girth = 0.5f;
        public Bundle Loot;
        public Work Work; // who gathers it
        public int Tier = 1; // the worst tool that works

        public bool Tree => Work == Work.Woodcutter;
        public bool Rock => Work == Work.Miner;
        public bool Plant => Work == Work.Forager; // taken by hand
    }

    public static class Nodes
    {
        static readonly NodeInfo[] Table =
        {
            new() { Title = "Сосна", Loot = new(wood: 6), Work = Work.Woodcutter },
            new() { Title = "Берёза", Health = 80f, Loot = new(wood: 5), Work = Work.Woodcutter },
            new() { Title = "Сухое дерево", Health = 50f, Loot = new(wood: 3, coal: 1), Work = Work.Woodcutter },
            new() { Title = "Валун", Health = 110f, Loot = new(stone: 6), Work = Work.Miner, Girth = 1f },
            new() { Title = "Угольный пласт", Loot = new(stone: 1, coal: 5), Work = Work.Miner, Girth = 1f },
            new() { Title = "Рудная жила", Health = 130f, Loot = new(ore: 6, stone: 2), Work = Work.Miner, Tier = 2, Girth = 1f },
            new() { Title = "Кристалл", Health = 180f, Respawn = 600f, Loot = new(essence: 5, crystal: 1), Work = Work.Miner, Tier = 3, Girth = 0.9f },
            new() { Title = "Ягоды", Health = 1f, Respawn = 240f, Loot = new(food: 3), Work = Work.Forager },
            new() { Title = "Грибы", Health = 1f, Respawn = 240f, Loot = new(food: 2, herb: 1), Work = Work.Forager },
            new() { Title = "Травы", Health = 1f, Respawn = 240f, Loot = new(herb: 2), Work = Work.Forager },
            new() { Title = "Ветки", Health = 1f, Respawn = 200f, Loot = new(wood: 2), Work = Work.Forager },
            new() { Title = "Камни", Health = 1f, Respawn = 200f, Loot = new(stone: 2), Work = Work.Forager },
            new() { Title = "Лён", Health = 1f, Respawn = 200f, Loot = new(fiber: 3), Work = Work.Forager },
            new() { Title = "Медная жила", Health = 110f, Loot = new(stone: 1, copper: 5), Work = Work.Miner, Girth = 1f },
        };

        public static NodeInfo Info(NodeKind kind) => Table[(int)kind];
    }

    /// <summary>A tree, a rock or a plant. The host keeps its health; here are the looks and the player's blows.</summary>
    public class HarvestNode : MonoBehaviour, IHittable, ITouchable
    {
        public int index;
        public NodeKind kind;
        public GameObject whole; // disappears when gathered
        public GameObject stump; // only for trees
        public Collider body;

        static float hintAt;
        Coroutine motion;
        Quaternion rest;

        public NodeInfo Info => Nodes.Info(kind);
        public bool Felled { get; private set; }

        /// <summary>Health left, for the bar on the screen.</summary>
        public float Share { get; private set; } = 1f;

        void Awake()
        {
            rest = whole.transform.localRotation;
            var touch = GetComponent<XRSimpleInteractable>();
            if (touch != null) touch.selectEntered.AddListener(_ => Touch());
        }

        public void Touch()
        {
            if (Felled || World.Instance == null) return;
            if (!Info.Plant)
            {
                Menus.OpenNode(this);
                return;
            }
            World.Instance.HarvestRpc(index, 10f, Sfx.Ear);
            PlayerSkills.Train(Skill.Gather);
        }

        /// <returns>Why this weapon cannot gather it, or null.</returns>
        public string Problem(ItemKind held)
        {
            if (Info.Plant) return null;
            float tool = !Arsenal.Has(held) ? 0f : Info.Tree ? Arsenal.Stats(held).Chop : Arsenal.Stats(held).Mine;
            if (tool <= 0f) return Info.Tree ? "Нужен топорик" : "Нужна кирка";
            return World.Instance.Tier(held) < Info.Tier ? $"Кирка слаба, нужна {(Info.Tier == 2 ? "бронзовая" : "железная")}" : null;
        }

        public bool Strike(Blow blow)
        {
            World world = World.Instance;
            if (world == null || Felled || Info.Plant) return false;
            string problem = Problem(blow.Weapon.Kind);
            if (problem != null)
            {
                if (Time.time > hintAt) Fx.Number(blow.Point + Vector3.up * 0.3f, problem, new Color(1f, 0.7f, 0.5f), 0.7f);
                hintAt = Time.time + 1.5f;
                Sfx.Play(Sound.Block, blow.Point, 0.4f);
                return true;
            }
            WeaponStats stats = blow.Weapon.Stats;
            world.HarvestRpc(index, (Info.Tree ? stats.Chop : stats.Mine) * blow.Power * Power(World.Instance.Tier(blow.Weapon.Kind)), Sfx.Ear);
            PlayerSkills.Train(Skill.Gather);
            Fx.Burst(blow.Point, Dust, 10, 2.5f, 0.06f);
            return true;
        }

        /// <summary>Damage of the player's tool that fits perfectly.</summary>
        public static float Power(int tier) => (12f + 14f * tier) * PlayerSkills.Bonus(Skill.Gather) * SkillTree.Gathering;

        Color Dust => Info.Tree ? new Color(0.6f, 0.42f, 0.25f) : new Color(0.6f, 0.6f, 0.65f);

        // ---------- looks, called on every computer ----------

        public void Hit(float share)
        {
            Share = share;
            Sfx.Play(Info.Plant ? Sound.Pick : Info.Tree ? Sound.Chop : Sound.Mine, transform.position + Vector3.up);
            if (share > 0f && !Felled) Play(Shake());
        }

        /// <param name="from">Where the last blow came from: a tree falls away. Null when nobody saw it.</param>
        public void SetFelled(bool now, Vector3? from)
        {
            if (now == Felled) return;
            Felled = now;
            body.enabled = !now;
            if (stump != null) stump.SetActive(now);
            Share = 1f;
            if (motion != null) StopCoroutine(motion);
            whole.transform.localRotation = rest;
            whole.transform.localScale = Vector3.one;
            if (!now)
            {
                whole.SetActive(true);
                Play(Grow());
            }
            else if (from != null && Info.Tree) Play(Fall(from.Value));
            else
            {
                whole.SetActive(false);
                if (from == null) return;
                Fx.Burst(transform.position + Vector3.up * 0.5f, Info.Plant ? new Color(0.5f, 0.8f, 0.3f) : Dust, Info.Plant ? 10 : 35, 3f, 0.1f);
                if (!Info.Plant) Sfx.Play(Sound.Collapse, transform.position, 0.5f);
            }
        }

        void Play(IEnumerator next)
        {
            if (motion != null) StopCoroutine(motion);
            motion = StartCoroutine(next);
        }

        IEnumerator Shake()
        {
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                whole.transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 60f) * 2.5f * (1f - t * 4f), 0f, 0f);
                yield return null;
            }
            whole.transform.localRotation = rest;
        }

        IEnumerator Fall(Vector3 from)
        {
            Vector3 away = Victims.Flat(transform.position - from).normalized;
            if (away == Vector3.zero) away = Vector3.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, away);
            Quaternion start = whole.transform.rotation;
            Sfx.Play(Sound.TreeFall, transform.position + Vector3.up);
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                whole.transform.rotation = Quaternion.AngleAxis(88f * t * t / 1.21f, axis) * start;
                yield return null;
            }
            for (int i = 1; i < 6; i++) Fx.Burst(transform.position + away * (i * 0.9f) + Vector3.up * 0.2f, Dust, 8, 2f, 0.08f, 0.7f);
            yield return new WaitForSeconds(0.5f);
            whole.SetActive(false);
            whole.transform.localRotation = rest;
        }

        IEnumerator Grow()
        {
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                whole.transform.localScale = Vector3.one * Mathf.SmoothStep(0.1f, 1f, t / 1.5f);
                yield return null;
            }
            whole.transform.localScale = Vector3.one;
        }
    }
}
