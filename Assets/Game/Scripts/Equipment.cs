using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>
    /// Personal item. Every player has their own set, friends only see a copy in the hand. What the team has made
    /// lies on the belt or in the bag. Released near the belt it stays there; lost or thrown it comes back.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public class Equipment : MonoBehaviour
    {
        const float LostDistance = 8f, LostTime = 5f, RecallTime = 1.5f;
        const float LagDistance = 0.7f, LagTime = 0.15f;

        public static readonly List<Equipment> All = new List<Equipment>();

        [SerializeField] ItemKind kind;

        XRGrabInteractable grab;
        Rigidbody physicsBody;
        Collider[] colliders;
        Renderer[] parts;
        TierLook look;
        float awayFor, lagFor;
        int lastSlot = -1, releasedFrame = -1;

        public ItemKind Kind => kind;
        public bool IsHeld => grab.isSelected;
        public bool Owned { get; private set; }

        /// <summary>Place on the belt, also while the thing is in the hand.</summary>
        public int Place => Slot >= 0 ? Slot : lastSlot;

        public bool InBag { get; private set; }

        /// <summary>In the hand, on the belt or on the ground.</summary>
        public bool Shown { get; private set; } = true;

        /// <summary>Belt slot, or -1.</summary>
        public int Slot { get; private set; } = -1;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            physicsBody = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
            parts = GetComponentsInChildren<MeshRenderer>(true);
            look = GetComponent<TierLook>();
            grab.selectEntered.AddListener(OnTaken);
            grab.selectExited.AddListener(OnReleased);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static Equipment Find(ItemKind kind) => All.Find(e => e.kind == kind);
        public static Equipment InSlot(int slot) => All.Find(e => e.Slot == slot && !e.IsHeld);

        void OnTaken(SelectEnterEventArgs args)
        {
            if (Slot >= 0) lastSlot = Slot;
            Slot = -1;
            awayFor = 0f;
        }

        void OnReleased(SelectExitEventArgs args)
        {
            // XRI restores the state the item had on the belt and applies the throw at the end of this frame.
            physicsBody.isKinematic = false;
            releasedFrame = Time.frameCount;
        }

        /// <summary>Held items travel together with a teleported player.</summary>
        public static void MoveHeld(Vector3 offset)
        {
            foreach (Equipment item in All)
                if (item.IsHeld) item.MoveTo(item.transform.position + offset, item.transform.rotation);
        }

        void MoveTo(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            physicsBody.position = position;
            physicsBody.rotation = rotation;
        }

        /// <summary>An item stuck behind a wall or left behind by a teleport jumps back into the hand.</summary>
        void CatchUp()
        {
            if (!IsHeld || physicsBody.isKinematic)
            {
                lagFor = 0f;
                return;
            }
            Transform hand = grab.interactorsSelecting[0].GetAttachTransform(grab), grip = grab.GetAttachTransform(grab.interactorsSelecting[0]);
            lagFor = Vector3.Distance(hand.position, grip.position) > LagDistance ? lagFor + Time.deltaTime : 0f;
            if (lagFor < LagTime) return;
            lagFor = 0f;
            physicsBody.linearVelocity = physicsBody.angularVelocity = Vector3.zero;
            Quaternion turn = hand.rotation * Quaternion.Inverse(grip.rotation);
            MoveTo(hand.position + turn * (transform.position - grip.position), turn * transform.rotation);
        }

        public void Stow(int slot)
        {
            Slot = lastSlot = slot;
            InBag = false;
            Remember(slot);
            UpdateLooks();
            awayFor = 0f;
            if (!physicsBody.isKinematic) physicsBody.linearVelocity = physicsBody.angularVelocity = Vector3.zero;
            physicsBody.isKinematic = true;
        }

        void Update()
        {
            UpdateOwnership();
            if (!Shown) return;
            CatchUp();
            if (releasedFrame >= 0 && Time.frameCount > releasedFrame)
            {
                releasedFrame = -1;
                if (!IsHeld) Settle();
            }
            if (Slot >= 0 || IsHeld || Belt.Instance == null) return;

            bool far = transform.position.y < -3f || Vector3.Distance(transform.position, PlayerBody.Local.HeadPosition) > LostDistance;
            bool fromBelt = lastSlot >= 0 && InSlot(lastSlot) == null;
            awayFor = far || fromBelt ? awayFor + Time.deltaTime : 0f;
            if (awayFor < (fromBelt ? RecallTime : LostTime)) return;
            awayFor = 0f;
            if (fromBelt) Stow(lastSlot);
            else PutInBag();
        }

        void Settle()
        {
            var weapon = GetComponent<Weapon>();
            if (weapon != null) weapon.Released();
            if (weapon != null && weapon.IsThrown) return;
            int slot = Belt.Instance != null ? Belt.Instance.SlotNear(transform.position, kind) : -1;
            if (slot >= 0) Stow(slot);
        }

        public void Throw(Vector3 velocity)
        {
            releasedFrame = -1;
            Slot = -1;
            physicsBody.isKinematic = false;
            physicsBody.linearVelocity = velocity;
            physicsBody.angularVelocity = Vector3.Cross(Vector3.up, velocity.normalized) * 12f;
            var weapon = GetComponent<Weapon>();
            if (weapon != null) weapon.Released();
        }

        public void PutInBag()
        {
            if (IsHeld) return;
            if (kind == ItemKind.Potion)
            {
                Stow(Belt.PotionSlot);
                return;
            }
            Slot = lastSlot = -1;
            InBag = true;
            Remember(InTheBag);
            UpdateLooks();
        }

        /// <summary>Out of the bag to a place on the belt. What was there goes into the bag.</summary>
        public void PutOnBelt(int slot)
        {
            if (IsHeld || !Owned) return;
            Equipment other = InSlot(slot);
            if (other != null && other != this) other.PutInBag();
            Stow(slot);
        }

        /// <summary>Things that are not made yet or lie in the bag are hidden.</summary>
        void UpdateOwnership()
        {
            World world = World.Instance;
            bool now = world != null && world.Owns(kind);
            if (look != null && now) look.Show(world.Tier(kind));
            if (now != Owned && !IsHeld)
            {
                Owned = now;
                if (now) Receive(Time.time - world.Since < 3f);
                else
                {
                    Slot = lastSlot = -1;
                    InBag = false;
                }
            }
            UpdateLooks();
        }

        const int InTheBag = -2, Unknown = -1;

        /// <param name="known">The thing was there before this start of the game and keeps its place.</param>
        void Receive(bool known)
        {
            int place = known ? PlayerPrefs.GetInt(PlaceKey, Unknown) : Unknown;
            if (kind == ItemKind.Potion) place = Belt.PotionSlot;
            else if (place >= 0 && InSlot(place) != null) place = Unknown;
            if (place == Unknown && Belt.Instance != null) place = Belt.Instance.FreeSlot();
            if (place >= 0) Stow(place);
            else PutInBag();
        }

        string PlaceKey => PlayerSkills.Prefix + "Place." + kind;
        void Remember(int place) => PlayerPrefs.SetInt(PlaceKey, place);

        void UpdateLooks()
        {
            bool now = IsHeld || (Owned && !InBag);
            if (now == Shown) return;
            Shown = now;
            foreach (Collider c in colliders) c.enabled = now;
            foreach (Renderer part in parts) part.enabled = now;
            physicsBody.isKinematic = !now || Slot >= 0;
        }

        void LateUpdate()
        {
            if (Slot < 0 || IsHeld || Belt.Instance == null) return;
            Belt.Instance.Place(Slot, out Vector3 position, out Quaternion rotation);
            MoveTo(position, rotation);
        }
    }
}
