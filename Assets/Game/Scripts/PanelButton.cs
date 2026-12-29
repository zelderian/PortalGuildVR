using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PanelButton : MonoBehaviour, ITouchable
    {
        static readonly int Tint = Shader.PropertyToID("_BaseColor"), Flash = Shader.PropertyToID("_Flash"), Part = Shader.PropertyToID("_BaseMap_ST");

        [SerializeField] MeshRenderer plate;
        [SerializeField] MeshRenderer picture;
        [SerializeField] BoxCollider box;
        [SerializeField] TextMesh label;

        XRSimpleInteractable touch;
        MaterialPropertyBlock block;
        PageButton shown = new PageButton();
        string fitted;
        float pressedAt = -1f;

        /// <summary>Set by the mouse mode, which has no XR hover while an item is in the hand.</summary>
        public bool Pointed { get; set; }

        public bool Hot => touch.isHovered || Pointed;
        public string Hint => shown.Hint ?? (shown.Icon >= 0 ? shown.Text : "");

        void Awake()
        {
            touch = GetComponent<XRSimpleInteractable>();
            touch.selectEntered.AddListener(_ => Touch());
            block = new MaterialPropertyBlock();
        }

        void OnDisable() => Pointed = false;

        public void Place(Vector3 position, float width, float height)
        {
            transform.localPosition = position;
            var size = new Vector3(width, height, 0.02f);
            if (box.size == size) return;
            fitted = null;
            plate.transform.localScale = size;
            box.size = size;
            picture.transform.localScale = Vector3.one * (Mathf.Min(width, height) * 0.92f);
        }

        public void Show(PageButton button)
        {
            shown = button;
            bool icon = button.Icon >= 0;
            if (picture.enabled != icon) picture.enabled = icon;
            string text = icon ? button.Count : button.Text;
            if (fitted == text + icon) return;
            fitted = text + icon;
            label.text = text;
            label.anchor = icon ? TextAnchor.LowerRight : TextAnchor.MiddleCenter;
            label.transform.localPosition = icon ? new Vector3(box.size.x * 0.46f, -box.size.y * 0.47f, -0.014f) : new Vector3(0f, 0f, -0.012f);
            // Long labels shrink to the width of the button.
            label.transform.localScale = Vector3.one;
            float wide = label.GetComponent<Renderer>().localBounds.size.x, room = box.size.x * 0.94f;
            if (wide > room) label.transform.localScale = Vector3.one * (room / wide);
        }

        public void Touch()
        {
            // A button that has just appeared under the finger must not be pressed by the same touch.
            if (Time.unscaledTime - pressedAt < 0.25f) return;
            pressedAt = Time.unscaledTime;
            bool usable = shown.Enabled && shown.Press != null;
            Sfx.Play(usable ? Sound.Button : Sound.RuneFail, transform.position);
            if (!usable) return;
            shown.Press();
            if (Panel.Instance != null) Panel.Instance.RefreshSoon();
        }

        void Update()
        {
            bool usable = shown.Enabled;
            block.Clear();
            block.SetColor(Tint, (usable ? Color.white : new Color(0.45f, 0.45f, 0.45f)) * shown.Tint);
            block.SetColor(Flash, Time.unscaledTime - pressedAt < 0.15f ? new Color(1f, 1f, 1f, 0.6f) : shown.Press != null && Hot ? new Color(1f, 0.78f, 0.35f, 0.4f)
                : shown.Selected ? new Color(0.95f, 0.65f, 0.2f, 0.45f) : Color.clear);
            plate.SetPropertyBlock(block);
            label.color = usable ? new Color(1f, 0.96f, 0.88f) : new Color(0.6f, 0.57f, 0.52f);
            if (!picture.enabled) return;
            Rect part = Icons.Place(shown.Icon);
            block.Clear();
            block.SetVector(Part, new Vector4(part.width, part.height, part.x, part.y));
            block.SetColor(Tint, usable ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.6f));
            picture.SetPropertyBlock(block);
        }
    }
}
