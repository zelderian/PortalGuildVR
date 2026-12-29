using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Animates a body made of separate parts by code: steps, swings, stagger, falling.
    /// Pivots are at shoulders and hips; arms hang down at zero rotation.
    /// </summary>
    public class Puppet : MonoBehaviour
    {
        public Transform body, head, armLeft, armRight, legLeft, legRight;
        public bool fourLegs, flies, hops;
        public float stride = 0.9f;

        static readonly int Flash = Shader.PropertyToID("_Flash"), Tint = Shader.PropertyToID("_BaseColor");
        const float StrikeTime = 0.22f;

        Renderer[] parts;
        MaterialPropertyBlock block;
        Vector3 lastPosition, bodyRest;
        float phase, speed, strikeAt = -10f, wind, lean;
        bool struck;

        public enum Task { Chop, Kneel, Gather }

        /// <summary>What the hands do while Working. Only skeletal bodies show the difference.</summary>
        public Task Labor { get; set; }
        public bool Windup { get; set; }
        public bool Stunned { get; set; }
        public bool Down { get; set; }
        public bool Working { get; set; }
        public bool Aiming { get; set; }

        protected virtual void Awake()
        {
            parts = GetComponentsInChildren<MeshRenderer>(true);
            block = new MaterialPropertyBlock();
            bodyRest = body.localPosition;
            lastPosition = transform.position;
            phase = Random.value * 10f;
        }

        public virtual void Strike() => strikeAt = Time.time;

        /// <summary>A short start from pain.</summary>
        public virtual void Flinch() { }

        public virtual void Paint(Color tint, Color flash)
        {
            block.SetColor(Tint, tint);
            block.SetColor(Flash, flash);
            foreach (Renderer part in parts) part.SetPropertyBlock(block);
        }

        public virtual void Show(bool visible)
        {
            foreach (Renderer part in parts) part.enabled = visible;
        }

        protected virtual void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float scale = transform.lossyScale.y;
            Vector3 moved = Victims.Flat(transform.position - lastPosition);
            lastPosition = transform.position;
            float now = moved.magnitude > 2f ? 0f : moved.magnitude / dt / scale;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-10f * dt));
            phase += (speed / stride * Mathf.PI + 1.5f) * dt;

            float walk = Mathf.Clamp01(speed / 1.5f);
            float step = Mathf.Sin(phase) * 38f * walk;
            float breath = Mathf.Sin(Time.time * 2f + phase * 0.01f);

            wind = Mathf.MoveTowards(wind, Windup ? 1f : 0f, dt * 5f);
            float strike = Mathf.Clamp01((Time.time - strikeAt) / StrikeTime);
            lean = Mathf.Lerp(lean, Down ? 85f : Stunned ? 18f : 0f, 1f - Mathf.Exp(-8f * dt));

            float bob = flies ? Mathf.Sin(Time.time * 2.5f + phase * 0.01f) * 0.08f + 0.25f : Mathf.Abs(Mathf.Cos(phase)) * 0.05f * walk + breath * 0.008f;
            if (hops)
            {
                // Jelly: jumps instead of steps, flattens on landing and before a blow.
                float jump = Mathf.Abs(Mathf.Sin(phase * 0.5f)) * walk, flat = 1f + breath * 0.04f - jump * 0.12f + wind * 0.25f;
                bob = jump * 0.45f;
                body.localScale = new Vector3(flat, 2f - flat, flat);
            }
            body.localPosition = bodyRest + Vector3.up * (Down ? -0.5f : bob);
            float sway = Stunned ? Mathf.Sin(Time.time * 9f) * 10f : 0f;
            body.localRotation = Quaternion.Euler(lean + walk * 8f - wind * 10f + (1f - strike) * 25f, 0f, sway);
            if (head != null) head.localRotation = Quaternion.Euler(breath * 3f - walk * 6f, Stunned ? Mathf.Sin(Time.time * 5f) * 25f : 0f, 0f);

            // Right arm: raised back while winding up, then a fast cut down.
            float right = -step;
            if (Working) right = -70f + Mathf.Sin(Time.time * 5f) * 55f;
            if (Aiming) right = -85f;
            if (wind > 0f) right = Mathf.Lerp(right, -165f, wind);
            if (strike < 1f) right = Mathf.Lerp(-165f, -20f, strike * strike);
            float left = Aiming ? -85f : Working ? -55f + Mathf.Sin(Time.time * 5f) * 30f : step;
            if (wind > 0f && fourLegs) left = right;
            Turn(armRight, right);
            Turn(armLeft, left);
            Turn(legLeft, fourLegs ? step : -step);
            Turn(legRight, fourLegs ? -step : step);
        }

        static void Turn(Transform part, float angle)
        {
            if (part != null) part.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        /// <summary>Leaves a falling body behind after the creature itself is gone.</summary>
        public virtual void Collapse(Vector3 push)
        {
            transform.SetParent(null, true);
            enabled = false;
            gameObject.AddComponent<Corpse>().Fall(push);
        }
    }

    /// <summary>Falls on its back, sinks into the ground and disappears.</summary>
    public class Corpse : MonoBehaviour
    {
        const float FallTime = 0.45f, LieTime = 1.6f, SinkTime = 1.2f;

        Vector3 from, push;
        Quaternion start, end;
        float age;
        bool lies;

        /// <summary>The body has its own animation of death: only sinks.</summary>
        public void Lie()
        {
            lies = true;
            from = transform.position;
        }

        public void Fall(Vector3 direction)
        {
            from = transform.position;
            push = Victims.Flat(direction);
            if (push.sqrMagnitude < 0.01f) push = -transform.forward;
            start = transform.rotation;
            Vector3 axis = Vector3.Cross(Vector3.up, push.normalized);
            end = Quaternion.AngleAxis(88f, axis) * start;
        }

        void Update()
        {
            age += Time.deltaTime;
            float fall = Mathf.Clamp01(age / FallTime);
            float sink = Mathf.Clamp01((age - LieTime * (lies ? 2.5f : 1f)) / SinkTime);
            if (lies)
            {
                transform.position = from + Vector3.down * (sink * sink * 0.8f);
                if (sink >= 1f) Destroy(gameObject);
                return;
            }
            transform.SetPositionAndRotation(
                from + push.normalized * (fall * 0.5f) + Vector3.down * (sink * 0.8f) + Vector3.up * (0.15f * fall),
                Quaternion.Slerp(start, end, fall * fall));
            if (sink >= 1f) Destroy(gameObject);
        }
    }
}
