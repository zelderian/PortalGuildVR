using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Guild
{
    public static class Haptics
    {
        /// <summary>Vibrates the controller that holds the item, if any.</summary>
        public static void Pulse(XRGrabInteractable item, float amplitude, float duration)
        {
            if (item.isSelected && item.interactorsSelecting[0] is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(amplitude, duration);
        }
    }
}
