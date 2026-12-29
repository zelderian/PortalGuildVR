using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    public struct PlayerPose : INetworkSerializeByMemcpy
    {
        public Vector3 Head, Left, Right;
        public Quaternion HeadRotation, LeftRotation, RightRotation;
        public ItemKind LeftItem, RightItem;
        public bool InDungeon, OneHand; // OneHand: plays with a mouse, the left hand is free
        public float Health; // share of full
    }

    /// <summary>
    /// What others see of a player. The owner sends head and hand poses; the rig and the weapons
    /// themselves stay local, so a held item never lags behind the hand.
    /// </summary>
    public class NetworkPlayer : NetworkBehaviour, IVictim, IHealable
    {
        const float Smoothing = 18f;

        public static readonly List<NetworkPlayer> All = new List<NetworkPlayer>();
        public static NetworkPlayer Local { get; private set; }

        [SerializeField] PlayerLook[] looks; // a friend gets one of them
        [SerializeField] Transform left, right; // hold the items
        [SerializeField] GameObject[] leftItems;  // in ItemKind order, without None
        [SerializeField] GameObject[] rightItems;

        PlayerLook look;
        Vector3 seen; // smooth place of the head
        Quaternion seenTurn = Quaternion.identity;

        readonly NetworkVariable<PlayerPose> pose = new(writePerm: NetworkVariableWritePermission.Owner);

        public PlayerPose Pose => pose.Value;
        public bool InDungeon => pose.Value.InDungeon;
        public float HealthShare => pose.Value.Health;
        public Vector3 Chest => pose.Value.Head + Vector3.down * 0.35f;
        public bool Targetable => IsSpawned && pose.Value.Head != Vector3.zero;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Victims.All.Add(this);
            int own = (int)(OwnerClientId % (ulong)looks.Length);
            look = looks[own];
            for (int i = 0; i < looks.Length; i++) looks[i].gameObject.SetActive(i == own);
            look.Loud = !IsOwner;
            if (!IsOwner) return;
            Local = this;
            look.HideHead();
            left.gameObject.SetActive(false);
            right.gameObject.SetActive(false);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Victims.All.Remove(this);
            if (Local == this) Local = null;
        }

        public static NetworkPlayer Of(ulong clientId) => All.Find(p => p.OwnerClientId == clientId);

        /// <summary>Any player inside the dungeon, or null.</summary>
        public static NetworkPlayer InRaid()
        {
            foreach (NetworkPlayer player in All) if (player.InDungeon) return player;
            return null;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                if (PlayerBody.Local != null) pose.Value = PlayerBody.Local.Pose();
                // Inside a headset own body is not shown: it never matches the real elbows and legs.
                bool own = DesktopControls.Active;
                if (look.gameObject.activeSelf != own) look.gameObject.SetActive(own);
                if (own) look.Walk(pose.Value.Head, pose.Value.HeadRotation, 0.2f);
                return;
            }
            PlayerPose p = pose.Value;
            if (p.Head == Vector3.zero) return;
            float t = Vector3.Distance(seen, p.Head) > 5f ? 1f : 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            seen = Vector3.Lerp(seen, p.Head, t);
            seenTurn = Quaternion.Slerp(seenTurn, p.HeadRotation, t);
            look.Walk(seen, seenTurn, 0.08f);
            Follow(left, p.Left, p.LeftRotation);
            Follow(right, p.Right, p.RightRotation);
            Show(leftItems, p.LeftItem);
            Show(rightItems, p.RightItem);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !look.gameObject.activeSelf || pose.Value.Head == Vector3.zero) return;
            PlayerPose p = pose.Value;
            (Vector3 rightPlace, Quaternion rightTurn) = IsOwner ? PlayerBody.Local.RightHand : (right.position, right.rotation);
            Quaternion item = rightTurn * Quaternion.Euler(Arsenal.Tilt(p.RightItem), 0f, 0f);
            look.Reach(true, !p.OneHand || p.RightItem != ItemKind.None, rightPlace, item);
            if (!p.OneHand) look.Reach(false, true, left.position, left.rotation * Quaternion.Euler(Arsenal.Tilt(p.LeftItem), 0f, 0f));
            else
            {
                Vector3? second = SecondGrip(p.RightItem);
                look.Reach(false, second != null, rightPlace + item * (second ?? Vector3.zero), item);
            }
        }

        /// <summary>Where the second hand takes a big weapon when there is only a mouse.</summary>
        static Vector3? SecondGrip(ItemKind kind) => kind switch
        {
            ItemKind.Spear or ItemKind.Glaive or ItemKind.Scythe => new Vector3(0f, 0.35f, 0f),
            ItemKind.Greatsword or ItemKind.Katana => new Vector3(0f, -0.13f, 0f),
            ItemKind.Axe or ItemKind.Pickaxe or ItemKind.Mace => new Vector3(0f, 0.2f, 0f),
            ItemKind.Crossbow => new Vector3(0f, 0.28f, 0f),
            _ => null,
        };

        static void Follow(Transform part, Vector3 position, Quaternion rotation)
        {
            // Travelling through a portal must not look like a flight across the map.
            float t = Vector3.Distance(part.position, position) > 5f ? 1f : 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            part.SetPositionAndRotation(Vector3.Lerp(part.position, position, t), Quaternion.Slerp(part.rotation, rotation, t));
        }

        static void Dress(GameObject item, ItemKind kind)
        {
            if (item.TryGetComponent(out TierLook look)) look.Show(World.Instance.Tier(kind));
        }

        static void Show(GameObject[] items, ItemKind held)
        {
            for (int i = 0; i < items.Length; i++)
            {
                bool on = (int)held == i + 1;
                if (items[i].activeSelf != on) items[i].SetActive(on);
                if (on && World.Instance != null) Dress(items[i], held);
            }
        }

        public void TakeHit(float damage) => HurtRpc(damage);

        [Rpc(SendTo.Owner)]
        void HurtRpc(float damage)
        {
            if (PlayerBody.Local != null) PlayerBody.Local.Health.TakeDamage(damage);
        }

        public void Heal(float amount) => HealRpc(amount);

        [Rpc(SendTo.Owner)]
        void HealRpc(float amount)
        {
            if (PlayerBody.Local == null) return;
            PlayerBody.Local.Health.Heal(amount);
            Fx.Number(PlayerBody.Local.HeadPosition + PlayerBody.Local.transform.forward, $"+{Mathf.RoundToInt(amount)}", new Color(0.4f, 1f, 0.4f), 0.4f);
        }

        /// <summary>Warmth of a campfire: heals without a message.</summary>
        [Rpc(SendTo.Owner)]
        public void WarmRpc(float amount)
        {
            if (PlayerBody.Local != null) PlayerBody.Local.Health.Heal(amount);
        }

        [Rpc(SendTo.Owner)]
        public void FeedRpc()
        {
            if (PlayerBody.Local != null) PlayerBody.Local.Feed();
        }

        // ---------- guard, host only ----------

        /// <summary>How much of a blow the held weapon or shield stops, 0..1.</summary>
        public float GuardAgainst(Vector3 from)
        {
            PlayerPose p = pose.Value;
            return Mathf.Max(Guard(p.LeftItem, p.Left, p.LeftRotation, from), Guard(p.RightItem, p.Right, p.RightRotation, from));
        }

        float Guard(ItemKind item, Vector3 hand, Quaternion rotation, Vector3 from)
        {
            if (!Arsenal.Has(item)) return 0f;
            WeaponStats stats = Arsenal.Stats(item);
            Vector3 blade = rotation * Quaternion.Euler(Arsenal.Tilt(item), 0f, 0f) * Vector3.up;
            Vector3 toEnemy = Victims.Flat(from - Chest).normalized;
            // The weapon must be held between the body and the enemy, and across the blow rather than along it.
            if (Vector3.Dot(Victims.Flat(hand - Chest), toEnemy) < 0.12f) return 0f;
            if (item != ItemKind.Shield && Mathf.Abs(Vector3.Dot(blade, toEnemy)) > 0.75f) return 0f;
            Vector3 near = Chest + toEnemy * 0.2f, far = Chest + toEnemy * 1f;
            float gap = Victims.SegmentDistance(hand, hand + blade * stats.Reach, near, far);
            return gap < stats.GuardWidth ? stats.GuardPower : 0f;
        }

        [Rpc(SendTo.Owner)]
        public void BlockedRpc(bool parry)
        {
            if (PlayerBody.Local != null) PlayerBody.Local.Blocked(parry);
        }

        // ---------- copies of effects: the author already sees their own ----------

        [Rpc(SendTo.NotMe)]
        public void ArrowRpc(Vector3 from, Vector3 velocity) => Missile.Show(Fx.Arrow, from, velocity, new Color(0.9f, 0.85f, 0.7f), 3f);

        [Rpc(SendTo.NotMe)]
        public void SpellRpc(Rune rune, Vector3 from, Vector3 to, float power) => Spells.Instance.Show(rune, from, to, power, false);

        [Rpc(SendTo.NotMe)]
        public void SuperRpc(ItemKind kind, Vector3 from, Vector3 to, Element element) => Supers.Show(kind, from, to, 0f, element, false);

        /// <summary>A copy of the model of an item, for flying weapons.</summary>
        public static GameObject Look(ItemKind kind)
        {
            if (All.Count == 0) return null;
            GameObject made = Instantiate(All[0].rightItems[(int)kind - 1]);
            made.SetActive(true);
            Dress(made, kind);
            return made;
        }

        /// <summary>Host only: harmless shots visible to everyone, for towers and villagers.</summary>
        public static void ShowBolt(Vector3 from, Vector3 to) => ShowShot(from, to, false);
        public static void ShowArrow(Vector3 from, Vector3 to) => ShowShot(from, to, true);

        static void ShowShot(Vector3 from, Vector3 to, bool arrow)
        {
            if (All.Count > 0 && (to - from).sqrMagnitude > 0.01f) All[0].ShotRpc(from, to, arrow);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ShotRpc(Vector3 from, Vector3 to, bool arrow)
        {
            Vector3 direction = (to - from).normalized;
            if (arrow) Missile.Show(Fx.Arrow, from, direction * 26f, new Color(0.9f, 0.85f, 0.7f));
            else Missile.Show(Fx.Ball, from, direction * 16f, new Color(0.5f, 0.6f, 1f));
            Sfx.Play(arrow ? Sound.BowShot : Sound.Fire, from, 0.4f);
        }
    }
}
