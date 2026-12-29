using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Arrow, fireball or enemy shot. Flies on every computer, but only one copy deals damage:
    /// the shooter's for players, the host's for mobs and towers.
    /// </summary>
    public class Missile : MonoBehaviour
    {
        enum Side { Nobody, Enemies, Victims }

        const float Radius = 0.12f, VictimRadius = 0.42f;

        Side side;
        Vector3 velocity;
        float gravity, dieAt, damage, splash, headshot = 1f;
        Hit hit;
        Color color;
        Enemy shooter;

        static Missile Create(Missile prefab, Vector3 from, Vector3 velocity, Color color)
        {
            Missile missile = Instantiate(prefab, from, Quaternion.LookRotation(velocity));
            missile.velocity = velocity;
            missile.color = color;
            missile.dieAt = Time.time + 4f;
            foreach (Renderer part in missile.GetComponentsInChildren<Renderer>())
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", color);
                part.SetPropertyBlock(block);
            }
            return missile;
        }

        /// <summary>Harmless copy for the eyes.</summary>
        public static void Show(Missile prefab, Vector3 from, Vector3 velocity, Color color, float gravity = 0f) =>
            Create(prefab, from, velocity, color).gravity = gravity;

        public static void AtEnemies(Missile prefab, Vector3 from, Vector3 velocity, Color color, Hit hit, float splash = 0f, float headshot = 1f, float gravity = 0f)
        {
            Missile missile = Create(prefab, from, velocity, color);
            missile.side = Side.Enemies;
            missile.hit = hit;
            missile.splash = splash;
            missile.headshot = headshot;
            missile.gravity = gravity;
        }

        /// <summary>Host only.</summary>
        public static void AtVictims(Vector3 from, Vector3 velocity, Color color, float damage, Enemy shooter)
        {
            Missile missile = Create(Fx.Ball, from, velocity, color);
            missile.side = Side.Victims;
            missile.damage = damage;
            missile.shooter = shooter;
        }

        void Update()
        {
            if (Time.time > dieAt)
            {
                Destroy(gameObject);
                return;
            }
            velocity += Vector3.down * (gravity * Time.deltaTime);
            Vector3 step = velocity * Time.deltaTime;
            Vector3 from = transform.position;

            if (side == Side.Victims && HitVictim(from, from + step)) return;
            int mask = side == Side.Victims ? Victims.WorldMask : Victims.WorldMask | Victims.EnemyMask;
            if (Physics.SphereCast(from, Radius, step.normalized, out RaycastHit surface, step.magnitude, mask, QueryTriggerInteraction.Ignore))
            {
                Land(surface);
                return;
            }
            transform.SetPositionAndRotation(from + step, Quaternion.LookRotation(velocity));
            if (Random.value < Time.deltaTime * 30f) Fx.Puff(from, Vector3.zero, color, 0.05f, 0.3f);
        }

        void Land(RaycastHit surface)
        {
            Fx.Burst(surface.point, color, splash > 0f ? 30 : 8, splash > 0f ? 4f : 2f);
            if (splash > 0f)
            {
                Sfx.Play(Sound.Explosion, surface.point, 0.7f);
                Fx.Ring(surface.point, color, splash, 0.3f);
            }
            var enemy = surface.collider.GetComponentInParent<Enemy>();
            var post = enemy == null && side == Side.Enemies ? surface.collider.GetComponentInParent<StructureView>() : null;
            if (post != null && post.Data.Built && post.Data.Type == Structure.Target) Training.Shot(post.transform, surface.point, hit.Magic);
            if (side == Side.Enemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    Hit direct = hit;
                    bool head = headshot > 1f && surface.point.y > enemy.HeadHeight;
                    if (head)
                    {
                        direct.Damage *= headshot;
                        Fx.Number(surface.point + Vector3.up * 0.3f, "В голову!", new Color(1f, 0.8f, 0.2f));
                    }
                    enemy.HitRpc(direct);
                }
                if (splash > 0f)
                    foreach (Enemy other in Enemy.All)
                        if (other != enemy && !other.IsDead && Vector3.Distance(other.Chest, surface.point) < splash)
                        {
                            Hit part = hit;
                            part.Damage *= 0.5f;
                            part.Push = Victims.Flat(other.Chest - surface.point).normalized * 4f;
                            other.HitRpc(part);
                        }
            }
            Destroy(gameObject);
        }

        bool HitVictim(Vector3 from, Vector3 to)
        {
            if (RuneShield.Blocks(from, to))
            {
                Fx.Burst(from, new Color(0.4f, 0.8f, 1f));
                Destroy(gameObject);
                return true;
            }
            foreach (IVictim victim in Victims.All)
            {
                if (!victim.Targetable || Victims.DistanceToSegment(victim.Chest, from, to) > VictimRadius) continue;
                float passed = damage;
                if (victim is NetworkPlayer player)
                {
                    float stopped = player.GuardAgainst(from - velocity.normalized);
                    if (stopped > 0f) player.BlockedRpc(false);
                    passed *= 1f - stopped;
                }
                if (passed > 0.5f) victim.TakeHit(passed);
                if (shooter != null) shooter.Drained(passed);
                Destroy(gameObject);
                return true;
            }
            return false;
        }
    }
}
