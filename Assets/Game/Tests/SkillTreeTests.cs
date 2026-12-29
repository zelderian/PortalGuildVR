using NUnit.Framework;
using UnityEngine;

namespace Guild.Tests
{
    public class SkillTreeTests
    {
        const string Prefix = "Guild.TestTree.";

        [SetUp]
        public void Clean()
        {
            PlayerSkills.Prefix = Prefix;
            Forget();
        }

        [TearDown]
        public void Restore()
        {
            Forget();
            PlayerSkills.Prefix = "Guild.Skill.";
        }

        static void Forget()
        {
            foreach (Skill skill in SkillTree.Branches) PlayerPrefs.DeleteKey(Prefix + skill);
            foreach (SkillNode node in SkillTree.Nodes) PlayerPrefs.DeleteKey(Prefix + "Tree." + node.Id);
        }

        [Test]
        public void EveryNodeIsReachableAndEverySpellIsInTheTree()
        {
            foreach (SkillNode node in SkillTree.Nodes)
            {
                Assert.IsNotEmpty(node.Title);
                if (node.Needs == null) continue;
                SkillNode needed = SkillTree.Find(node.Needs);
                Assert.IsNotNull(needed, node.Id);
                Assert.AreEqual(node.Branch, needed.Branch, node.Id);
            }
            foreach (Rune rune in RuneRecognizer.Runes)
                Assert.IsTrue(SkillTree.Knows(rune) || SkillTree.Find("spell." + rune) != null, $"{rune} cannot be learned");
        }

        [Test]
        public void LevelsGivePointsThatBuySpellsInOrder()
        {
            Assert.IsTrue(Spellbook.Known(Rune.Triangle) && Spellbook.Known(Rune.Peak), "fire and healing come with the wand");
            Assert.IsFalse(Spellbook.Known(Rune.Vee));
            Assert.AreEqual(1, SkillTree.Points(Skill.Magic));
            PlayerPrefs.SetInt(Prefix + Skill.Magic, 20); // level 2
            Assert.AreEqual(2, SkillTree.Points(Skill.Magic));
            Assert.IsNotNull(SkillTree.Problem(SkillTree.Find("spell.Zigzag")), "lightning needs ice first");
            SkillTree.Learn(SkillTree.Find("spell.Vee"));
            Assert.IsTrue(Spellbook.Known(Rune.Vee));
            SkillTree.Learn(SkillTree.Find("spell.Zigzag"));
            Assert.IsTrue(Spellbook.Known(Rune.Zigzag));
            Assert.AreEqual(0, SkillTree.Points(Skill.Magic));
            Assert.IsNotNull(SkillTree.Problem(SkillTree.Find("well")), "no points left");
            Assert.AreEqual(1, SkillTree.Points(Skill.Combat), "branches have their own points");
        }
    }
}
