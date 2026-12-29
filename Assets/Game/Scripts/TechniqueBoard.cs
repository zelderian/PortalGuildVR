using UnityEngine;

namespace Guild
{
    /// <summary>Board next to the dummy: which chains the player knows.</summary>
    public class TechniqueBoard : MonoBehaviour
    {
        [SerializeField] TextMesh text;

        float refreshAt;

        void Update()
        {
            if (Time.time < refreshAt) return;
            refreshAt = Time.time + 0.2f;
            int level = PlayerSkills.Level(Skill.Combat);
            string lines = $"ПРИЁМЫ   навык боя {level}\n";
            foreach (Technique technique in Techniques.All)
                lines += technique.Level <= level ? $"{technique.Title}: {technique.Use}\n" : $"{technique.Title}: откроется на уровне {technique.Level}\n";
            string chain = "";
            foreach (Swing swing in Swordplay.Moves) chain += (chain == "" ? "" : ", ") + Name(swing);
            lines += $"\nТвои удары: {(chain == "" ? "бей по чучелу" : chain)}";
            text.text = lines + "\nПодставь оружие под удар в последний миг: парирование";
        }

        static string Name(Swing swing) => swing switch
        {
            Swing.Left => "влево", Swing.Right => "вправо", Swing.Overhead => "сверху", Swing.Uppercut => "снизу", _ => "укол",
        };
    }
}
