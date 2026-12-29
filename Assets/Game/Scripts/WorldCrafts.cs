using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Things of the team: tiers, crafting by hand and at stations, hardening in the forge, elements.</summary>
    public partial class World
    {
        public readonly NetworkVariable<int> WeaponLevel = new(); // hardening in the forge
        public readonly NetworkVariable<int> Elements = new();    // bits of Element
        public readonly NetworkVariable<int> Potions = new();
        public readonly NetworkVariable<bool> Tempering = new();
        public readonly NetworkVariable<int> ForgeHits = new();
        public NetworkList<int> Tiers; // in ItemKind order, 0 means the team does not have it

        public int Tier(ItemKind item) => (int)item < Tiers.Count ? Tiers[(int)item] : 0;
        public bool Owns(ItemKind item) => item == ItemKind.Potion ? Potions.Value > 0 : Tier(item) > 0;
        public bool Owns(Element element) => element == Element.None || (Elements.Value & (1 << (int)element)) != 0;

        /// <summary>Multiplier of damage: the material and the hardening.</summary>
        public static float Power(ItemKind item) => Instance == null ? 1f : Crafts.Power(Instance.Tier(item)) * Rules.WeaponScale(Instance.WeaponLevel.Value);

        public bool StationNear(Structure type, Vector3 from)
        {
            foreach (Placed placed in Structures)
                if (placed.Built && placed.Type == type && Victims.Flat(placed.Position - from).magnitude < Crafts.StationRange) return true;
            return false;
        }

        /// <returns>Why it cannot be made here, or null. Resources are checked separately.</returns>
        public string CraftProblem(ItemKind item, Vector3 from)
        {
            int next = Crafts.Next(item, Tier(item));
            if (next == 0) return "Лучше уже не сделать";
            return Crafts.Station(item, next) is { } station && !StationNear(station, from) ? $"Рядом нужно: {Constructions.Info(station).Title}" : null;
        }

        [Rpc(SendTo.Server)]
        public void CraftRpc(ItemKind item, RpcParams rpc = default)
        {
            NetworkPlayer player = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (player == null || CraftProblem(item, player.Chest) != null) return;
            int next = Crafts.Next(item, Tier(item));
            if (!Pay(Crafts.Cost(item, next))) return;
            if (item == ItemKind.Potion) Potions.Value += Crafts.PotionsPerBrew;
            else
            {
                Tiers[(int)item] = next;
                Progress(Deed.Forge, (int)item);
                Progress(Deed.Smith, next);
            }
            Say($"Готово: {Crafts.Title(item, next)}");
            SoundRpc(next > 1 ? Sound.Anvil : Sound.Built, player.Chest);
            Save();
        }

        [Rpc(SendTo.Server)]
        public void LearnRpc(Element element, RpcParams rpc = default)
        {
            NetworkPlayer player = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (player == null || Owns(element) || !StationNear(Structure.RuneTable, player.Chest) || !Pay(Crafts.Cost(element))) return;
            Elements.Value |= 1 << (int)element;
            Say($"Изучены чары: {Arsenal.Title(element)}");
            SoundRpc(Sound.Awaken, player.Chest);
            Save();
        }

        // ---------- forge of the fort ----------

        /// <returns>Why weapons cannot be hardened now, or null.</returns>
        public string TemperProblem()
        {
            if (Tempering.Value) return "наковальня занята";
            return WeaponLevel.Value >= 3 * LevelOf(Building.Forge) ? "улучши кузницу" : null;
        }

        [Rpc(SendTo.Server)]
        public void TemperRpc()
        {
            if (TemperProblem() != null || !Pay(Crafts.Temper(WeaponLevel.Value))) return;
            ForgeHits.Value = 0;
            Tempering.Value = true;
            Say("Закалка: бей молотом по наковальне");
        }

        [Rpc(SendTo.Server)]
        public void HammerForgeRpc(bool strong)
        {
            if (!Tempering.Value) return;
            ForgeHits.Value += strong ? 2 : 1;
            if (ForgeHits.Value < Crafts.HitsToTemper) return;
            Tempering.Value = false;
            ForgeHits.Value = 0;
            WeaponLevel.Value++;
            Say($"Оружие закалено до +{WeaponLevel.Value}");
            Progress(Deed.Temper);
            BuiltRpc(Places.Instance.Site(Buildings.ForgePlot).Chest);
            Save();
        }

        // ---------- food and potions ----------

        [Rpc(SendTo.Server)]
        public void DrinkRpc(RpcParams rpc = default)
        {
            if (Potions.Value <= 0) return;
            Potions.Value--;
            NetworkPlayer player = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (player != null) player.Heal(60f);
        }

        /// <summary>A handful of berries on the way.</summary>
        [Rpc(SendTo.Server)]
        public void SnackRpc(RpcParams rpc = default)
        {
            NetworkPlayer player = NetworkPlayer.Of(rpc.Receive.SenderClientId);
            if (player != null && player.HealthShare < 0.99f && Pay(Crafts.Snack)) player.Heal(25f);
        }

        [Rpc(SendTo.Server)]
        public void BrewRpc()
        {
            if (LevelOf(Building.Infirmary) == 0 || !Pay(Crafts.Potion)) return;
            Potions.Value += Crafts.PotionsPerBrew;
            Say($"Сварено зелий: {Crafts.PotionsPerBrew}");
        }
    }
}
