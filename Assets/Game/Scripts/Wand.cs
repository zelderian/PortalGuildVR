using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Guild
{
    /// <summary>
    /// Hold the wand, hold the trigger, draw a rune in the air, release to cast. A word of power said
    /// while drawing makes the spell stronger; a word without a rune casts a normal one.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Wand : MonoBehaviour
    {
        const float VoiceBonus = 1.5f;

        [SerializeField] Transform tip;
        [SerializeField] LineRenderer trail;
        [SerializeField] float pointSpacing = 0.01f;

        readonly List<Vector3> stroke = new List<Vector3>(); // relative to the player, so a rune does not smear on the run
        readonly List<Vector2> flat = new List<Vector2>();
        XRGrabInteractable grab;
        Transform head;
        AimDot aim;
        bool drawing;
        Rune charged = Rune.None; // drawn, waits on the tip
        float chargedPower;

        /// <summary>A spell that waits for the second press.</summary>
        public Rune Charged => charged;

        /// <summary>Crystal position relative to the hand that holds the wand.</summary>
        public Vector3 TipInHand =>
            Quaternion.Inverse(grab.attachTransform.rotation) * (tip.position - grab.attachTransform.position);

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            trail.positionCount = 0;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous; // no lag behind the hand
            grab.activated.AddListener(_ => BeginStroke());
            grab.deactivated.AddListener(_ => EndStroke());
            grab.selectEntered.AddListener(_ => VoiceWords.Prepare(true));
            grab.selectExited.AddListener(_ =>
            {
                CancelStroke();
                charged = Rune.None;
                VoiceWords.Prepare(false);
            });
        }

        void Start() => aim = AimDot.Create();

        void OnDestroy()
        {
            if (aim != null) Destroy(aim.gameObject);
        }

        void BeginStroke()
        {
            head = Camera.main.transform;
            if (charged != Rune.None)
            {
                Rune flying = charged;
                charged = Rune.None;
                Haptics.Pulse(grab, 0.8f, 0.12f);
                Cast(flying, chargedPower);
                return;
            }
            stroke.Clear();
            trail.positionCount = 0;
            drawing = true;
            Sfx.Play(Sound.RuneStart, tip.position, 0.6f);
            VoiceWords.Prepare(true); // a word may have been recorded while the wand was in the hand
            VoiceWords.Listen();
        }

        void CancelStroke()
        {
            if (drawing) VoiceWords.Stop(out _);
            drawing = false;
            trail.positionCount = 0;
        }

        static Transform Body => PlayerBody.Local.transform;

        void Update()
        {
            if (!drawing) return;
            Vector3 point = Body.InverseTransformPoint(tip.position);
            if (stroke.Count == 0 || Vector3.Distance(stroke[stroke.Count - 1], point) >= pointSpacing) stroke.Add(point);
        }

        void LateUpdate()
        {
            if (charged != Rune.None)
            {
                Color color = Spellbook.Info(charged).Color;
                Fx.Puff(tip.position + Random.insideUnitSphere * 0.035f, Random.insideUnitSphere * 0.25f + Vector3.up * 0.1f, color, 0.05f, 0.22f);
                if (Random.value < 0.3f) Fx.Puff(tip.position, Vector3.zero, Color.Lerp(color, Color.white, 0.5f), 0.09f, 0.08f);
            }
            if (drawing)
            {
                trail.positionCount = stroke.Count;
                for (int i = 0; i < stroke.Count; i++) trail.SetPosition(i, Body.TransformPoint(stroke[i]));
            }
            Camera view = Camera.main;
            if (grab.isSelected && view != null && !DesktopControls.Crosshair) aim.Show(view.transform.position, view.transform.forward);
            else aim.Hide();
        }

        void EndStroke()
        {
            if (!drawing) return;
            bool said = VoiceWords.Stop(out Rune word);
            drawing = false;
            trail.positionCount = 0;

            // Project onto the plane in front of the eyes: the rune is judged as the player sees it.
            flat.Clear();
            foreach (Vector3 local in stroke)
            {
                Vector3 p = Body.TransformPoint(local);
                flat.Add(new Vector2(Vector3.Dot(p, head.right), Vector3.Dot(p, head.up)));
            }

            Rune rune = RuneRecognizer.Recognize(flat, out _);
            float power = 1f;
            if (said && rune == Rune.None) rune = word;
            else if (said && rune == word) power = VoiceBonus;

            string problem = rune == Rune.None ? "Руна не распознана"
                : !Spellbook.Known(rune) ? $"{Spellbook.Info(rune).Title}: изучи в навыках (K)"
                : PlayerBody.Local != null && !PlayerBody.Local.SpendMana(Spellbook.Info(rune).Mana) ? "Мало маны" : null;
            Vector3 place = head.position + head.forward * 1.5f + Vector3.up * 0.25f;
            if (problem != null)
            {
                Fx.Number(place, problem, new Color(1f, 0.6f, 0.5f), 0.7f);
                Sfx.Play(Sound.RuneFail, tip.position);
                Haptics.Pulse(grab, 0.15f, 0.05f);
                return;
            }
            Fx.Number(place, power > 1f ? Spellbook.Info(rune).Title + "! Слово силы" : Spellbook.Info(rune).Title, Spellbook.Info(rune).Color, 0.8f);
            if (power > 1f) Sfx.Play(Sound.Empowered, tip.position);
            Haptics.Pulse(grab, 0.7f, 0.15f);
            if (Spellbook.Info(rune).Held)
            {
                // Projectiles wait on the tip: the second press throws them where the player aims.
                charged = rune;
                chargedPower = power;
                Sfx.Play(Sound.Charge, tip.position, 0.7f);
                Fx.Number(place + Vector3.down * 0.12f, "нажми ещё раз - полетит", new Color(0.9f, 0.9f, 0.85f), 0.45f);
                return;
            }
            Cast(rune, power);
        }

        /// <summary>Casts without drawing, mana is not checked.</summary>
        public void Cast(Rune rune, float power = 1f)
        {
            head = Camera.main.transform;
            power *= PlayerSkills.Bonus(Skill.Magic) * World.Power(ItemKind.Wand) * SkillTree.SpellPower;
            PlayerSkills.Train(Skill.Magic, 2);
            Vector3 target = AimDot.Target(head.position, head.forward, out _);
            // Spells around the player must not depend on where the hand stopped after drawing.
            bool fromTip = Spellbook.Info(rune).Held;
            Vector3 from = fromTip ? tip.position : head.position + Vector3.down * 0.35f;
            if (!fromTip) target = from + head.forward * 5f;
            Spells.Instance.Cast(rune, from, target, power);
        }
    }
}
