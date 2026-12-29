using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>Shoots at once when the trigger is released, then needs time to load. A long press makes the bolt explosive.</summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Equipment))]
    public class Crossbow : MonoBehaviour
    {
        const float Reload = 1.4f, ChargeTime = 0.8f, Speed = 45f, Gravity = 1.5f;

        [SerializeField] Transform muzzle;
        [SerializeField] GameObject bolt;

        XRGrabInteractable grab;
        AimDot aim;
        float readyAt, pressedAt = -1f;
        bool full;

        public bool Loaded => Time.time >= readyAt;
        public float Charge => pressedAt < 0f || !Loaded ? 0f : Mathf.Clamp01((Time.time - pressedAt) / ChargeTime);

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(_ =>
            {
                pressedAt = Time.time;
                full = false;
                if (!Loaded) Sfx.Play(Sound.Button, transform.position);
            });
            grab.deactivated.AddListener(_ => Shoot());
            grab.selectExited.AddListener(_ => pressedAt = -1f);
        }

        void Start() => aim = AimDot.Create();

        void OnDestroy()
        {
            if (aim != null) Destroy(aim.gameObject);
        }

        Vector3 Direction => DesktopControls.Aim(muzzle.position, muzzle.forward, Speed, Gravity);

        void Update()
        {
            bool loaded = Loaded;
            if (bolt.activeSelf != loaded)
            {
                bolt.SetActive(loaded);
                if (loaded && grab.isSelected) Sfx.Play(Sound.BowDraw, transform.position);
            }
            if (Charge < 1f || full) return;
            full = true;
            if (PlayerBody.Local != null && PlayerBody.Local.Energy >= Mastery.SuperCost(ItemKind.Crossbow)) Sfx.Play(Sound.Charge, transform.position);
        }

        void LateUpdate()
        {
            if (grab.isSelected && Loaded && !DesktopControls.Crosshair) aim.Show(muzzle.position, muzzle.forward);
            else aim.Hide();
        }

        void Shoot()
        {
            if (pressedAt < 0f || !Loaded || !grab.isSelected) return;
            bool super = Charge >= 1f && PlayerBody.Local != null && PlayerBody.Local.SpendEnergy(Mastery.SuperCost(ItemKind.Crossbow));
            pressedAt = -1f;
            readyAt = Time.time + Reload;
            Haptics.Pulse(grab, 0.8f, 0.12f);
            float damage = Arsenal.Stats(ItemKind.Crossbow).Damage;
            damage *= World.Power(ItemKind.Crossbow);
            if (super)
            {
                Supers.Launch(ItemKind.Crossbow, damage * Arsenal.Stats(ItemKind.Crossbow).SuperPower, Element.None);
                return;
            }
            Vector3 direction = Direction, velocity = direction * Speed;
            var hit = new Hit { Damage = damage * PlayerSkills.Bonus(Skill.Archery) * Mastery.Bonus(ItemKind.Crossbow) * SkillTree.Ranged, Push = direction * 3f, From = transform.position, BreaksShield = true };
            Missile.AtEnemies(Fx.Arrow, muzzle.position, velocity, new Color(0.85f, 0.85f, 0.95f), hit, 0f, 2f, Gravity);
            if (NetworkPlayer.Local != null) NetworkPlayer.Local.ArrowRpc(muzzle.position, velocity);
            if (PlayerBody.Local != null) PlayerBody.Local.AddEnergy(5f);
            Sfx.Play(Sound.BowShot, transform.position);
            PlayerSkills.Train(Skill.Archery);
            Mastery.Train(ItemKind.Crossbow);
        }
    }
}
