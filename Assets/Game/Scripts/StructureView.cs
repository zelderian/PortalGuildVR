using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>One placed structure: a blueprint until the hammer finishes it. Mobs can break it.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class StructureView : MonoBehaviour, IHittable, IVictim, ITouchable
    {
        public GameObject solid, blueprint;
        public NavMeshObstacle hole;
        public Transform flame; // smoke and sparks come from here
        public TextMesh label;

        float puffAt;

        public Placed Data { get; private set; }
        public StructureInfo Info => Constructions.Info(Data.Type);
        public Vector3 Chest => transform.position + Vector3.up * Mathf.Min(1f, Info.Size.y * 0.6f);
        public bool Targetable => Data.Built && World.Instance != null && World.Instance.TryGetStructure(Data.Id, out _);
        public float Girth => Mathf.Max(Info.Size.x, Info.Size.z) * 0.5f;

        void Awake() => GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());

        public void Touch() => Menus.OpenStructure(Data.Id);
        public void TakeHit(float damage) => World.Instance.DamageStructure(Data.Id, damage);

        public void Show(Placed data)
        {
            bool finished = data.Built && !Data.Built && Data.Id != 0;
            Data = data;
            if (solid.activeSelf != data.Built) solid.SetActive(data.Built);
            if (blueprint.activeSelf == data.Built) blueprint.SetActive(!data.Built);
            if (hole != null && hole.enabled != data.Built) hole.enabled = data.Built;
            if (finished)
            {
                Sfx.Play(Sound.Built, Chest);
                Fx.Burst(Chest, new Color(0.8f, 0.7f, 0.5f), 25, 3f);
            }
            string text = !data.Built ? $"{Info.Title}\nмолотом: {data.Hits}/{Info.Hits}"
                : data.Health < Info.Health ? $"{Info.Title}: {Mathf.CeilToInt(data.Health)}/{Info.Health}" : Work(data.Type);
            if (label.text != text) label.text = text;
        }

        /// <summary>What the smelter or the bench is busy with.</summary>
        static string Work(Structure type)
        {
            if (type != Structure.Bench && type != Structure.Smelter) return "";
            string text = "";
            for (int i = 0; i < Processes.Count; i++)
            {
                ProcessInfo info = Processes.Info((Process)i);
                if (info.Station == type && World.Instance.Queue(i) > 0) text += $"{info.Title}: {World.Instance.Queue(i)}\n";
            }
            return text;
        }

        void Update()
        {
            if (flame == null || !Data.Built || Time.time < puffAt) return;
            puffAt = Time.time + (Data.Type == Structure.Torch ? 0.3f : 0.14f);
            bool busy = Data.Type != Structure.Smelter || label.text != "";
            if (!busy || (flame.position - Sfx.Ear).sqrMagnitude > 30f * 30f) return;
            Fx.Puff(flame.position + Random.insideUnitSphere * 0.12f, Vector3.up * Random.Range(0.6f, 1.2f), new Color(1f, Random.Range(0.35f, 0.7f), 0.1f), 0.12f, 0.6f);
            if (Random.value < 0.3f) Fx.Puff(flame.position + Vector3.up * 0.5f, Vector3.up * 0.8f, new Color(0.3f, 0.3f, 0.32f, 0.4f), 0.3f, 2f);
        }

        public bool Strike(Blow blow)
        {
            World world = World.Instance;
            if (world != null && Data.Built && Data.Type == Structure.Dummy && !blow.Weapon.IsHammer) return Training.Melee(blow);
            if (world == null || !blow.Weapon.IsHammer || (Data.Built && Data.Health >= Info.Health)) return false;
            world.HammerStructureRpc(Data.Id, blow.Power > 0.8f || SkillTree.Has("builder"));
            PlayerSkills.Train(Skill.Craft);
            Sfx.Play(Sound.Chop, blow.Point);
            Fx.Burst(blow.Point, new Color(0.9f, 0.7f, 0.4f), 12, 2.5f, 0.04f);
            return true;
        }
    }
}
