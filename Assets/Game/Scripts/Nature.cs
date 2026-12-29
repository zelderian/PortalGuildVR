using UnityEngine;

namespace Guild
{
    /// <summary>Shows on every computer which trees and rocks are gathered.</summary>
    public class Nature : MonoBehaviour
    {
        public const int SmallLayer = 11, TreeLayer = 12; // looks only, colliders stay on Default
        static float SmallRange => Application.isMobilePlatform ? 38f : 75f;
        static float TreeRange => Application.isMobilePlatform ? 70f : 190f;

        uint[] shown;
        Camera eye;

        /// <summary>Distant bushes and rocks are not drawn: the land is big for a standalone headset.</summary>
        void LimitView()
        {
            if (eye != null || Camera.main == null) return;
            eye = Camera.main;
            var ranges = new float[32];
            ranges[SmallLayer] = SmallRange;
            ranges[TreeLayer] = TreeRange;
            eye.layerCullDistances = ranges;
        }

        void Update()
        {
            LimitView();
            World world = World.Instance;
            if (world == null || world.Felled.Count == 0) return;
            if (shown == null || shown.Length != world.Felled.Count) shown = new uint[world.Felled.Count];
            HarvestNode[] nodes = Places.Instance.nodes;
            for (int word = 0; word < shown.Length; word++)
            {
                uint now = world.Felled[word], changed = now ^ shown[word];
                if (changed == 0) continue;
                shown[word] = now;
                for (int bit = 0; bit < 32; bit++)
                    if ((changed & (1u << bit)) != 0 && word * 32 + bit < nodes.Length) nodes[word * 32 + bit].SetFelled((now & (1u << bit)) != 0, null);
            }
        }
    }
}
