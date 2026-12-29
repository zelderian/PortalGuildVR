using UnityEngine;

namespace Guild
{
    /// <summary>Bar for health or mana in the world. Grows from the left side.</summary>
    public class Meter : MonoBehaviour
    {
        static readonly int Tint = Shader.PropertyToID("_BaseColor");

        [SerializeField] Renderer back;
        [SerializeField] Renderer fill;

        MaterialPropertyBlock block;

        public void Show(float share, Color color)
        {
            block ??= new MaterialPropertyBlock();
            share = Mathf.Clamp01(share);
            fill.transform.localScale = new Vector3(Mathf.Max(0.001f, share), 1f, 1f);
            block.SetColor(Tint, color);
            fill.SetPropertyBlock(block);
            block.SetColor(Tint, new Color(0.05f, 0.04f, 0.07f, 0.8f));
            back.SetPropertyBlock(block);
        }

        public static Color Health(float share) => Color.Lerp(new Color(0.95f, 0.15f, 0.1f), new Color(0.3f, 0.85f, 0.25f), share * 1.4f - 0.3f);
        public static readonly Color Mana = new Color(0.25f, 0.5f, 1f);
    }
}
