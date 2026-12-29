using UnityEngine;

namespace Guild
{
    /// <summary>Choosing a place for a structure: a see-through model in front of the player, green where it fits.</summary>
    public class Placement : MonoBehaviour
    {
        const float Reach = 7f, SnapRange = 0.9f, WallWidth = 2f;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        Structure type;
        GameObject ghost;
        MaterialPropertyBlock block;
        float yaw;
        bool fits;

        public static Placement Instance { get; private set; }
        public static bool Active => Instance != null && Instance.ghost != null;
        public static float LastActive { get; private set; } = -10f;
        public Structure Type => type;

        /// <summary>Held by the player: after placing, the same thing follows for the next one.</summary>
        public bool Keep { get; set; }
        public bool Fits => fits;

        void Awake()
        {
            Instance = this;
            block = new MaterialPropertyBlock();
        }

        public void Begin(Structure what)
        {
            Cancel();
            Panel.Close();
            type = what;
            ghost = Instantiate(StructureSet.Instance.prefabs[(int)what].blueprint);
            ghost.SetActive(true);
            yaw = Mathf.Round((Camera.main.transform.eulerAngles.y + 180f) / 15f) * 15f;
            Move();
        }

        public void Cancel()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
        }

        public void Turn(float degrees) => yaw = Mathf.Repeat(yaw + degrees, 360f);

        public void Confirm()
        {
            if (ghost == null) return;
            StructureInfo info = Constructions.Info(type);
            Vector3 place = ghost.transform.position;
            if (!fits || !World.Instance.CanPay(info.Cost))
            {
                Sfx.Play(Sound.RuneFail, place);
                Fx.Number(place + Vector3.up * 1.5f, fits ? $"Нужно: {info.Cost}" : "Здесь нет места", new Color(1f, 0.6f, 0.5f), 0.7f);
                return;
            }
            World.Instance.PlaceRpc(type, place, yaw);
            // Walls are built in rows, the rest one by one unless the player asks for more.
            if (!info.Wall && !Keep) Cancel();
        }

        void LateUpdate()
        {
            if (ghost == null) return;
            LastActive = Time.time;
            if (World.Instance == null || PlayerBody.Local == null || PlayerBody.Local.InDungeon) Cancel();
            else Move();
        }

        void Move()
        {
            Transform eye = Camera.main.transform;
            Vector3 level = Victims.Flat(eye.forward);
            // Walk along the look until the ground.
            float distance = 1.5f;
            while (distance < Reach)
            {
                Vector3 point = eye.position + eye.forward * (distance / Mathf.Max(0.05f, level.magnitude));
                if (point.y <= Relief.Height(point.x, point.z)) break;
                distance += 0.1f;
            }
            Vector3 place = Victims.Flat(eye.position + level.normalized * distance);
            if (Constructions.Info(type).Wall) place = Snap(place);
            else place = new Vector3(Mathf.Round(place.x * 2f) / 2f, 0f, Mathf.Round(place.z * 2f) / 2f); // half a metre grid: rows come out even
            place = Relief.At(place);
            ghost.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            fits = Free(type, place, yaw);
            block.SetColor(Tint, fits ? new Color(0.4f, 1f, 0.5f, 0.45f) : new Color(1f, 0.3f, 0.25f, 0.45f));
            foreach (Renderer part in ghost.GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(block);
        }

        /// <summary>The end of the new wall joins the nearest end of another one, at any angle.</summary>
        Vector3 Snap(Vector3 place)
        {
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (WallWidth / 2f), best = place;
            float range = SnapRange;
            foreach (Placed other in World.Instance.Structures)
            {
                if (!Constructions.Info(other.Type).Wall) continue;
                Vector3 half = other.Rotation * Vector3.right * (WallWidth / 2f);
                foreach (float end in new[] { -1f, 1f })
                    foreach (float own in new[] { -1f, 1f })
                    {
                        Vector3 candidate = Victims.Flat(other.Position + half * end + side * own);
                        float distance = (candidate - place).magnitude;
                        if (distance >= range || Victims.Flat(candidate - other.Position).magnitude < 0.5f) continue;
                        range = distance;
                        best = candidate;
                    }
            }
            return best;
        }

        static readonly Collider[] Touched = new Collider[16];

        /// <summary>Checked by the player for the colour and again by the host.</summary>
        public static bool Free(Structure type, Vector3 place, float yaw)
        {
            Places map = Places.Instance;
            StructureInfo info = Constructions.Info(type);
            if (Mathf.Abs(place.x) > Places.Land - 2f || Mathf.Abs(place.z) > Places.Land - 2f) return false;
            if (Far(map.core.position) < 3f || Far(map.home.position) < 1.5f || Far(map.portal.position) < 4f) return false;
            // Places of big buildings stay free, or an upgrade would grow through a wall.
            for (int i = 0; i < map.sites.Length; i++) if (i != Buildings.WallsPlot && Far(map.sites[i].Chest) < 3.1f) return false;
            // A little smaller than the model: neighbours may touch.
            Vector3 half = info.Size * 0.5f * (info.Wall ? 0.8f : 0.95f);
            half.y = info.Size.y * 0.4f;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            if (place.y < Relief.Sea + 0.15f) return false;
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                {
                    Vector3 corner = place + turn * new Vector3(x * half.x, 0f, z * half.z);
                    if (Mathf.Abs(Relief.Height(corner.x, corner.z) - place.y) > 0.75f) return false; // too steep
                }
            int count = Physics.OverlapBoxNonAlloc(place + Vector3.up * (info.Size.y * 0.5f + 0.1f), half, Touched, turn, Victims.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Touched[i] is not MeshCollider) return false; // only the ground is a mesh
            return true;

            float Far(Vector3 other) => Victims.Flat(place - other).magnitude;
        }
    }
}
