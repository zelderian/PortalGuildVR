using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace Guild
{
    /// <summary>
    /// Controller buttons that the XRI rig leaves free. B: dash where the left stick points, backwards without it.
    /// Y: drink a potion. X: the squad attacks where the left hand points, hold X: the squad follows.
    /// Menu button: the settlement menu. Left stick pressed: run. While a structure is being placed:
    /// right trigger puts it, A turns it, B cancels.
    /// </summary>
    public class VrControls : MonoBehaviour
    {
        const float HoldTime = 0.5f, WalkSpeed = 3f, RunSpeed = 5.5f;

        [SerializeField] Transform leftHand;
        [SerializeField] GameObject orders; // buttons on the left wrist

        InputAction dash, potion, order, stick, menu, run, put, turn;
        ContinuousMoveProvider legs;
        float pressedAt = -1f;
        bool running;

        void OnEnable()
        {
            dash = Action("<XRController>{RightHand}/secondaryButton");
            potion = Action("<XRController>{LeftHand}/secondaryButton");
            order = Action("<XRController>{LeftHand}/primaryButton");
            menu = Action("<XRController>{LeftHand}/menuButton");
            run = Action("<XRController>{LeftHand}/primary2DAxisClick");
            put = Action("<XRController>{RightHand}/triggerPressed");
            turn = Action("<XRController>{RightHand}/primaryButton");
            legs = GetComponentInChildren<ContinuousMoveProvider>(true);
            stick = new InputAction(type: InputActionType.Value, binding: "<XRController>{LeftHand}/primary2DAxis");
            stick.Enable();
        }

        static InputAction Action(string path)
        {
            var action = new InputAction(type: InputActionType.Button, binding: path);
            action.Enable();
            return action;
        }

        void OnDisable()
        {
            foreach (InputAction action in new[] { dash, potion, order, stick, menu, run, put, turn }) action.Dispose();
        }

        void Update()
        {
            PlayerBody player = PlayerBody.Local;
            if (player == null) return;
            Transform head = Camera.main.transform;
            if (menu.WasPressedThisFrame())
            {
                if (Panel.Instance.IsOpen) Panel.Close();
                else Menus.OpenBag();
            }
            if (run.WasPressedThisFrame()) running = !running;
            if (stick.ReadValue<Vector2>().magnitude < 0.2f) running = false;
            if (legs != null && !DesktopControls.Active) legs.moveSpeed = running ? RunSpeed : WalkSpeed;
            if (Placement.Active)
            {
                if (put.WasPressedThisFrame()) Placement.Instance.Confirm();
                if (turn.WasPressedThisFrame()) Placement.Instance.Turn(30f);
                if (dash.WasPressedThisFrame()) Placement.Instance.Cancel();
                return;
            }
            if (dash.WasPressedThisFrame())
            {
                Vector2 tilt = stick.ReadValue<Vector2>();
                Vector3 local = tilt.magnitude > 0.3f ? new Vector3(tilt.x, 0f, tilt.y) : Vector3.back;
                player.Dash(Quaternion.LookRotation(Victims.Flat(head.forward)) * local);
            }
            if (potion.WasPressedThisFrame()) PotionFlask.Drink();

            bool squad = Squad.Size > 0;
            if (order.WasPressedThisFrame()) pressedAt = Time.time;
            if (pressedAt >= 0f && order.IsPressed() && Time.time - pressedAt > HoldTime)
            {
                pressedAt = -1f;
                if (squad) Squad.Command(SquadOrder.Follow);
            }
            if (order.WasReleasedThisFrame() && pressedAt >= 0f)
            {
                pressedAt = -1f;
                if (squad) Squad.Command(SquadOrder.Attack, leftHand.position, leftHand.forward);
            }

            // The wrist buttons appear when the player looks at the wrist, so they are not pressed in a fight.
            Vector3 toWrist = orders.transform.position - head.position;
            bool looks = squad && toWrist.magnitude < 0.6f && Vector3.Angle(head.forward, toWrist) < 25f;
            if (orders.activeSelf != looks) orders.SetActive(looks);
        }
    }
}
