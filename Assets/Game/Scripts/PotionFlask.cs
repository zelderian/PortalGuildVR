using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>One flask for all potions of the settlement. Bring it to the mouth or press the trigger to drink.</summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(Equipment))]
    public class PotionFlask : MonoBehaviour
    {
        const float MouthDistance = 0.2f, Pause = 1.5f;

        [SerializeField] TextMesh label;

        static float nextDrink;
        XRGrabInteractable grab;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(_ => Drink());
        }


        void Update()
        {
            World world = World.Instance;
            label.text = world != null ? world.Potions.Value.ToString() : "";
            if (grab.isSelected && PlayerBody.Local != null
                && Vector3.Distance(transform.position, PlayerBody.Local.HeadPosition + Vector3.down * 0.1f) < MouthDistance) Drink();
        }

        public static void Drink()
        {
            World world = World.Instance;
            PlayerBody player = PlayerBody.Local;
            if (world == null || player == null || Time.time < nextDrink || player.Health.Current >= player.Health.Max) return;
            nextDrink = Time.time + Pause;
            if (world.Potions.Value <= 0)
            {
                Sfx.Play(Sound.RuneFail, player.HeadPosition);
                return;
            }
            Sfx.Play(Sound.Drink, player.HeadPosition);
            world.DrinkRpc();
        }
    }
}
