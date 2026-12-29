using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Body of a player: legs walk by themselves, the hands reach for the real hands of the player.
    /// Friends see the whole body. With a mouse you also see your own, without the head.
    /// </summary>
    public class PlayerLook : MonoBehaviour
    {
        const float EyeHeight = 1.65f, RunSpeed = 5.6f;
        static readonly int SpeedId = Animator.StringToHash("Speed"), PaceId = Animator.StringToHash("Pace");

        public Animator animator;
        public Transform gripLeft, gripRight; // where a held item sits, children of the hands

        class Arm
        {
            public Transform shoulder, elbow, hand;
            public Vector3 grip;
            public Quaternion turn;
            public float weight;
        }

        Arm left, right;
        Transform skull;
        Vector3 last, flow;
        float yaw, steps, floor;
        bool placed;

        /// <summary>Steps are heard from here, not from the controls.</summary>
        public bool Loud { get; set; }

        void Awake()
        {
            skull = animator.GetBoneTransform(HumanBodyBones.Head);
            left = Make(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, gripLeft);
            right = Make(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, gripRight);
        }

        Arm Make(HumanBodyBones shoulder, HumanBodyBones elbow, HumanBodyBones hand, Transform grip)
        {
            Transform wrist = animator.GetBoneTransform(hand);
            return new Arm
            {
                shoulder = animator.GetBoneTransform(shoulder), elbow = animator.GetBoneTransform(elbow), hand = wrist,
                grip = Quaternion.Inverse(wrist.rotation) * (grip.position - wrist.position), turn = Quaternion.Inverse(wrist.rotation) * grip.rotation,
            };
        }

        public void HideHead()
        {
            skull.localScale = Vector3.one * 0.0001f;
        }

        /// <summary>Called every frame before the animation.</summary>
        /// <param name="behind">How far the body stands behind the eyes.</param>
        public void Walk(Vector3 head, Quaternion look, float behind)
        {
            float dt = Time.deltaTime;
            Vector3 ahead = Victims.Flat(look * (Vector3.Dot(look * Vector3.forward, Vector3.up) > 0.7f ? Vector3.down : Vector3.Dot(look * Vector3.forward, Vector3.down) > 0.7f ? Vector3.up : Vector3.forward)).normalized;
            float facing = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            bool jump = !placed || (head - last).sqrMagnitude > 9f;
            Vector3 moved = jump || dt <= 0f ? Vector3.zero : Victims.Flat(head - last) / dt;
            last = head;
            flow = Vector3.Lerp(flow, moved, 1f - Mathf.Exp(-12f * dt));
            float speed = flow.magnitude;

            // Walking sideways turns the hips, walking back plays the steps backwards.
            float target = facing, pace = 1f;
            if (speed > 0.5f)
            {
                float side = Mathf.DeltaAngle(facing, Mathf.Atan2(flow.x, flow.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(side) > 100f)
                {
                    side = Mathf.DeltaAngle(180f, side);
                    pace = -1f;
                }
                target = facing + Mathf.Clamp(side, -55f, 55f);
                yaw = Mathf.LerpAngle(yaw, target, 1f - Mathf.Exp(-10f * dt));
            }
            else if (Mathf.Abs(Mathf.DeltaAngle(yaw, facing)) > 35f) yaw = Mathf.LerpAngle(yaw, facing, 1f - Mathf.Exp(-7f * dt));
            if (jump) yaw = facing;
            placed = true;

            float ground = Physics.Raycast(head, Vector3.down, out RaycastHit hit, 2.6f, Victims.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point.y : head.y - EyeHeight;
            floor = jump ? ground : Mathf.Lerp(floor, ground, 1f - Mathf.Exp(-18f * dt));
            if (head.y - floor > 1.95f) floor = head.y - EyeHeight; // in the air
            Vector3 place = head - ahead * behind;
            place.y = floor;
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            animator.SetFloat(SpeedId, Mathf.Min(speed, RunSpeed));
            animator.SetFloat(PaceId, pace * Mathf.Max(1f, speed / RunSpeed));

            if (!Loud) return;
            steps += speed * dt;
            float stride = speed > 4f ? 1.35f : 0.8f;
            if (steps < stride) return;
            steps = 0f;
            Sfx.Play(Sound.Step, place, 0.3f);
        }

        /// <summary>Called after the animation: bends the arm so that the fist takes the item.</summary>
        public void Reach(bool rightHand, bool on, Vector3 item, Quaternion turn)
        {
            Arm arm = rightHand ? right : left;
            arm.weight = Mathf.MoveTowards(arm.weight, on ? 1f : 0f, Time.deltaTime * 6f);
            if (arm.weight <= 0f) return;
            Quaternion wrist = turn * Quaternion.Inverse(arm.turn);
            Vector3 goal = item - wrist * arm.grip;
            if (!on) (goal, wrist) = (arm.hand.position, arm.hand.rotation);
            goal = Vector3.Lerp(arm.hand.position, goal, arm.weight);
            wrist = Quaternion.Slerp(arm.hand.rotation, wrist, arm.weight);

            Vector3 from = arm.shoulder.position;
            float upper = (arm.elbow.position - from).magnitude, lower = (arm.hand.position - arm.elbow.position).magnitude;
            Vector3 to = goal - from;
            float far = Mathf.Clamp(to.magnitude, 0.05f, (upper + lower) * 0.999f);
            Vector3 way = to.normalized;
            // The elbow looks down and to the side.
            Vector3 hint = transform.TransformDirection(new Vector3(rightHand ? 0.45f : -0.45f, -1f, -0.35f));
            Vector3 bend = Vector3.ProjectOnPlane(hint, way).normalized;
            float cos = Mathf.Clamp((upper * upper + far * far - lower * lower) / (2f * upper * far), -1f, 1f);
            Vector3 elbow = from + (way * cos + bend * Mathf.Sqrt(1f - cos * cos)) * upper;
            arm.shoulder.rotation = Quaternion.FromToRotation(arm.elbow.position - from, elbow - from) * arm.shoulder.rotation;
            arm.elbow.rotation = Quaternion.FromToRotation(arm.hand.position - arm.elbow.position, goal - arm.elbow.position) * arm.elbow.rotation;
            arm.hand.SetPositionAndRotation(goal, wrist);
        }
    }
}
