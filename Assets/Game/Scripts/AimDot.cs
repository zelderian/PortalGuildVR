using UnityEngine;

namespace Guild
{
    /// <summary>Dot on the spot a spell or an arrow will hit. Same apparent size at any distance, bigger and brighter on an enemy.</summary>
    public class AimDot : MonoBehaviour
    {
        const float Range = 30f;
        const float MinDistance = 1.5f; // closer targets would turn the shot sideways
        const float Size = 0.012f;      // metres per metre of distance
        const int IgnoredLayers = (1 << 8) | (1 << 9); // player and items

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Idle = Color.white, OnEnemy = new Color(1f, 0.15f, 0.1f);

        Renderer dot;
        MaterialPropertyBlock colors;

        public bool HasEnemy { get; private set; }

        public static AimDot Create()
        {
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Aim Dot";
            Destroy(ball.GetComponent<Collider>());
            var aim = ball.AddComponent<AimDot>();
            aim.dot = ball.GetComponent<Renderer>();
            aim.dot.sharedMaterial = Fx.Glow;
            aim.dot.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aim.colors = new MaterialPropertyBlock();
            ball.SetActive(false);
            return aim;
        }

        /// <summary>Point under the player's gaze. Spells fly exactly there.</summary>
        public static Vector3 Target(Vector3 from, Vector3 direction, out Enemy enemy)
        {
            enemy = null;
            if (!Physics.Raycast(from, direction, out RaycastHit hit, Range, ~IgnoredLayers, QueryTriggerInteraction.Ignore))
                return from + direction * Range;
            enemy = hit.collider.GetComponentInParent<Enemy>();
            return from + direction * Mathf.Max(hit.distance, MinDistance);
        }

        public void Show(Vector3 from, Vector3 direction)
        {
            gameObject.SetActive(true);
            Vector3 target = Target(from, direction, out Enemy enemy);
            HasEnemy = enemy != null && !enemy.IsDead;
            transform.position = target;
            transform.localScale = Vector3.one * (Vector3.Distance(from, target) * Size * (HasEnemy ? 1.6f : 1f));
            colors.SetColor(BaseColor, HasEnemy ? OnEnemy : Idle);
            dot.SetPropertyBlock(colors);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
