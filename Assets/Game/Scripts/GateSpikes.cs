using UnityEngine;

namespace Guild
{
    /// <summary>Palisade gate: breach mobs that pass it are hurt by spikes. Works on the host.</summary>
    public class GateSpikes : MonoBehaviour
    {
        const float Pause = 0.6f;

        [SerializeField] Vector3 size = new Vector3(6f, 3f, 1.6f);

        float nextTick;

        void Update()
        {
            World world = World.Instance;
            if (world == null || !world.IsServer || Time.time < nextTick) return;
            nextTick = Time.time + Pause;
            int level = world.LevelOf(Building.Walls);
            if (level == 0) return;
            foreach (Enemy enemy in Enemy.All.ToArray())
            {
                Vector3 local = transform.InverseTransformPoint(enemy.transform.position);
                if (!enemy.IsDead && Mathf.Abs(local.x) < size.x / 2f && Mathf.Abs(local.z) < size.z / 2f) enemy.Damage(6f * level);
            }
        }
    }
}
