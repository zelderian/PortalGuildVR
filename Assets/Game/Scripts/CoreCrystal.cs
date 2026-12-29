using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>Heart of the fort. Asleep until players pay for it; later breach mobs go for it when nobody else is near.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class CoreCrystal : MonoBehaviour, IVictim, ITouchable
    {
        [SerializeField] TextMesh label;
        [SerializeField] Transform crystal;

        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        public static CoreCrystal Instance { get; private set; }

        public Vector3 Chest => transform.position + Vector3.up;
        public bool Targetable => World.Instance != null && World.Instance.Portal.Value == PortalState.Breach;

        void Awake()
        {
            Instance = this;
            block = new MaterialPropertyBlock();
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());
        }

        public void Touch()
        {
            if (World.Instance != null && World.Instance.Founded.Value) Menus.OpenMain();
            else Menus.OpenHeart();
        }

        public void TakeHit(float damage) => World.Instance.DamageCore(damage);

        void Update()
        {
            World world = World.Instance;
            if (world == null) return;
            bool breach = world.Portal.Value == PortalState.Breach, awake = world.Founded.Value;
            label.text = breach ? $"Сердце поселения\n{Mathf.CeilToInt(world.Core.Value)} / {Rules.CoreHealth}" : awake ? "" : "Спящее сердце крепости\nкоснись его";
            crystal.Rotate(0f, (breach ? 120f : awake ? 25f : 4f) * Time.deltaTime, 0f, UnityEngine.Space.World);
            block.SetColor(Tint, awake ? Color.white : Color.white * (0.3f + 0.08f * Mathf.Sin(Time.time * 1.5f)));
            crystal.GetComponent<Renderer>().SetPropertyBlock(block);
            crystal.localPosition = new Vector3(0f, 1.75f + Mathf.Sin(Time.time) * 0.08f, 0f);
        }
    }
}
