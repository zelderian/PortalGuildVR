using UnityEngine;

namespace Guild
{
    /// <summary>Places on the body for items: two on the hips, two behind the shoulders, one for the potion.</summary>
    public class Belt : MonoBehaviour
    {
        public const int Slots = 4, PotionSlot = 4;
        const float Reach = 0.3f;

        // Relative to the head, turned only around the vertical axis.
        static readonly Vector3[] Offsets =
        {
            new Vector3(-0.27f, -0.75f, 0.02f), new Vector3(0.27f, -0.75f, 0.02f),
            new Vector3(-0.22f, -0.12f, -0.22f), new Vector3(0.22f, -0.12f, -0.22f),
            new Vector3(0f, -0.72f, 0.2f),
        };

        static readonly Quaternion[] Turns =
        {
            Quaternion.Euler(160f, 0f, 0f), Quaternion.Euler(160f, 0f, 0f), // blade down and back
            Quaternion.Euler(10f, 0f, 205f), Quaternion.Euler(10f, 0f, 155f),
            Quaternion.identity,
        };

        float yaw;
        bool ready;

        public static Belt Instance { get; private set; }

        void Awake() => Instance = this;

        void LateUpdate()
        {
            Transform head = Camera.main != null ? Camera.main.transform : transform;
            Vector3 forward = Victims.Flat(head.forward);
            if (forward.sqrMagnitude < 0.05f) return; // looking straight down
            float target = Quaternion.LookRotation(forward).eulerAngles.y;
            // The body turns after the head only when the head turns far.
            if (!ready || Mathf.Abs(Mathf.DeltaAngle(yaw, target)) > 35f) yaw = ready ? Mathf.LerpAngle(yaw, target, 6f * Time.deltaTime) : target;
            ready = true;
        }

        public void Place(int slot, out Vector3 position, out Quaternion rotation)
        {
            Quaternion body = Quaternion.Euler(0f, yaw, 0f);
            position = PlayerBody.Local.HeadPosition + body * Offsets[slot];
            rotation = body * Turns[slot];
        }

        public int SlotNear(Vector3 point, ItemKind kind)
        {
            if (kind == ItemKind.Potion) return PotionSlot;
            int best = -1;
            float range = Reach;
            for (int i = 0; i < Slots; i++)
            {
                if (Equipment.InSlot(i) != null) continue;
                Place(i, out Vector3 position, out _);
                float distance = Vector3.Distance(position, point);
                if (distance >= range) continue;
                range = distance;
                best = i;
            }
            return best;
        }

        public int FreeSlot()
        {
            for (int i = 0; i < Slots; i++) if (Equipment.InSlot(i) == null) return i;
            return -1;
        }
    }
}
