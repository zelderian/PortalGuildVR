using UnityEngine;

namespace Guild
{
    /// <summary>All runes: the big board in the settlement and the short list on the wrist. Unknown ones are dark.</summary>
    public class RuneBoard : MonoBehaviour
    {
        [SerializeField] LineRenderer[] lines; // in RuneRecognizer.Runes order
        [SerializeField] TextMesh[] labels;

        [SerializeField] bool compact;

        float refreshAt;

        void Start()
        {
            for (int i = 0; i < lines.Length; i++)
            {
                Vector2[] shape = RuneRecognizer.Shape(RuneRecognizer.Runes[i]);
                lines[i].positionCount = shape.Length;
                for (int p = 0; p < shape.Length; p++) lines[i].SetPosition(p, shape[p]);
            }
        }

        void Update()
        {
            if (Time.time < refreshAt) return;
            refreshAt = Time.time + (compact ? 0.15f : 1f);
            for (int i = 0; i < lines.Length; i++)
            {
                Rune rune = RuneRecognizer.Runes[i];
                SpellInfo info = Spellbook.Info(rune);
                bool known = Spellbook.Known(rune);
                bool ready = known && (!compact || PlayerBody.Local == null || PlayerBody.Local.Mana >= info.Mana);
                Color color = ready ? info.Color : new Color(0.3f, 0.3f, 0.35f);
                lines[i].startColor = color;
                lines[i].endColor = color * 0.55f + Color.black * 0.45f; // the bright end is where to start
                labels[i].text = compact ? $"{info.Title} {(known ? info.Mana.ToString() : "-")}" : known ? $"{info.Title}, {info.Mana} маны\n{info.Use}" : $"{info.Title}\nизучи в навыках";
                labels[i].color = ready ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            }
        }
    }
}
