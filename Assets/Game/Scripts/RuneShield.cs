using UnityEngine;

namespace Guild
{
    /// <summary>Temporary magic wall that stops enemy strikes passing through it.</summary>
    public class RuneShield : MonoBehaviour
    {
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        [SerializeField] float lifetime = 5f;

        void Start() => Destroy(gameObject, lifetime);

        public static bool Blocks(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            int count = Physics.RaycastNonAlloc(from, path.normalized, Hits, path.magnitude,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<RuneShield>() != null) return true;
            return false;
        }
    }
}
