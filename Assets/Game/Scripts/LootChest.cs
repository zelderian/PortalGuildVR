using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>Loot chest of a dungeon, one opening per raid.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class LootChest : MonoBehaviour, ITouchable
    {
        [SerializeField] Transform lid;

        bool open;

        void Awake() => GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());

        public void Touch()
        {
            if (World.Instance != null && !World.Instance.ChestOpened.Value) World.Instance.OpenChestRpc();
        }

        void Update()
        {
            bool now = World.Instance != null && World.Instance.ChestOpened.Value;
            if (now && !open)
            {
                Sfx.Play(Sound.Chest, transform.position);
                Fx.Burst(transform.position + Vector3.up * 0.5f, new Color(1f, 0.85f, 0.3f), 40, 3f);
            }
            open = now;
            lid.localRotation = Quaternion.Slerp(lid.localRotation, Quaternion.Euler(open ? -110f : 0f, 0f, 0f), 6f * Time.deltaTime);
        }
    }
}
