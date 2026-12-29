using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Guild
{
    /// <summary>Tints an item while a hand points at it, so it is clear what will be taken.</summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class HoverHighlight : MonoBehaviour
    {
        static readonly int Flash = Shader.PropertyToID("_Flash");

        [SerializeField] Color color = new Color(1f, 0.85f, 0.2f, 0.6f); // alpha is the strength

        XRBaseInteractable grab;
        Renderer[] parts;
        MaterialPropertyBlock block;

        public bool IsOn { get; private set; }

        void Awake()
        {
            grab = GetComponent<XRBaseInteractable>();
            parts = GetComponentsInChildren<MeshRenderer>(true);
            block = new MaterialPropertyBlock();
        }

        void OnEnable() => grab.hoverEntered.AddListener(OnHover);
        void OnDisable() => grab.hoverEntered.RemoveListener(OnHover);

        void OnHover(HoverEnterEventArgs args)
        {
            if (!grab.isSelected && args.interactorObject is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(0.15f, 0.04f);
        }

        void Update()
        {
            bool on = grab.isHovered && !grab.isSelected;
            if (on == IsOn) return;
            IsOn = on;
            foreach (Renderer part in parts)
            {
                if (on)
                {
                    block.SetColor(Flash, color);
                    part.SetPropertyBlock(block);
                }
                else part.SetPropertyBlock(null);
            }
        }
    }
}
