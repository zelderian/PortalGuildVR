using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Guild
{
    /// <summary>
    /// Two ways to shoot: pull the string with the other hand, or hold the trigger of the hand with the bow.
    /// The second one is for mouse mode and for playing with one hand. A fully drawn string held a little longer
    /// glows: the shot becomes a rain of arrows.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Equipment))]
    public class Bow : MonoBehaviour
    {
        static float ChargeTime => SkillTree.Has("quick") ? 0.6f : 0.9f;
        const float FullPull = 0.5f, MinPull = 0.25f, Speed = 30f, Gravity = 3f, SuperTime = 0.9f;

        [SerializeField] XRSimpleInteractable stringGrip;
        [SerializeField] LineRenderer stringLine;
        [SerializeField] Transform top, bottom, nock;
        [SerializeField] GameObject arrow;

        XRGrabInteractable grab;
        AimDot aim;
        bool charging, pulling;
        float pull, fullFor;

        public float Pull => pull;

        /// <summary>0..1 after the string is fully drawn.</summary>
        public float Charge => Mathf.Clamp01(fullFor / SuperTime);

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(_ => Draw(true));
            grab.deactivated.AddListener(_ => Shoot());
            grab.selectExited.AddListener(_ => Cancel());
            stringGrip.selectEntered.AddListener(_ => Draw(false));
            stringGrip.selectExited.AddListener(_ => Shoot());
        }

        void Start() => aim = AimDot.Create();

        void OnDestroy()
        {
            if (aim != null) Destroy(aim.gameObject);
        }

        void Draw(bool byTrigger)
        {
            if (!grab.isSelected) return;
            charging = byTrigger;
            pulling = !byTrigger;
            pull = fullFor = 0f;
            Sfx.Play(Sound.BowDraw, transform.position);
        }

        void Cancel()
        {
            charging = pulling = false;
            pull = fullFor = 0f;
        }

        /// <summary>Nock position behind the bow while the string is pulled.</summary>
        Vector3 StringPoint => pulling && stringGrip.isSelected && stringGrip.interactorsSelecting[0] is IXRInteractor hand
            ? hand.transform.position : nock.position - transform.forward * (pull * FullPull);

        Vector3 Direction => pulling && pull > 0.1f ? (transform.position - StringPoint).normalized
            : DesktopControls.Aim(transform.position, transform.forward, Speed * Mathf.Lerp(0.6f, 1f, charging ? pull : 1f), Gravity);

        void Update()
        {
            bool held = grab.isSelected;
            if (stringGrip.enabled != held) stringGrip.enabled = held;
            if (charging) pull = Mathf.Min(1f, pull + Time.deltaTime / ChargeTime);
            else if (pulling) pull = Mathf.Clamp01(Vector3.Distance(StringPoint, nock.position) / FullPull);
            bool ready = (charging || pulling) && pull > 0.9f && PlayerBody.Local != null && PlayerBody.Local.Energy >= Mastery.SuperCost(ItemKind.Bow);
            float before = Charge;
            fullFor = ready ? fullFor + Time.deltaTime : 0f;
            if (before < 1f && Charge >= 1f) Sfx.Play(Sound.Charge, transform.position);
            if (Charge >= 1f) Fx.Puff(StringPoint + Direction * Random.Range(0f, 0.6f), Vector3.up * 0.3f, new Color(1f, 0.85f, 0.35f), 0.04f, 0.3f);
            arrow.SetActive(held && (charging || pulling));
            if (arrow.activeSelf) arrow.transform.SetPositionAndRotation(StringPoint, Quaternion.LookRotation(Direction));
        }

        void LateUpdate()
        {
            stringLine.SetPosition(0, top.position);
            stringLine.SetPosition(1, charging || pulling ? StringPoint : nock.position);
            stringLine.SetPosition(2, bottom.position);
            if (grab.isSelected && !DesktopControls.Crosshair) aim.Show(transform.position, Direction);
            else aim.Hide();
        }

        void Shoot()
        {
            if (!charging && !pulling) return;
            float power = pull;
            bool super = Charge >= 1f;
            Vector3 direction = Direction;
            Cancel();
            if (power < MinPull || !grab.isSelected) return;

            float damage = Arsenal.Stats(ItemKind.Bow).Damage;
            damage *= World.Power(ItemKind.Bow);
            if (super && PlayerBody.Local.SpendEnergy(Mastery.SuperCost(ItemKind.Bow)))
            {
                Haptics.Pulse(grab, 1f, 0.2f);
                Supers.Launch(ItemKind.Bow, damage * Arsenal.Stats(ItemKind.Bow).SuperPower, Element.None);
                return;
            }
            damage *= power * PlayerSkills.Bonus(Skill.Archery) * Mastery.Bonus(ItemKind.Bow) * SkillTree.Ranged;
            if (PlayerBody.Local != null) PlayerBody.Local.AddEnergy(5f * power);
            Mastery.Train(ItemKind.Bow);
            Vector3 velocity = direction * (Speed * Mathf.Lerp(0.6f, 1f, power));
            var hit = new Hit { Damage = damage, Push = direction * (2f * power), From = transform.position };
            Missile.AtEnemies(Fx.Arrow, transform.position + direction * 0.2f, velocity, new Color(0.9f, 0.85f, 0.7f), hit, 0f, 2f, Gravity);
            if (NetworkPlayer.Local != null) NetworkPlayer.Local.ArrowRpc(transform.position, velocity);
            Sfx.Play(Sound.BowShot, transform.position);
            Haptics.Pulse(grab, 0.6f, 0.1f);
            PlayerSkills.Train(Skill.Archery);
        }
    }
}
