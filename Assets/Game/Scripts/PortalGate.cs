using UnityEngine;

namespace Guild
{
    /// <summary>Walk into it to travel: the settlement side leads to the dungeon, the other side leads home.</summary>
    public class PortalGate : MonoBehaviour
    {
        const float EnterRadius = 1f, ArmRadius = 1.8f, ArmTime = 1.5f;

        [SerializeField] bool leadsHome;
        [SerializeField] bool afterVictory; // way home next to the boss, opens when the raid is won
        [SerializeField] GameObject surface;
        [SerializeField] TextMesh label;

        float openedAt;
        bool armed;

        void Update()
        {
            World world = World.Instance;
            if (world == null) return;

            bool ready = !afterVictory || (world.Portal.Value == PortalState.Open && world.RaidWon.Value);
            bool open = leadsHome ? ready : world.CanEnterPortal;
            bool visible = leadsHome ? ready : world.Portal.Value != PortalState.Closed;
            if (surface.activeSelf != visible) surface.SetActive(visible);
            label.text = !leadsHome ? Describe(world) : !ready ? "" : afterVictory ? $"Домой\nзакроется через {world.Seconds.Value} с" : "Домой";

            PlayerBody player = PlayerBody.Local;
            if (!open || player == null || player.InDungeon != leadsHome)
            {
                openedAt = Time.time;
                armed = false;
                return;
            }
            float distance = Victims.Flat(player.HeadPosition - transform.position).magnitude;
            // The way home may open right where the player stands: first step away from it.
            if (afterVictory && !armed) armed = distance > ArmRadius && Time.time > openedAt + ArmTime;
            if (distance > EnterRadius || (afterVictory && !armed)) return;
            if (leadsHome)
            {
                player.LeaveDungeon();
                return;
            }
            player.EnterDungeon();
            world.EnterPortalRpc();
        }

        static string Describe(World world) => world.Portal.Value switch
        {
            PortalState.Closed => $"Портал закрыт\nоткроется через {world.Seconds.Value} с",
            PortalState.Breach => "ПРОРЫВ",
            _ => world.SquadInside.Value ? $"Внутри отряд\n{world.Seconds.Value} с"
                : $"{Bestiary.Title(world.PortalTheme.Value)}, ранг {world.PortalRank.Value}\nпрорыв через {world.Seconds.Value} с",
        };
    }
}
