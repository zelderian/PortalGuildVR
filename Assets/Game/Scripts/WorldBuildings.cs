using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Building, repairing, forging, watch towers.</summary>
    public partial class World
    {
        const float TowerInterval = 1.4f, TowerRange = 15f;


        readonly Dictionary<int, float> towerReady = new Dictionary<int, float>();

        /// <summary>Best working building of this type; houses add up.</summary>
        public int LevelOf(Building type)
        {
            int best = 0, sum = 0;
            foreach (Plot plot in Plots)
            {
                if (plot.Type != type || !plot.Works) continue;
                best = Mathf.Max(best, plot.Level);
                sum += plot.Level;
            }
            return type == Building.House ? sum : best;
        }

        public Plot PlotAt(int index) => index < Plots.Count ? Plots[index] : default;

        /// <summary>Starts construction, an upgrade or a repair. Paid at once, finished with the hammer.</summary>
        [Rpc(SendTo.Server)]
        public void StartWorkRpc(int index, Building type)
        {
            Plot plot = PlotAt(index);
            if (!Founded.Value || type == Building.None || plot.UnderWork || (plot.Type != Building.None && plot.Type != type)) return;
            if (!plot.Broken && plot.Level >= Buildings.MaxLevel) return;
            if (!Pay(plot.Broken ? Buildings.RepairCost(type, plot.Level) : Buildings.Cost(type, plot.Level))) return;
            plot.Type = type;
            plot.UnderWork = true;
            plot.Hits = 0;
            Plots[index] = plot;
            Say($"{Buildings.Info(type).Title}: бей молотом по столбу стройки");
        }

        [Rpc(SendTo.Server)]
        public void DemolishRpc(int index)
        {
            Plot plot = PlotAt(index);
            if (index <= Buildings.WallsPlot || plot.Type == Building.None) return;
            Add(Buildings.Cost(plot.Type, Mathf.Max(0, plot.Level - 1)) * 0.5f);
            Plots[index] = default;
            Say("Здание разобрано, половина материалов вернулась");
        }

        /// <summary>One hammer blow on a building site. A strong blow counts as two.</summary>
        [Rpc(SendTo.Server)]
        public void HammerPlotRpc(int index, bool strong) => Build(index, strong ? 2 : 1);

        /// <summary>Host only.</summary>
        public void Build(int index, int hits)
        {
            Plot plot = PlotAt(index);
            if (!plot.UnderWork) return;
            plot.Hits += hits;
            if (plot.Hits < Buildings.HitsNeeded(plot))
            {
                Plots[index] = plot;
                return;
            }
            if (!plot.Broken) plot.Level++;
            plot.Health = Buildings.Health(plot.Level);
            plot.UnderWork = false;
            plot.Hits = 0;
            Plots[index] = plot;
            Say($"Готово: {Buildings.Info(plot.Type).Title}, уровень {plot.Level}");
            BuiltRpc(Places.Instance.Site(index).Chest);
            Progress(Deed.Raise, (int)plot.Type);
            Save();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void BuiltRpc(Vector3 position)
        {
            Sfx.Play(Sound.Built, position);
            Fx.Burst(position, new Color(0.8f, 0.7f, 0.5f), 40, 4f);
        }


        public void DamagePlot(int index, float damage)
        {
            Plot plot = PlotAt(index);
            if (!plot.Works) return;
            plot.Health = Mathf.Max(0f, plot.Health - damage);
            if (plot.Health <= 0f)
            {
                plot.UnderWork = false;
                Say($"{Buildings.Info(plot.Type).Title}: разрушено! Почини после боя");
                SoundRpc(Sound.Collapse, Places.Instance.Site(index).Chest);
            }
            Plots[index] = plot;
        }

        void UpdateTowers()
        {
            for (int i = 0; i < Plots.Count; i++)
            {
                Plot plot = Plots[i];
                if (plot.Type != Building.WatchTower || !plot.Works) continue;
                if (towerReady.TryGetValue(i, out float ready) && Time.time < ready) continue;
                Vector3 top = Places.Instance.Site(i).TowerTop;
                Enemy target = Enemy.Nearest(top, TowerRange + 2f * plot.Level);
                if (target == null) continue;
                towerReady[i] = Time.time + TowerInterval;
                NetworkPlayer.ShowArrow(top, target.Chest);
                target.Damage(12f * plot.Level);
            }
        }
    }
}
