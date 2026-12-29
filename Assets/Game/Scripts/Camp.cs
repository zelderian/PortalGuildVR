using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>Camp of enemies with a captive in a cage, or a lair with a treasure. Guards must be beaten first.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class Camp : MonoBehaviour, ITouchable
    {
        public int index;
        public string title;
        public EnemyKind[] guards;
        public Transform[] spots;
        public bool treasure;
        public int danger;
        public GameObject captive; // the prisoner; empty for a treasure
        public Transform door;
        public TextMesh label;

        bool open;

        void Awake() => GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());

        public void Touch()
        {
            if (World.Instance != null && !open) World.Instance.OpenCampRpc(index);
        }

        void Update()
        {
            World world = World.Instance;
            if (world == null) return;
            bool now = world.CampOpened(index);
            if (now && !open)
            {
                Sfx.Play(Sound.Chest, transform.position);
                Fx.Burst(transform.position + Vector3.up, new Color(1f, 0.85f, 0.3f), 40, 3f);
            }
            open = now;
            if (captive != null && captive.activeSelf == open) captive.SetActive(!open);
            Quaternion turn = !open ? Quaternion.identity : treasure ? Quaternion.Euler(-110f, 0f, 0f) : Quaternion.Euler(0f, 110f, 0f);
            door.localRotation = Quaternion.Slerp(door.localRotation, turn, 6f * Time.deltaTime);
            bool near = (transform.position - Sfx.Ear).sqrMagnitude < 14f * 14f;
            label.text = !near || open ? "" : treasure ? $"{title}\nкоснись сундука" : "Пленник\nперебей стражу и коснись клетки";
        }
    }
}
