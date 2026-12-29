using UnityEngine;

namespace Guild
{
    /// <summary>Points of one dungeon.</summary>
    public class DungeonMap : MonoBehaviour
    {
        public Transform start;
        public Transform exit;
        public Transform bossSpot;
        public Transform[] mobSpots; // in the order of meeting
        public Color ambient = new Color(0.2f, 0.2f, 0.3f);
        public Color fog = new Color(0.05f, 0.05f, 0.1f);
    }
}
