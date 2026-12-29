using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Body with a skeleton. States of the controller have fixed names and no transitions between them:
    /// this script decides what is played. Steps always match the real speed.
    /// </summary>
    public class Rig : Puppet
    {
        static readonly int SpeedId = Animator.StringToHash("Speed"), PaceId = Animator.StringToHash("Pace"), WindId = Animator.StringToHash("Wind");
        static readonly int Move = Animator.StringToHash("Move"), WindState = Animator.StringToHash("Windup"), StrikeState = Animator.StringToHash("Strike"), Stun = Animator.StringToHash("Stun"),
            Lying = Animator.StringToHash("Down"), Death = Animator.StringToHash("Death"), Hit = Animator.StringToHash("Hit"), Aim = Animator.StringToHash("Aim"),
            Chop = Animator.StringToHash("Chop"), Kneel = Animator.StringToHash("Kneel"), Gather = Animator.StringToHash("Gather");
        static readonly int Tint = Shader.PropertyToID("_Tint"), Base = Shader.PropertyToID("_BaseColor"), Flash = Shader.PropertyToID("_Flash");

        [SerializeField] Animator animator;
        [SerializeField] float unit = 1f;       // size of the model compared to a person, steps are longer with it
        [SerializeField] float runSpeed = 5f;   // the fastest clip, metres per second for a person
        [SerializeField] float peak = 0.14f;    // share of the blow clip when the hand is drawn back
        [SerializeField] float strikeFrom, strikeTime = 0.6f; // seconds of the blow clip after it
        [SerializeField] float hover;

        Renderer[] parts;
        MaterialPropertyBlock textured, painted;
        Color lastTint = Color.clear, lastFlash = Color.clear;
        Vector3 lastPosition, rest;
        float speed, wind, strikeUntil, hitUntil, shift;
        int playing;

        public Animator Animator => animator;

        protected override void Awake()
        {
            parts = GetComponentsInChildren<Renderer>(true);
            textured = new MaterialPropertyBlock();
            painted = new MaterialPropertyBlock();
            lastPosition = transform.position;
            rest = animator.transform.localPosition;
            shift = Random.value * 10f;
        }

        void OnEnable()
        {
            // The animator forgets its state when the object is switched off.
            playing = 0;
            lastPosition = transform.position;
        }

        public override void Strike() => strikeUntil = Time.time + strikeTime;

        public override void Flinch()
        {
            if (!Windup && Time.time > strikeUntil) hitUntil = Time.time + 0.28f;
        }

        public override void Paint(Color tint, Color flash)
        {
            if (tint == lastTint && flash == lastFlash) return;
            lastTint = tint;
            lastFlash = flash;
            textured.SetColor(Tint, tint);
            textured.SetColor(Flash, flash);
            painted.SetColor(Base, tint);
            painted.SetColor(Flash, flash);
            foreach (Renderer part in parts)
                if (part != null && part.sharedMaterial != null) part.SetPropertyBlock(part.sharedMaterial.HasProperty(Tint) ? textured : painted);
        }

        public override void Show(bool visible)
        {
            foreach (Renderer part in parts) part.enabled = visible;
        }

        protected override void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 moved = Victims.Flat(transform.position - lastPosition);
            lastPosition = transform.position;
            float now = moved.magnitude > 2f ? 0f : moved.magnitude / dt / (transform.lossyScale.y * unit);
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-9f * dt));
            animator.SetFloat(SpeedId, Mathf.Min(speed, runSpeed));
            animator.SetFloat(PaceId, Mathf.Max(1f, speed / runSpeed));
            wind = Windup ? Mathf.MoveTowards(wind, 1f, dt * 2.6f) : Time.time < strikeUntil ? 1f : 0f;
            animator.SetFloat(WindId, Mathf.Sin(wind * Mathf.PI / 2f) * peak);
            if (hover > 0f) animator.transform.localPosition = rest + Vector3.up * (hover + Mathf.Sin(Time.time * 2.2f + shift) * hover * 0.35f);

            if (Down) Play(Lying, 0.35f);
            else if (Stunned) Play(Stun, 0.12f);
            else if (Windup) Play(WindState, 0.1f);
            else if (Time.time < strikeUntil) Play(StrikeState, 0.04f, strikeFrom);
            else if (Time.time < hitUntil) Play(Hit, 0.06f);
            else if (Working) Play(Labor == Task.Chop ? Chop : Labor == Task.Kneel ? Kneel : Gather, 0.25f);
            else if (Aiming && speed < 0.5f) Play(Aim, 0.15f);
            else Play(Move, 0.2f);
        }

        void Play(int state, float fade, float from = 0f)
        {
            if (playing == state || !animator.isActiveAndEnabled) return;
            animator.CrossFadeInFixedTime(state, playing == 0 ? 0f : fade, 0, state == Move ? shift : from);
            playing = state;
        }

        public override void Collapse(Vector3 push)
        {
            transform.SetParent(null, true);
            enabled = false;
            // Falls away from the blow.
            Vector3 away = Victims.Flat(push);
            if (away.sqrMagnitude > 0.01f && !animator.avatar) transform.rotation = Quaternion.LookRotation(-away);
            animator.transform.localPosition = rest;
            animator.CrossFadeInFixedTime(Death, 0.08f, 0, 0f);
            gameObject.AddComponent<Corpse>().Lie();
        }
    }
}
