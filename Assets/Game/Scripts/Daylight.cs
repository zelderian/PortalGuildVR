using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>Clock of the world, the same for all players. A day lasts 14 minutes, a quarter of it is night.</summary>
    public static class Daylight
    {
        public const float DayLength = 840f;
        const float Morning = 0.12f, Dusk = 0.72f, Dawn = 0.98f;

        /// <summary>Tests and debugging: moves the clock, 0..1.</summary>
        public static float Shift;

        /// <summary>0..1 from dawn to dawn.</summary>
        public static float Now
        {
            get
            {
                NetworkManager network = NetworkManager.Singleton;
                double time = network != null && network.IsListening ? network.ServerTime.Time : 0.0;
                return Mathf.Repeat((float)(time / DayLength % 1.0) + Morning + Shift, 1f);
            }
        }

        public static bool IsNight => Now > Dusk && Now < Dawn;

        /// <summary>0 by day, 1 deep in the night, smooth between.</summary>
        public static float Darkness => Now < 0.5f ? 0f : Mathf.Clamp01(Mathf.Min((Now - 0.69f) / 0.07f, (1f - Now) / 0.05f));

        /// <summary>1 in the middle of the day, 0 at dusk, at night and at dawn.</summary>
        public static float Brightness => Mathf.Clamp01(Mathf.Min(Now / 0.08f, (0.68f - Now) / 0.12f));

        public static string Clock
        {
            get
            {
                int minutes = (int)(Mathf.Repeat(Now + 0.25f, 1f) * 24f * 60f);
                return $"{minutes / 60:00}:{minutes / 10 % 6}0";
            }
        }
    }
}
