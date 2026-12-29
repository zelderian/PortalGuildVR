using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>
    /// Place for one building. Touch the post to choose, upgrade or repair; hit it with the hammer to build.
    /// The forge uses its anvil as the post. During a breach mobs attack the building itself.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class BuildSite : MonoBehaviour, IHittable, IVictim, ITouchable
    {
        public const float Girth = 2.4f;

        static readonly BuildSite[] All = new BuildSite[Buildings.PlotCount];
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        [SerializeField] int index;
        [SerializeField] TextMesh label;
        [SerializeField] GameObject[] levels;   // Building by level: (type - 1) * 3 + level - 1, empty where not possible
        [SerializeField] GameObject scaffold;
        [SerializeField] Transform center;
        [SerializeField] Transform[] workSpots;
        [SerializeField] Transform towerTop;

        GameObject shown;
        MaterialPropertyBlock block;
        bool brokenLook;
        float smokeAt;

        public int Index => index;
        public Vector3 Chest => center.position + Vector3.up;
        public Vector3 TowerTop => towerTop.position;
        public Transform WorkSpot(int worker) => workSpots[worker % workSpots.Length];
        public Plot Plot => World.Instance != null ? World.Instance.PlotAt(index) : default;
        public bool Targetable => World.Instance != null && World.Instance.Portal.Value == PortalState.Breach && index != Buildings.WallsPlot && Plot.Works;

        void Awake()
        {
            All[index] = this;
            block = new MaterialPropertyBlock();
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());
        }

        public void Touch()
        {
            if (World.Instance.Founded.Value) Menus.OpenSite(index);
            else Menus.OpenHeart();
        }

        public void TakeHit(float damage) => World.Instance.DamagePlot(index, damage);

        public static BuildSite NearestStanding(Vector3 from, float range)
        {
            BuildSite best = null;
            foreach (BuildSite site in All)
            {
                if (site == null || !site.Targetable) continue;
                float distance = Victims.Flat(site.Chest - from).magnitude;
                if (distance >= range) continue;
                range = distance;
                best = site;
            }
            return best;
        }

        /// <summary>Where villagers with this work stand, or null.</summary>
        public static BuildSite For(Work work, int villager)
        {
            BuildSite found = null;
            int skip = villager;
            for (int round = 0; round < 2 && found == null; round++)
                foreach (BuildSite site in All)
                {
                    if (site == null) continue;
                    Plot plot = site.Plot;
                    bool fits = work == Work.Builder ? plot.UnderWork : plot.Works && Buildings.Info(plot.Type).Work == work;
                    if (!fits) continue;
                    if (round == 0 && skip-- % 2 != 0) continue; // spread workers over equal buildings
                    found = site;
                    break;
                }
            return found;
        }

        public bool Strike(Blow blow)
        {
            World world = World.Instance;
            if (world == null || !blow.Weapon.IsHammer) return false;
            bool strong = blow.Power > 0.8f || SkillTree.Has("builder");
            if (Plot.UnderWork) world.HammerPlotRpc(index, strong);
            else if (index == Buildings.ForgePlot && world.Tempering.Value) {
                world.HammerForgeRpc(strong);
                if (SkillTree.Has("smith")) world.HammerForgeRpc(false);
            }
            else return false;
            PlayerSkills.Train(Skill.Craft);
            Sfx.Play(Sound.Anvil, blow.Point);
            Fx.Burst(blow.Point, new Color(1f, 0.8f, 0.4f), 14, 3f, 0.04f);
            return true;
        }

        void Update()
        {
            World world = World.Instance;
            if (world == null) return;
            Plot plot = Plot;
            ShowBuilding(plot);
            label.text = Describe(world, plot);
            if (plot.Broken && Time.time > smokeAt)
            {
                smokeAt = Time.time + 0.15f;
                Fx.Puff(center.position + new Vector3(Random.Range(-1.2f, 1.2f), 1f, Random.Range(-1.2f, 1.2f)), Vector3.up * 1.2f, new Color(0.15f, 0.14f, 0.14f, 0.7f), 0.5f, 2f);
            }
        }

        void ShowBuilding(Plot plot)
        {
            int look = plot.Type == Building.None || plot.Level == 0 ? -1 : ((int)plot.Type - 1) * Buildings.MaxLevel + plot.Level - 1;
            GameObject wanted = look >= 0 && look < levels.Length ? levels[look] : null;
            if (wanted != shown)
            {
                if (shown != null) shown.SetActive(false);
                if (wanted != null) wanted.SetActive(true);
                shown = wanted;
                brokenLook = false;
            }
            if (scaffold != null && scaffold.activeSelf != plot.UnderWork) scaffold.SetActive(plot.UnderWork);
            if (shown == null || brokenLook == plot.Broken) return;
            brokenLook = plot.Broken;
            block.SetColor(Tint, plot.Broken ? new Color(0.3f, 0.28f, 0.27f) : Color.white);
            foreach (Renderer part in shown.GetComponentsInChildren<MeshRenderer>()) part.SetPropertyBlock(block);
        }

        string Describe(World world, Plot plot)
        {
            if (!world.Founded.Value) return "";
            if (plot.Type == Building.None) return "Место для стройки\nкоснись столба";
            string title = $"{Buildings.Info(plot.Type).Title}{(plot.Level > 0 ? $" {plot.Level}" : "")}";
            if (plot.UnderWork) return $"{title}\nмолотом: {plot.Hits}/{Buildings.HitsNeeded(plot)}";
            if (plot.Broken) return $"{title}\nразрушено, коснись для починки";
            if (index == Buildings.ForgePlot && world.Tempering.Value) return $"Закалка\nмолотом: {world.ForgeHits.Value}/{Crafts.HitsToTemper}";
            return plot.Health < Buildings.Health(plot.Level) ? $"{title}\nпрочность {Mathf.CeilToInt(plot.Health)}" : title;
        }
    }
}
