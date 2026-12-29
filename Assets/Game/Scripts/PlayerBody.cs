using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Guild
{
    /// <summary>The local player rig: health, travelling between settlement and dungeon, mana, dash, poses for the network.</summary>
    [RequireComponent(typeof(Health), typeof(XROrigin))]
    public class PlayerBody : MonoBehaviour
    {
        const float HealDelay = 6f, HealPerSecond = 10f, ManaPerSecond = 7f;
        const float DashDistance = 2.4f, DashTime = 0.16f, DashPause = 0.9f;

        const float EnergyPerSecond = 2.5f, MealTime = 300f, MealScale = 3f;

        public const float MaxEnergy = 100f;
        public static float MaxMana => SkillTree.Has("well") ? 140f : 100f;

        /// <summary>Until this moment blows are doubled: a parry was just made with the skill "riposte".</summary>
        public float RiposteUntil { get; set; }
        const int ItemLayer = 9;

        [SerializeField] Transform head;

        Transform left, right;
        NearFarInteractor leftGrip, rightGrip;
        CharacterController controller;
        Vector3 dash;
        float healAt, dashUntil, dashReady, fedUntil;
        bool rescued;
        World arrivedIn;

        public static PlayerBody Local { get; private set; }
        public Health Health { get; private set; }
        public Vector3 HeadPosition => head.position;
        public bool InDungeon { get; private set; }
        public float Mana { get; private set; } = 100f;

        /// <summary>Strength for super moves: comes from blows and parries.</summary>
        public float Energy { get; private set; } = 50f;
        public bool IsFed => Time.time < fedUntil;

        void Awake()
        {
            Mana = MaxMana;
            Local = this;
            Health = GetComponent<Health>();
            controller = GetComponentInChildren<CharacterController>();
            // Own items on the belt and in the hands must not stop the body.
            Physics.IgnoreLayerCollision(controller.gameObject.layer, ItemLayer);
            var hands = GetComponentInChildren<XRInputModalityManager>(true);
            left = hands.leftController.transform;
            right = hands.rightController.transform;
            leftGrip = left.GetComponentInChildren<NearFarInteractor>(true);
            rightGrip = right.GetComponentInChildren<NearFarInteractor>(true);
            Health.Died += OnDied;
            Health.Damaged += amount =>
            {
                healAt = Time.time + HealDelay;
                Sfx.Play(Sound.Hurt, HeadPosition, Mathf.Clamp01(amount / 25f));
                leftGrip.SendHapticImpulse(0.6f, 0.15f);
                rightGrip.SendHapticImpulse(0.6f, 0.15f);
            };
        }

        /// <summary>A world has just loaded or the player came to a friend: stand up where this world lets in.</summary>
        void Arrive(World world)
        {
            arrivedIn = world;
            if (world == null) return;
            int seat = NetworkPlayer.Local != null ? (int)(NetworkPlayer.Local.OwnerClientId % 5) : 0;
            TeleportTo(Relief.At(world.ReturnPoint(HeadPosition) + Quaternion.Euler(0f, seat * 72f, 0f) * Vector3.right * (seat > 0 ? 1.5f : 0f)));
        }

        void Update()
        {
            // A friend gets the shared state a moment after the world itself.
            if (arrivedIn != World.Instance && (World.Instance == null || World.Instance.Landing.Value != Vector3.zero)) Arrive(World.Instance);
            if (Time.time >= healAt && !Health.IsDead) Health.Heal(HealPerSecond * Time.deltaTime);
            Mana = Mathf.Min(MaxMana, Mana + ManaPerSecond * Time.deltaTime);
            AddEnergy(EnergyPerSecond * (IsFed ? MealScale : 1f) * Time.deltaTime);
            if (Time.time < dashUntil && controller.enabled) controller.Move(dash * Time.deltaTime);
        }

        public bool SpendMana(float amount)
        {
            if (Mana < amount) return false;
            Mana -= amount;
            return true;
        }

        public void RestoreMana() => Mana = MaxMana;

        public void AddEnergy(float amount) => Energy = Mathf.Min(MaxEnergy, Energy + amount);

        public bool SpendEnergy(float amount)
        {
            if (Energy < amount) return false;
            Energy -= amount;
            return true;
        }

        /// <summary>A hot meal: energy comes back faster for five minutes.</summary>
        public void Feed()
        {
            fedUntil = Time.time + MealTime;
            Energy = MaxEnergy;
            Sfx.Play(Sound.Drink, HeadPosition);
        }

        /// <summary>Super move of the katana: a long dash.</summary>
        public void Rush(Vector3 way, float time)
        {
            dashUntil = Time.time + time;
            dash = way / time;
        }

        /// <summary>Turns the whole rig, so the player sees the point in front.</summary>
        public void LookAt(Vector3 point)
        {
            Vector3 to = Victims.Flat(point - head.position), now = Victims.Flat(head.forward);
            if (to.sqrMagnitude < 0.01f || now.sqrMagnitude < 0.01f) return;
            transform.RotateAround(head.position, Vector3.up, Vector3.SignedAngle(now, to, Vector3.up));
            Physics.SyncTransforms();
        }

        /// <summary>Quick step to dodge a blow.</summary>
        public void Dash(Vector3 direction)
        {
            direction = Victims.Flat(direction);
            if (Time.time < dashReady || direction.sqrMagnitude < 0.01f) return;
            dashReady = Time.time + DashPause;
            dashUntil = Time.time + DashTime;
            dash = direction.normalized * (DashDistance / DashTime);
            Sfx.Play(Sound.Swing, HeadPosition, 0.8f);
        }

        public void Blocked(bool parry)
        {
            rightGrip.SendHapticImpulse(parry ? 1f : 0.6f, parry ? 0.25f : 0.1f);
            leftGrip.SendHapticImpulse(parry ? 1f : 0.6f, parry ? 0.25f : 0.1f);
            Vector3 front = HeadPosition + Victims.Flat(head.forward).normalized * 0.6f + Vector3.down * 0.2f;
            Fx.Burst(front, new Color(1f, 0.9f, 0.6f), parry ? 30 : 10, parry ? 4f : 2f);
            if (!parry) Sfx.Play(Sound.Block, front);
            else Fx.Number(front + Vector3.up * 0.15f, "Парирование!", new Color(1f, 0.95f, 0.6f), 0.7f);
            PlayerSkills.Train(Skill.Combat, parry ? 3 : 1);
            AddEnergy(parry ? 20f : 4f);
            if (parry) Mana = Mathf.Min(MaxMana, Mana + 15f);
            if (parry && SkillTree.Has("riposte"))
            {
                RiposteUntil = Time.time + 3f;
                Fx.Number(front + Vector3.up * 0.3f, "Ответный удар!", new Color(1f, 0.85f, 0.4f), 0.6f);
            }
        }

        public (Vector3, Quaternion) RightHand => (right.position, right.rotation);

        public PlayerPose Pose() => new PlayerPose
        {
            Head = head.position, HeadRotation = head.rotation,
            Left = left.position, LeftRotation = left.rotation, LeftItem = Held(leftGrip),
            Right = right.position, RightRotation = right.rotation, RightItem = Held(rightGrip),
            OneHand = !left.gameObject.activeInHierarchy, InDungeon = InDungeon, Health = Health.Current / Health.Max,
        };

        static ItemKind Held(NearFarInteractor hand)
        {
            if (!hand.hasSelection) return ItemKind.None;
            var item = hand.interactablesSelected[0].transform.GetComponent<Equipment>();
            return item != null ? item.Kind : ItemKind.None;
        }

        public void EnterDungeon()
        {
            if (InDungeon) return;
            InDungeon = true;
            rescued = false;
            TeleportTo(Places.Instance.Dungeon(World.Instance.PortalTheme.Value).start.position);
        }

        public void LeaveDungeon()
        {
            if (!InDungeon) return;
            InDungeon = false;
            TeleportTo(Places.Instance.home.position);
        }

        /// <summary>Puts the player's head above the given floor point.</summary>
        public void TeleportTo(Vector3 floor)
        {
            Vector3 offset = floor - new Vector3(head.position.x, transform.position.y, head.position.z);
            controller.enabled = false; // it would overwrite a direct move
            transform.position += offset;
            controller.enabled = true;
            Equipment.MoveHeld(offset);
            Physics.SyncTransforms();
            if (TryGetComponent(out DesktopControls desktop)) desktop.Halt();
        }

        void OnDied()
        {
            VillagerNpc friend = InDungeon && !rescued ? VillagerNpc.Rescuer() : null;
            if (friend != null)
            {
                // A good friend pulls the player out once per raid.
                rescued = true;
                Health.Restore();
                Health.TakeDamage(Health.Max * 0.5f);
                Fx.Number(HeadPosition + head.forward, $"{friend.Title} спасает тебя!", new Color(0.5f, 1f, 0.6f), 0.45f);
                Fx.Ring(Victims.Flat(HeadPosition) + Vector3.up * transform.position.y, new Color(0.5f, 1f, 0.6f), 3f);
                Sfx.Play(Sound.Awaken, HeadPosition);
                return;
            }
            TeleportTo(World.Instance != null ? World.Instance.ReturnPoint(InDungeon ? Places.Instance.portal.position : HeadPosition) : Places.Instance.home.position);
            InDungeon = false;
            Health.Restore();
        }
    }
}
