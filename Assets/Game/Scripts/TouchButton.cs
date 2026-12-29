using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>Something that answers to a touch: a button, a villager, a chest.</summary>
    public interface ITouchable
    {
        void Touch();
    }

    /// <summary>Physical button that opens a menu or gives an order to the squad.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TouchButton : MonoBehaviour, ITouchable
    {
        public enum Action { Portal, Friends, Words, Follow, Hold, Attack, Retreat }

        [SerializeField] Action action;

        void Awake() => GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Touch());

        public void Touch()
        {
            Sfx.Play(Sound.Button, transform.position);
            switch (action)
            {
                case Action.Portal: Menus.OpenPortal(); break;
                case Action.Friends: Menus.OpenFriends(); break;
                case Action.Words: Menus.OpenWords(); break;
                default: Squad.Command((SquadOrder)(action - Action.Follow)); break;
            }
        }
    }
}
