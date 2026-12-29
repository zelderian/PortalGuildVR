using UnityEngine;

namespace Guild
{
    /// <summary>Left wrist: bars, news and, with the wand in a hand, the list of spells.</summary>
    [RequireComponent(typeof(TextMesh))]
    public class Hud : MonoBehaviour
    {
        [SerializeField] Meter health, mana;
        [SerializeField] GameObject spells;

        TextMesh text;
        float refreshAt;

        void Awake() => text = GetComponent<TextMesh>();

        void Update()
        {
            PlayerBody player = PlayerBody.Local;
            if (player == null) return;
            float share = player.Health.Current / player.Health.Max;
            health.Show(share, Meter.Health(share));
            mana.Show(player.Mana / PlayerBody.MaxMana, Meter.Mana);
            if (Time.time < refreshAt) return;
            refreshAt = Time.time + 0.2f;
            PlayerPose pose = player.Pose();
            bool wand = pose.LeftItem == ItemKind.Wand || pose.RightItem == ItemKind.Wand;
            if (spells.activeSelf != wand) spells.SetActive(wand);
            World world = World.Instance;
            text.text = world == null ? "" : $"{Mathf.CeilToInt(player.Health.Current)} здоровья   {Mathf.FloorToInt(player.Mana)} маны   {Mathf.FloorToInt(player.Energy)} энергии   {world.Potions.Value} зелий\n{world.GoalText()}\n{News(world)}";
        }

        public static string Stock(World world)
        {
            string stock = "";
            int shown = 0;
            for (int i = 0; i < Bundle.Kinds; i++)
                if (world.Count((Resource)i) > 0) stock += $"{(shown++ == 7 ? "\n" : "")}{world.Count((Resource)i)} {Bundle.Name((Resource)i)}  ";
            return stock;
        }

        public static string News(World world)
        {
            string portal = !world.Founded.Value ? "" : world.Portal.Value switch
            {
                PortalState.Closed => $"Портал через {world.Seconds.Value} с",
                PortalState.Breach => $"ПРОРЫВ! Мобов: {world.MobsLeft.Value}, сердце: {Mathf.CeilToInt(world.Core.Value)}",
                _ when world.SquadInside.Value => $"Отряд в рейде: {world.Seconds.Value} с",
                _ when world.RaidWon.Value => $"Победа! {(world.ChestOpened.Value ? "" : "Забери сундук. ")}Портал домой закроется через {world.Seconds.Value} с",
                _ when world.MobsLeft.Value > 0 => $"Рейд {world.PortalRank.Value}: осталось мобов {world.MobsLeft.Value}",
                _ => $"Портал {world.PortalRank.Value}, прорыв через {world.Seconds.Value} с",
            };
            string squad = Squad.Size > 0 ? $"   Отряд {Squad.Size}: {Squad.Title(world.Order.Value)}" : "";
            string friends = NetworkPlayer.All.Count > 1 ? $"   Игроков: {NetworkPlayer.All.Count}" : "";
            string status = Session.Instance != null ? Session.Instance.Status : "";
            return $"{portal}{squad}{friends}\n{world.Message.Value}" + (status != "" ? $"\n{status}" : "");
        }
    }
}
