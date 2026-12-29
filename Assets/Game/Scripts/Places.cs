using UnityEngine;

namespace Guild
{
    /// <summary>Important points of the scene.</summary>
    public class Places : MonoBehaviour
    {
        const float DungeonZ = 450f;

        public const float Land = Relief.Half; // half of the side of the open world
        public const float Settlement = 25f;   // the same for the old fort

        public Transform home;
        public Transform portal;
        public Transform core;
        public Transform dummy;
        public Transform shelter;
        public Transform guestRoad, guestSpot;
        public Transform[] villagerSpots;
        public Transform[] watchSpots; // guards walk between them
        public BuildSite[] sites;
        public DungeonMap[] dungeons; // in Theme order
        public HarvestNode[] nodes;
        public WildZone[] zones;
        public Camp[] camps;
        public Texture2D map; // the island from above

        public static Places Instance { get; private set; }

        void Awake() => Instance = this;

        public BuildSite Site(int index) => sites[index];
        public DungeonMap Dungeon(Theme theme) => dungeons[(int)theme];

        /// <summary>All dungeons are far from the island along Z.</summary>
        public bool InDungeon(Vector3 position) => position.z > DungeonZ;

        public static bool InSettlement(Vector3 position) => Mathf.Abs(position.x) < Settlement && Mathf.Abs(position.z) < Settlement;

        /// <summary>Paths, the square of the fort and hearths of the camps are trodden.</summary>
        public static bool Grassy(float x, float z)
        {
            if (Relief.ToRoad(x, z) < 1.7f) return false;
            foreach (Vector3 camp in Relief.Clearings) if ((camp.x - x) * (camp.x - x) + (camp.z - z) * (camp.z - z) < 25f) return false;
            return !OnPath(x, z);
        }

        /// <summary>Streets of the fort.</summary>
        public static bool OnPath(float x, float z) =>
            Mathf.Abs(z) < 23f && (Mathf.Abs(x) < 2.2f && z > -23f || x * x + z * z < 36f || Mathf.Abs(z + 4f) < 1.3f && Mathf.Abs(x) < 23f);
    }
}
