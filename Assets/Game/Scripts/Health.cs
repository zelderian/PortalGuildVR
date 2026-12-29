using System;
using UnityEngine;

namespace Guild
{
    public class Health : MonoBehaviour
    {
        [SerializeField] float max = 100f;

        public float Max => max;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        public event Action<float> Damaged;
        public event Action Died;

        void Awake() => Current = max;

        public void Restore() => Current = max;

        public void Heal(float amount) => Current = Mathf.Min(max, Current + amount);

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount);
            if (IsDead) Died?.Invoke();
        }
    }
}
