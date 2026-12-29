using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Spikes that rise from the floor by the shared clock: a short warning, then the blow.
    /// Hurts the local player on every computer and mobs on the host, so mobs can be lured here.
    /// </summary>
    public class SpikeTrap : MonoBehaviour
    {
        const float Period = 4f, Warning = 0.7f, UpTime = 1f, Damage = 15f, MobDamage = 25f;

        [SerializeField] Transform spikes;
        [SerializeField] float halfSize = 1f;
        [SerializeField] float shift;

        readonly List<Enemy> hurt = new List<Enemy>();
        bool playerHurt;

        void Update()
        {
            PlayerBody player = PlayerBody.Local;
            if (player == null || !player.InDungeon || NetworkManager.Singleton == null) return;
            float time = (float)((NetworkManager.Singleton.ServerTime.Time + shift) % Period);
            bool up = time > Period - UpTime, warning = !up && time > Period - UpTime - Warning;
            float height = up ? 0f : warning ? -0.42f : -0.55f;
            spikes.localPosition = Vector3.up * Mathf.MoveTowards(spikes.localPosition.y, height, Time.deltaTime * 5f);
            if (!up)
            {
                playerHurt = false;
                hurt.Clear();
                return;
            }
            if (!playerHurt && Over(player.HeadPosition))
            {
                playerHurt = true;
                player.Health.TakeDamage(Damage);
            }
            if (World.Instance == null || !World.Instance.IsServer) return;
            foreach (Enemy enemy in Enemy.All.ToArray())
                if (!enemy.IsDead && !hurt.Contains(enemy) && Over(enemy.transform.position))
                {
                    hurt.Add(enemy);
                    enemy.Damage(MobDamage);
                }
        }

        bool Over(Vector3 point)
        {
            Vector3 local = point - transform.position;
            return Mathf.Abs(local.x) < halfSize && Mathf.Abs(local.z) < halfSize;
        }
    }
}
