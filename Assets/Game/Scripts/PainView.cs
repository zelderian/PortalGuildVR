using UnityEngine;

namespace Guild
{
    /// <summary>Red veil in front of the eyes after a wound and at low health.</summary>
    public class PainView : MonoBehaviour
    {
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        [SerializeField] Renderer veil;

        MaterialPropertyBlock block;
        float pain;

        void Start()
        {
            block = new MaterialPropertyBlock();
            PlayerBody.Local.Health.Damaged += amount => pain = Mathf.Min(0.5f, pain + 0.1f + amount * 0.01f);
        }

        void Update()
        {
            pain = Mathf.MoveTowards(pain, 0f, Time.deltaTime * 0.8f);
            Health health = PlayerBody.Local.Health;
            float low = health.Current < health.Max * 0.3f ? 0.08f + 0.04f * Mathf.Sin(Time.time * 5f) : 0f;
            float alpha = Mathf.Max(pain, low);
            veil.enabled = alpha > 0.01f;
            block.SetColor(Tint, new Color(0.6f, 0f, 0f, alpha));
            veil.SetPropertyBlock(block);
        }
    }
}
