using UnityEngine;

namespace Guild
{
    /// <summary>Home of a wild pack. The host fills it when a player comes near.</summary>
    public class WildZone : MonoBehaviour
    {
        public EnemyKind[] kinds;
        public int danger; // added to the rank of the mobs

        public bool Peaceful => kinds[0] == EnemyKind.Deer;
    }
}
