using UnityEngine;

namespace Guild
{
    /// <summary>Walking with a mouse: the body gathers speed and stops softly, jumps, slides down steep rocks, the head bobs with the steps.</summary>
    public class Stride
    {
        static float Run => SkillTree.Has("legs") ? 6.7f : 6f;
        const float Walk = 3.2f, Gravity = 19f, JumpSpeed = 6.2f;

        readonly CharacterController body;
        Vector3 velocity;
        float fall, phase, sway, dip, dipSpeed, lag, lastY, air, jumpAsked = -1f, groundedAt;

        public Stride(CharacterController body)
        {
            this.body = body;
            lastY = body.transform.position.y;
        }

        /// <summary>Where the eyes and the hands are shifted by the steps.</summary>
        public Vector3 Bob { get; private set; }
        public float Tilt { get; private set; }
        public bool Running { get; private set; }
        public float Speed => velocity.magnitude;
        public bool Grounded => Time.time - groundedAt < 0.12f;

        public void Jump() => jumpAsked = Time.time;

        /// <param name="wish">Where to go in the space of the world, up to 1 long.</param>
        /// <param name="slow">Share of the usual speed.</param>
        public void Update(Vector3 wish, bool run, bool back, float slow)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !body.enabled) return;
            Vector3 foot = body.transform.position;
            bool dungeon = Places.Instance != null && Places.Instance.InDungeon(foot);
            float depth = dungeon ? 0f : Relief.Sea - foot.y;
            if (depth > 0.2f) slow *= Mathf.Lerp(1f, 0.5f, depth / 1.2f);
            Running = run && !back && slow > 0.8f && wish != Vector3.zero;
            Vector3 target = wish * ((Running ? Run : Walk) * (back ? 0.75f : 1f) * slow);

            if (body.isGrounded) groundedAt = Time.time;
            // Feet push well, the air does not.
            float push = Grounded ? target.sqrMagnitude < velocity.sqrMagnitude ? 24f : 17f : 5f;
            velocity = Vector3.MoveTowards(velocity, target, push * dt);

            if (body.isGrounded && fall < 0f)
            {
                if (fall < -5f)
                {
                    dipSpeed = Mathf.Max(fall * 0.16f, -1.8f);
                    Sfx.Play(Sound.Step, foot, 0.8f);
                }
                fall = -3f; // keeps the feet on the ground going downhill
            }
            else fall -= Gravity * dt;
            if (Time.time - jumpAsked < 0.15f && Grounded && slow > 0.3f)
            {
                jumpAsked = -1f;
                groundedAt = -1f;
                fall = JumpSpeed;
                Sfx.Play(Sound.Step, foot, 0.5f);
            }
            Vector3 was = body.transform.position;
            body.Move((velocity + Vector3.up * fall) * dt);
            Vector3 now = body.transform.position;
            if (fall > 0f && now.y - was.y < fall * dt * 0.3f) fall = 0f; // the ceiling
            float real = Victims.Flat(now - was).magnitude / dt;
            if (real < velocity.magnitude * 0.6f) velocity = Vector3.ClampMagnitude(velocity, Mathf.Max(0.8f, real)); // a wall

            // Steps.
            bool steps = Grounded && real > 0.6f;
            sway = Mathf.MoveTowards(sway, steps ? 1f : 0f, dt * 5f);
            float stride = Running ? 2.5f : 1.55f; // metres for two steps
            float before = phase;
            if (steps) phase += Mathf.Min(real, 8f) * dt / stride;
            if (steps && Mathf.FloorToInt(phase * 2f) != Mathf.FloorToInt(before * 2f)) Sfx.Play(Sound.Step, foot, Running ? 0.4f : 0.22f);
            float big = sway * (Running ? 0.042f : 0.022f), angle = phase * Mathf.PI * 2f;
            // Landing pushes the knees.
            dipSpeed += (-dip * 130f - dipSpeed * 16f) * dt;
            dip = Mathf.Clamp(dip + dipSpeed * dt, -0.22f, 0.05f);
            // Stairs and stones do not shake the eyes.
            float rise = now.y - lastY;
            lastY = now.y;
            lag = Mathf.Abs(rise) > 1f || !Grounded ? Mathf.MoveTowards(lag, 0f, dt * 2f) : Mathf.Clamp(lag - rise, -0.35f, 0.35f);
            lag = Mathf.Lerp(lag, 0f, 1f - Mathf.Exp(-14f * dt));
            Bob = new Vector3(Mathf.Cos(angle) * big * 0.6f, -Mathf.Abs(Mathf.Sin(angle)) * big + big * 0.5f + dip + lag, 0f);
            Tilt = Mathf.Cos(angle) * sway * (Running ? 0.45f : 0.2f);
        }

        public void Stop()
        {
            velocity = Vector3.zero;
            fall = 0f;
            lastY = body.transform.position.y;
            lag = 0f;
        }
    }
}
