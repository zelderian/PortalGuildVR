using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>
    /// Any melee weapon, the hammer and the shield. The effect depends on real swing speed. The striking edge is
    /// swept between physics steps, so fast swings do not pass through targets. A thrown weapon hits too.
    /// Hold the trigger to charge the weapon, then swing: the super move flies out. Numbers are in Arsenal.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Equipment))]
    public class Weapon : MonoBehaviour
    {
        const int Samples = 4;
        const float TeleportDistance = 2f, MinSpeed = 1.5f, WhooshSpeed = 4.5f, MinThrowSpeed = 4f;
        const float ChargeTime = 0.8f, ChargeKept = 1.5f, LaunchSpeed = 3.5f, TapTime = 0.3f;
        static readonly Color Energy = new Color(1f, 0.85f, 0.3f);
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        [SerializeField] Transform edgeStart;
        [SerializeField] Transform edgeEnd;
        [SerializeField] float edgeRadius = 0.04f;
        [SerializeField] Renderer aura;

        readonly Vector3[] previous = new Vector3[Samples];
        readonly Dictionary<IHittable, float> nextHit = new Dictionary<IHittable, float>();
        XRGrabInteractable grab;
        Equipment equipment;
        Rigidbody physicsBody;
        MaterialPropertyBlock block;
        bool tracking, thrown, armed, pressed, launching;
        float whooshAt, chargeFrom, pressedAt, releasedAt;

        public ItemKind Kind { get; private set; }
        public WeaponStats Stats => Arsenal.Stats(Kind);
        public bool IsHammer => Kind == ItemKind.Hammer;

        /// <summary>Tools strike from above into a point.</summary>
        public bool Chops => Kind is ItemKind.Hammer or ItemKind.Pickaxe or ItemKind.Hatchet;

        /// <summary>Full of energy: the next swing is a super move.</summary>
        public bool Charged { get; private set; }

        /// <summary>0..1 while the trigger is held.</summary>
        public float Charge => Charged ? 1f : pressed ? Mathf.Clamp01((Time.time - chargeFrom) / ChargeTime) : 0f;

        public bool IsHeld => grab.isSelected;
        public bool IsThrown => thrown;

        /// <summary>Mouse mode: raising the weapon must not hit.</summary>
        public bool Harmless { get; set; }

        /// <summary>Mouse mode: the swing the player chose. In VR the swing is read from the real movement.</summary>
        public Swing? Chosen { get; set; }

        public float Damage => Stats.Damage * World.Power(Kind);

        /// <summary>Enchantment chosen by this player for this weapon.</summary>
        public Element Element
        {
            get
            {
                var element = (Element)PlayerPrefs.GetInt("Guild.Element." + Kind, 0);
                return World.Instance != null && World.Instance.Owns(element) ? element : Element.None;
            }
        }

        public static void Enchant(ItemKind kind, Element element) => PlayerPrefs.SetInt("Guild.Element." + kind, (int)element);

        /// <summary>End of the striking edge relative to the hand that holds the weapon.</summary>
        public Vector3 EdgeInHand =>
            Quaternion.Inverse(grab.attachTransform.rotation) * (edgeEnd.position - grab.attachTransform.position);

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            physicsBody = GetComponent<Rigidbody>();
            equipment = GetComponent<Equipment>();
            Kind = equipment.Kind;
            block = new MaterialPropertyBlock();
            grab.activated.AddListener(_ =>
            {
                pressed = true;
                pressedAt = chargeFrom = Time.time;
            });
            grab.deactivated.AddListener(_ =>
            {
                pressed = false;
                releasedAt = Time.time;
                // The trigger of the hammer opens the list of structures; with a mouse there is a key for it.
                if (IsHammer && !DesktopControls.Active && Time.time - pressedAt < TapTime && Time.time - Placement.LastActive > 0.5f) Menus.OpenBuild();
            });
            grab.selectExited.AddListener(_ => pressed = Charged = false);
        }

        /// <summary>Called when the hand lets the weapon go.</summary>
        public void Released() => thrown = !IsHammer && physicsBody.linearVelocity.magnitude > MinThrowSpeed;

        void Update()
        {
            UpdateCharge();
            if (aura == null) return;
            Element element = Element;
            float charge = Charge;
            bool glows = charge > 0.25f;
            aura.enabled = equipment.Shown && (element != Element.None || glows);
            if (!aura.enabled) return;
            Color color = element == Element.None ? Energy : Arsenal.Tint(element);
            color.a = glows ? 0.12f + 0.33f * charge + (Charged ? 0.12f * Mathf.Sin(Time.time * 25f) : 0f) : 0.35f + 0.15f * Mathf.Sin(Time.time * 4f);
            block.SetColor(Tint, color);
            aura.SetPropertyBlock(block);
            if (Charged && Random.value < Time.deltaTime * 40f)
                Fx.Puff(Vector3.Lerp(edgeStart.position, edgeEnd.position, Random.value), Random.insideUnitSphere * 0.4f + Vector3.up * 0.3f, color, 0.05f, 0.4f);
        }

        void UpdateCharge()
        {
            if (Charged)
            {
                if (!pressed && Time.time - releasedAt > ChargeKept) Charged = false;
                return;
            }
            if (!pressed || PlayerBody.Local == null || Time.time - chargeFrom < ChargeTime) return;
            Transform head = Camera.main.transform;
            if (PlayerBody.Local.Energy < Mastery.SuperCost(Kind))
            {
                pressed = false;
                Fx.Number(head.position + head.forward * 1.5f, "Мало энергии: бей врагов", new Color(1f, 0.7f, 0.5f), 0.35f);
                return;
            }
            Charged = true;
            Sfx.Play(Sound.Charge, transform.position);
            Haptics.Pulse(grab, 0.8f, 0.2f);
        }

        /// <summary>Something was struck since this was cleared.</summary>
        public bool Landed { get; set; }

        /// <summary>With a mouse a blow always reaches what is in the sight and close enough.</summary>
        public void Assist(IHittable target, Vector3 point, Vector3 direction, Swing kind)
        {
            if (nextHit.TryGetValue(target, out float time) && Time.time < time) return;
            nextHit[target] = Time.time + Stats.Rehit;
            if (target.Strike(new Blow { Weapon = this, Power = 1f, Direction = direction, Point = point, Swing = kind })) Landed = true;
        }

        void Launch()
        {
            launching = Charged = tracking = false;
            chargeFrom = Time.time;
            if (PlayerBody.Local == null || !PlayerBody.Local.SpendEnergy(Mastery.SuperCost(Kind))) return;
            Haptics.Pulse(grab, 1f, 0.3f);
            Supers.Launch(Kind, Damage * Stats.SuperPower, Element);
        }

        void FixedUpdate()
        {
            if (thrown && physicsBody.linearVelocity.magnitude < 2f) thrown = false;
            if (!grab.isSelected && !thrown)
            {
                tracking = false;
                nextHit.Clear();
                return;
            }

            // The weapon follows the hand one physics step later, so the end of a windup may still be on its way.
            bool sharp = thrown || (armed && !Harmless);
            armed = !Harmless;
            for (int i = 0; i < Samples; i++)
            {
                Vector3 point = Vector3.Lerp(edgeStart.position, edgeEnd.position, i / (Samples - 1f));
                if (tracking && sharp) Sweep(previous[i], point, i == Samples - 1);
                previous[i] = point;
            }
            tracking = true;
            if (launching) Launch();
        }

        void Sweep(Vector3 from, Vector3 to, bool tip)
        {
            Vector3 path = to - from;
            float speed = path.magnitude / Time.fixedDeltaTime;
            if (speed < MinSpeed || path.magnitude > TeleportDistance) return;
            if (tip && speed > LaunchSpeed && !thrown)
            {
                if (Charged) launching = true;
                else chargeFrom = Time.time; // energy gathers only in a calm weapon
            }
            if (tip && speed > WhooshSpeed && Time.time > whooshAt)
            {
                whooshAt = Time.time + 0.35f;
                Sfx.Play(Sound.Swing, to, Mathf.Clamp01(speed / 12f));
            }

            int count = Physics.SphereCastNonAlloc(from, edgeRadius, path.normalized, Hits, path.magnitude,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var target = Hits[i].collider.GetComponentInParent<IHittable>();
                if (target == null || (nextHit.TryGetValue(target, out float time) && Time.time < time)) continue;
                nextHit[target] = Time.time + Stats.Rehit;
                Vector3 forward = Camera.main != null ? Camera.main.transform.forward : transform.forward;
                var blow = new Blow
                {
                    Weapon = this, Power = thrown ? 1.4f : Mathf.Clamp01(speed / Stats.FullPowerSpeed), Direction = path.normalized,
                    Point = Hits[i].distance > 0f ? Hits[i].point : from,
                    Swing = thrown ? Swing.Thrust : Chosen ?? Arsenal.Classify(path, edgeEnd.position - edgeStart.position, forward),
                };
                if (!target.Strike(blow)) continue;
                Landed = true;
                Haptics.Pulse(grab, 0.3f + 0.7f * Mathf.Min(1f, blow.Power), 0.12f);
                if (!thrown) continue;
                // A thrown weapon stops in the first target and then returns to the belt.
                thrown = false;
                physicsBody.linearVelocity = Vector3.up;
                return;
            }
        }
    }
}
