using System.Collections.Generic;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Management;

namespace Guild
{
    /// <summary>
    /// Mouse and keyboard control for playing without a headset. The mouse turns the head, everything is aimed at
    /// the centre of the screen. While a menu is open or a rune is drawn the mouse moves a cursor instead.
    /// Works only when no XR runtime was started, so it never interferes with real VR.
    /// </summary>
    [DefaultExecutionOrder(-200)] // before XRInteractionManager
    public class DesktopControls : MonoBehaviour
    {
        const float TouchRange = 4f, WindupPart = 0.3f, StrikePart = 0.35f, ThrowSpeed = 12f;
        static readonly Vector3 RestPosition = new Vector3(0.22f, -0.25f, 0.4f);
        static readonly RaycastHit[] Hits = new RaycastHit[24];

        [SerializeField] float eyeHeight = 1.65f;
        [SerializeField] float lookSpeed = 0.13f;
        [SerializeField] float wandDistance = 0.7f;

        Camera view;
        Stride stride;
        Vector3 wish, eyeRest;
        Vector2 drag; // the hand is a little late after the eyes
        bool run, back;
        Transform hand;
        NearFarInteractor interactor;
        PanelButton pointed;
        Swing swing, nextSlash = Swing.Left;
        float pitch, swingStart = float.NegativeInfinity, lookAt;
        readonly List<Renderer> aside = new List<Renderer>();
        bool wantsItem, usePressed, busy, pausedByUser, assisted;

        static DesktopControls instance;

        /// <summary>The game is played with a mouse now.</summary>
        public static bool Active => instance != null && instance.enabled;

        /// <summary>The centre of the screen is the sight, dots in the world are not needed.</summary>
        public static bool Crosshair => Active && instance.ReadInput;

        /// <summary>The mouse moves the cursor and not the head.</summary>
        public bool FreeCursor => (Panel.Instance != null && Panel.Instance.IsOpen) || (HoldsWand && usePressed);

        /// <summary>What is under the cursor and what to press.</summary>
        public string Prompt { get; private set; } = "";
        public bool OnEnemy { get; private set; }

        /// <summary>Health left in the tree or the rock under the cursor, or -1.</summary>
        public float TargetShare { get; private set; } = -1f;

        /// <summary>0..1 of the super move that is being prepared.</summary>
        public float Charge => Held<Weapon>() is { } weapon ? weapon.Charge : Held<Bow>() is { } bow ? bow.Charge : Held<Crossbow>() is { } crossbow ? crossbow.Charge : 0f;

        /// <summary>With a mouse shots go from the hand to the point under the cursor, a falling arrow is raised a little.</summary>
        /// <param name="otherwise">Direction in VR.</param>
        public static Vector3 Aim(Vector3 from, Vector3 otherwise, float speed, float gravity)
        {
            if (!Active || instance.view == null) return otherwise;
            Vector3 target = AimDot.Target(instance.view.transform.position, instance.view.ScreenPointToRay(instance.Cursor).direction, out _);
            float time = Vector3.Distance(from, target) / speed;
            return (target + Vector3.up * (gravity * time * time * 0.5f) - from).normalized;
        }

        Vector2 Center => new Vector2(view.pixelWidth, view.pixelHeight) * 0.5f;

        void Awake() => instance = this;

        /// <summary>Tests turn this off and call the public methods instead.</summary>
        public bool ReadInput { get; set; } = true;
        public Vector2 Cursor { get; set; }
        public bool Blocking { get; set; }
        public bool IsHolding => Held<XRGrabInteractable>() != null;
        public bool IsBusy => busy;
        public bool HoldsWand => Held<Wand>() != null;
        public bool IsSwinging => Time.time - swingStart < SwingTime;

        float SwingTime => Held<Weapon>() is { } weapon ? weapon.Stats.SwingTime * 1.2f : 0.4f;

        void Start()
        {
            XRManagerSettings xr = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (Application.isMobilePlatform || (xr != null && xr.activeLoader != null))
            {
                enabled = false;
                return;
            }

            view = GetComponent<XROrigin>().Camera;
            // Own gravity: the one of the headset rig knows nothing about jumps.
            foreach (GravityProvider gravity in GetComponentsInChildren<GravityProvider>(true)) gravity.enabled = false;
            stride = new Stride(GetComponentInChildren<CharacterController>());
            foreach (TrackedPoseDriver driver in GetComponentsInChildren<TrackedPoseDriver>(true)) driver.enabled = false;

            // The manager hides controllers that are not connected.
            var modality = GetComponentInChildren<XRInputModalityManager>(true);
            hand = modality.rightController.transform;
            modality.enabled = false;
            modality.leftController.SetActive(false);
            hand.gameObject.SetActive(true);
            // There is a sight instead of the ray and the model of the controller.
            foreach (Renderer part in hand.GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = true;

            interactor = hand.GetComponentInChildren<NearFarInteractor>(true);
            interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;

            view.transform.localPosition = view.transform.parent.InverseTransformPoint(transform.position + Vector3.up * eyeHeight);
            view.transform.localRotation = Quaternion.identity;
            eyeRest = view.transform.localPosition;
            Cursor = Center;
        }

        void OnDestroy()
        {
            if (Active) UnityEngine.Cursor.lockState = CursorLockMode.None;
        }

        // ---------- actions ----------

        public void TakeOrDrop()
        {
            wantsItem = !IsHolding;
            interactor.selectInput.QueueManualState(wantsItem, wantsItem ? 1f : 0f);
        }

        /// <summary>Main button: menu button, taking an item, slash, drawing a rune, pulling the bow.</summary>
        public void Use(bool pressed)
        {
            if (pressed && pointed != null)
            {
                pointed.Touch();
                return;
            }
            if (pressed && !IsHolding)
            {
                if (interactor.hasHover || !TouchUnderCursor()) TakeOrDrop();
                return;
            }
            if (pressed == usePressed) return;
            usePressed = pressed;
            interactor.activateInput.QueueManualState(pressed, pressed ? 1f : 0f);
            var weapon = Held<Weapon>();
            // A press is a usual slash. Held longer it charges the weapon, and the release lets the super move go.
            if (weapon == null || IsSwinging || (!pressed && !weapon.Charged)) return;
            if (weapon.Chops) Attack(Swing.Overhead);
            else
            {
                Attack(nextSlash);
                nextSlash = nextSlash == Swing.Left ? Swing.Right : Swing.Left;
            }
        }

        public void Attack(Swing kind)
        {
            if (Held<Weapon>() == null || IsSwinging || busy) return;
            swing = kind;
            swingStart = Time.time;
            assisted = false;
            Held<Weapon>().Landed = false;
        }

        /// <summary>The model of the weapon may pass by or get stuck at an edge; the sight does not lie.</summary>
        void Assist(Weapon weapon)
        {
            assisted = true;
            if (weapon.Landed) return;
            Ray ray = view.ScreenPointToRay(Cursor);
            if (!Physics.Raycast(ray, out RaycastHit hit, weapon.Stats.Reach + 1.15f, Victims.WorldMask | Victims.EnemyMask, QueryTriggerInteraction.Ignore)) return;
            var target = hit.collider.GetComponentInParent<IHittable>();
            if (target != null) weapon.Assist(target, hit.point, ray.direction, swing);
        }

        /// <summary>Touches a villager, a post or a chest even with an item in the hand.</summary>
        /// <returns>False when there is nothing to touch.</returns>
        public bool TouchUnderCursor()
        {
            ITouchable target = UnderCursor();
            target?.Touch();
            return target != null;
        }

        ITouchable UnderCursor()
        {
            int count = Physics.RaycastNonAlloc(view.ScreenPointToRay(Cursor), Hits, TouchRange, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            ITouchable best = null;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= nearest || Hits[i].collider.GetComponentInParent<Equipment>() != null) continue;
                nearest = Hits[i].distance;
                best = Hits[i].collider.GetComponentInParent<ITouchable>();
            }
            return best;
        }

        /// <summary>Puts the held item into the belt slot, takes what was there.</summary>
        public void SwapWithSlot(int slot)
        {
            if (!busy) StartCoroutine(Swap(slot));
        }

        IEnumerator Swap(int slot)
        {
            busy = true;
            Equipment stored = Equipment.InSlot(slot), held = Held<Equipment>();
            if (held != null)
            {
                wantsItem = false;
                interactor.selectInput.QueueManualState(false, 0f);
                while (interactor.hasSelection) yield return null;
                yield return null;
                yield return null;
                held.Stow(held.Kind == ItemKind.Potion ? Belt.PotionSlot : slot);
            }
            if (stored != null)
            {
                interactor.selectInput.QueueManualState(true, 1f);
                yield return null;
                interactor.interactionManager.SelectEnter((IXRSelectInteractor)interactor, stored.GetComponent<XRGrabInteractable>());
                yield return null;
            }
            busy = false;
        }

        public void Throw()
        {
            if (!busy && Held<Equipment>() != null) StartCoroutine(Throwing());
        }

        IEnumerator Throwing()
        {
            busy = true;
            Equipment item = Held<Equipment>();
            Vector3 target = AimDot.Target(view.transform.position, view.ScreenPointToRay(Cursor).direction, out _);
            wantsItem = false;
            interactor.selectInput.QueueManualState(false, 0f);
            while (interactor.hasSelection) yield return null;
            yield return null;
            yield return null;
            Vector3 way = target - item.transform.position;
            float time = way.magnitude / ThrowSpeed;
            item.Throw(way.normalized * ThrowSpeed - Physics.gravity * (time * 0.5f));
            busy = false;
        }

        // ---------- every frame ----------

        void Update()
        {
            wish = Vector3.zero;
            if (ReadInput) ReadDevices();
            Step();

            // Nothing was under the cursor: release the virtual grip, or the next hover would grab by itself.
            // Buttons and villagers are touched, not held: let go right after the touch.
            bool touched = interactor.hasSelection && !IsHolding;
            // Only once: a repeated request would postpone itself forever.
            if (wantsItem && (touched || (!IsHolding && !interactor.hasHover)))
            {
                wantsItem = false;
                interactor.selectInput.QueueManualState(false, 0f);
            }
            PointAtPanel();
            MoveHand();
            PutAside();
            if (Time.time < lookAt) return;
            lookAt = Time.time + 0.08f;
            Look();
        }

        void Step()
        {
            bool tired = Blocking || Charge > 0.2f || Held<Bow>() != null && usePressed;
            stride.Update(transform.TransformDirection(wish), run, back, tired ? 0.55f : 1f);
            if (!ReadInput) return; // tests and pictures put the eyes themselves
            view.transform.localPosition = eyeRest + stride.Bob;
            view.transform.localRotation = Quaternion.Euler(pitch, 0f, stride.Tilt);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, stride.Running ? 73f : 67f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            drag = Vector2.Lerp(drag, Vector2.zero, 1f - Mathf.Exp(-11f * Time.deltaTime));
        }

        /// <summary>Forgets the speed after a travel.</summary>
        public void Halt() => stride?.Stop();

        /// <summary>Finds what the player looks at and says what can be done with it.</summary>
        void Look()
        {
            Prompt = "";
            OnEnemy = false;
            TargetShare = -1f;
            if (Panel.Instance != null && Panel.Instance.IsOpen) return;
            if (Placement.Active)
            {
                StructureInfo info = Constructions.Info(Placement.Instance.Type);
                string lack = World.Instance != null && !World.Instance.CanPay(info.Cost) ? $"   не хватает: {info.Cost}" : "";
                Prompt = $"{info.Title}: ЛКМ - поставить, Shift+ЛКМ - и ещё, колесо или R - повернуть, ПКМ - отмена{lack}";
                return;
            }
            int count = Physics.RaycastNonAlloc(view.ScreenPointToRay(Cursor), Hits, 30f, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
            Equipment held = Held<Equipment>();
            Collider best = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= nearest) continue;
                var item = Hits[i].collider.GetComponentInParent<Equipment>();
                if (item != null && (item == held || item.Slot >= 0)) continue;
                nearest = Hits[i].distance;
                best = Hits[i].collider;
            }
            if (best == null) return;
            var enemy = best.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
            {
                OnEnemy = true;
                Prompt = enemy.Title;
                return;
            }
            var node = best.GetComponentInParent<HarvestNode>();
            if (nearest > TouchRange) return;
            if (node != null && World.Instance != null)
            {
                if (node.Share < 1f) TargetShare = node.Share;
                string problem = node.Problem(held != null ? held.Kind : ItemKind.None);
                Prompt = node.Info.Plant ? $"{node.Info.Title}: F - собрать" : $"{node.Info.Title}: {problem ?? "бей"}, F - поручить жителю";
                return;
            }
            var found = best.GetComponentInParent<Equipment>();
            if (found != null) Prompt = held == null ? $"{Arsenal.Title(found.Kind)}: ЛКМ - взять" : $"{Arsenal.Title(found.Kind)}: сначала убери то, что в руке (E или 1-4)";
            else
            {
                var touchable = best.GetComponentInParent<ITouchable>();
                Prompt = touchable switch
                {
                    null => "",
                    VillagerNpc npc => npc.IsDown ? $"{npc.Title}: F - поднять" : $"{npc.Title}: F - поговорить",
                    StructureView view => $"{view.Info.Title}: F - открыть",
                    _ => "F - коснуться",
                };
            }
        }

        void PointAtPanel()
        {
            PanelButton now = Panel.Instance != null && Panel.Instance.IsOpen ? UnderCursor() as PanelButton : null;
            if (now == pointed) return;
            if (pointed != null) pointed.Pointed = false;
            pointed = now;
            if (pointed != null) pointed.Pointed = true;
        }

        void ReadDevices()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (mouse == null || keys == null) return;

            if (!Application.isFocused) pausedByUser = true;
            if (pausedByUser)
            {
                // Esc gives the real cursor back, a click into the window continues the game.
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                Blocking = false;
                if (usePressed) Use(false);
                if (Application.isFocused && mouse.leftButton.wasPressedThisFrame) pausedByUser = false;
                return;
            }
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;

            Vector2 delta = mouse.delta.ReadValue();
            if (FreeCursor)
            {
                Vector2 moved = Cursor + delta;
                Cursor = new Vector2(Mathf.Clamp(moved.x, 0f, view.pixelWidth - 1f), Mathf.Clamp(moved.y, 0f, view.pixelHeight - 1f));
            }
            else
            {
                Cursor = Center;
                transform.RotateAround(view.transform.position, Vector3.up, delta.x * lookSpeed);
                pitch = Mathf.Clamp(pitch - delta.y * lookSpeed, -85f, 85f);
                drag = Vector2.ClampMagnitude(drag - delta * 0.00035f, 0.05f);
            }

            var move = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(), 0f, keys.wKey.ReadValue() - keys.sKey.ReadValue());
            wish = move.normalized;
            run = keys.leftShiftKey.isPressed && !Blocking;
            back = move.z < -0.1f;
            if (keys.spaceKey.wasPressedThisFrame) stride.Jump();
            if (keys.leftCtrlKey.wasPressedThisFrame || keys.leftAltKey.wasPressedThisFrame) PlayerBody.Local.Dash(transform.TransformDirection(move == Vector3.zero ? Vector3.back : move));

            if (keys.eKey.wasPressedThisFrame) TakeOrDrop();
            if (keys.fKey.wasPressedThisFrame) TouchUnderCursor();
            if (keys.gKey.wasPressedThisFrame) Throw();
            if (keys.hKey.wasPressedThisFrame) PotionFlask.Drink();
            bool menu = Panel.Instance != null && Panel.Instance.IsOpen;
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (menu) Panel.Close();
                else if (Placement.Active) Placement.Instance.Cancel();
                else pausedByUser = true;
            }
            if (keys.tabKey.wasPressedThisFrame || keys.iKey.wasPressedThisFrame) Toggle(menu, Menus.OpenBag);
            if (keys.kKey.wasPressedThisFrame) Toggle(menu, Menus.OpenSkills);
            if (keys.mKey.wasPressedThisFrame) Toggle(menu, Menus.OpenMain);
            if (keys.bKey.wasPressedThisFrame)
            {
                if (Placement.Active) Placement.Instance.Cancel();
                else Toggle(menu, Menus.OpenBuild);
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (Placement.Active)
            {
                if (wheel != 0f) Placement.Instance.Turn(Mathf.Sign(wheel) * 15f);
                if (keys.rKey.wasPressedThisFrame) Placement.Instance.Turn(90f);
                Placement.Instance.Keep = keys.shiftKey.isPressed;
                if (mouse.leftButton.wasPressedThisFrame) Placement.Instance.Confirm();
                if (mouse.rightButton.wasPressedThisFrame) Placement.Instance.Cancel();
                Blocking = false;
                return;
            }
            // A click past the buttons of a menu must not become a blow.
            if (mouse.leftButton.wasPressedThisFrame && (!menu || pointed != null)) Use(true);
            if (mouse.leftButton.wasReleasedThisFrame) Use(false);
            if (menu) return;
            if (wheel > 0f) Attack(Swing.Thrust);
            if (wheel < 0f) Attack(Swing.Overhead);
            if (mouse.middleButton.wasPressedThisFrame || keys.rKey.wasPressedThisFrame) Attack(Swing.Uppercut);
            Blocking = mouse.rightButton.isPressed || keys.qKey.isPressed;

            var slots = new[] { keys.digit1Key, keys.digit2Key, keys.digit3Key, keys.digit4Key };
            for (int i = 0; i < slots.Length; i++) if (slots[i].wasPressedThisFrame) SwapWithSlot(i);
            if (Squad.Size == 0) return;
            if (keys.zKey.wasPressedThisFrame) Squad.Command(SquadOrder.Follow);
            if (keys.xKey.wasPressedThisFrame) Squad.Command(SquadOrder.Hold);
            if (keys.cKey.wasPressedThisFrame) Squad.Command(SquadOrder.Attack);
            if (keys.vKey.wasPressedThisFrame) Squad.Command(SquadOrder.Retreat);
        }

        static void Toggle(bool open, System.Action menu)
        {
            if (open) Panel.Close();
            else menu();
        }

        /// <summary>A thing in the hand must not cover an open menu.</summary>
        void PutAside()
        {
            bool menu = IsHolding && Panel.Instance != null && Panel.Instance.IsOpen;
            if (menu == aside.Count > 0) return;
            if (menu) interactor.interactablesSelected[0].transform.GetComponentsInChildren(true, aside);
            foreach (Renderer part in aside) if (part != null) part.forceRenderingOff = menu;
            if (!menu) aside.Clear();
        }

        void MoveHand()
        {
            Transform eye = view.transform;
            Ray ray = view.ScreenPointToRay(Cursor);

            var wand = Held<Wand>();
            if (wand != null)
            {
                // Keep the crystal under the cursor, so a rune is drawn exactly where the mouse goes.
                Vector3 crystal = eye.rotation * wand.TipInHand;
                hand.SetPositionAndRotation(ray.GetPoint(wandDistance) - crystal, eye.rotation);
                return;
            }

            var weapon = Held<Weapon>();
            if (weapon != null)
            {
                float time = (Time.time - swingStart) / SwingTime;
                weapon.Harmless = time is < WindupPart or > WindupPart + StrikePart;
                weapon.Chosen = swing;
                if (!assisted && time > WindupPart + StrikePart && time < 1.5f) Assist(weapon);
                if (time >= 1f && usePressed && weapon.Charge > 0.3f && !Blocking)
                {
                    // Raised and gathering energy.
                    swing = weapon.Chops ? Swing.Overhead : nextSlash;
                    Swinging(weapon, eye, ray, WindupPart);
                    return;
                }
                if (time < 1f)
                {
                    Swinging(weapon, eye, ray, time);
                    return;
                }
                if (Blocking)
                {
                    // The weapon lies across the chest.
                    Vector3 level = Victims.Flat(eye.forward).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, level);
                    float half = weapon.Stats.Reach * 0.5f;
                    if (weapon.Kind == ItemKind.Shield) hand.SetPositionAndRotation(eye.position + level * 0.5f + Vector3.down * 0.3f, Quaternion.LookRotation(level));
                    else Hold(weapon, eye, eye.position + level * 0.45f + side * half + Vector3.down * 0.35f, (Vector3.up * 0.25f - side).normalized);
                    return;
                }
            }

            Vector3 target = Physics.Raycast(ray, out RaycastHit hit, 20f, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)
                ? hit.point : ray.GetPoint(20f);
            Vector3 shift = ReadInput ? new Vector3(drag.x, drag.y, 0f) - stride.Bob * 0.7f : Vector3.zero;
            Vector3 position = eye.TransformPoint(RestPosition + shift);
            hand.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, eye.up));
        }

        /// <summary>Wind up, strike, return. Only the strike can hurt.</summary>
        void Swinging(Weapon weapon, Transform eye, Ray ray, float time)
        {
            float strike = Mathf.Clamp01((time - WindupPart) / StrikePart);
            float windup = Mathf.Clamp01(time / WindupPart), back = Mathf.Clamp01((time - WindupPart - StrikePart) / (1f - WindupPart - StrikePart));
            float power = Mathf.Lerp(Mathf.Lerp(0f, -1f, windup), 1f, strike) * (1f - back); // -1 raised, 1 finished
            Quaternion facing = Quaternion.LookRotation(ray.direction);

            if (weapon.Chops)
            {
                Chop(weapon, eye, ray, power);
                return;
            }
            Quaternion turn = swing switch
            {
                Swing.Left => Quaternion.Euler(-12f * power, -75f * power, 0f),
                Swing.Right => Quaternion.Euler(-12f * power, 75f * power, 0f),
                Swing.Overhead => Quaternion.Euler(power < 0f ? 85f * power : 45f * power, 0f, 0f),
                Swing.Uppercut => Quaternion.Euler(-65f * power, 0f, 0f),
                _ => Quaternion.identity,
            };
            float forward = swing == Swing.Thrust ? 0.35f + 0.4f * power : 0.55f;
            Hold(weapon, eye, eye.position + facing * new Vector3(0.08f, -0.18f, forward), facing * turn * Vector3.forward);
        }

        /// <summary>Puts the hand so that the weapon points where needed, whatever its grip is.</summary>
        void Hold(Weapon weapon, Transform eye, Vector3 grip, Vector3 blade)
        {
            Vector3 now = eye.rotation * weapon.EdgeInHand.normalized;
            hand.SetPositionAndRotation(grip, Quaternion.FromToRotation(now, blade) * eye.rotation);
        }

        /// <summary>Hammer blow from above into the point under the cursor.</summary>
        void Chop(Weapon weapon, Transform eye, Ray ray, float power)
        {
            const float reach = 2.2f, impactPitch = 35f;
            bool hit = Physics.Raycast(ray, out RaycastHit surface, reach, Victims.WorldMask | Victims.EnemyMask, QueryTriggerInteraction.Ignore);
            Vector3 target = hit ? surface.point : ray.GetPoint(1.2f);
            Quaternion facing = Quaternion.LookRotation(Victims.Flat(eye.forward));
            // The end of the strike goes a bit through the surface.
            float angle = power < 0f ? 60f * power : (impactPitch + 15f) * power;
            Vector3 grip = target - facing * Quaternion.Euler(impactPitch, 0f, 0f) * weapon.EdgeInHand;
            hand.SetPositionAndRotation(grip, facing * Quaternion.Euler(angle, 0f, 0f));
        }

        T Held<T>() where T : Component =>
            interactor != null && interactor.hasSelection ? interactor.interactablesSelected[0].transform.GetComponent<T>() : null;

        /// <summary>Keys that make sense right now.</summary>
        public string Help()
        {
            string use = !IsHolding ? "ЛКМ или F - взять, собрать, коснуться"
                : HoldsWand ? "ЛКМ (держать) - рисовать руну"
                : Held<Bow>() != null ? "ЛКМ (держать) - натянуть, передержать - дождь стрел"
                : Held<Crossbow>() != null ? "ЛКМ - выстрел, держать - взрывной болт"
                : Held<Weapon>() != null ? "ЛКМ - удар, держать - суперприём, колесо - сверху и укол, R - снизу, ПКМ - блок, G - бросить" : "ЛКМ - выпить";
            string squad = Squad.Size > 0 ? "\nОтряд: Z - за мной, X - держать, C - атаковать, V - назад" : "";
            return $"{use}\nTab - инвентарь   K - навыки   B - строить   M - поселение   Shift - бег   Пробел - прыжок   Ctrl - рывок   F - коснуться   E - взять/отпустить   1-4 - пояс{squad}";
        }
    }
}
