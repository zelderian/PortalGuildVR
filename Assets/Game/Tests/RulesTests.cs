using NUnit.Framework;

namespace Guild.Tests
{
    public class RulesTests
    {
        static Villager Fighter(Rank rank, int level = 1) => new Villager { Mood = 50, Trait = Trait.Hardy, Id = 1, Awakened = true, Rank = rank, Job = Job.Fighter, Level = level };

        [Test]
        public void RankRollCoversAllRanks()
        {
            Assert.AreEqual(Rank.E, Rules.RollRank(0f));
            Assert.AreEqual(Rank.D, Rules.RollRank(0.5f));
            Assert.AreEqual(Rank.S, Rules.RollRank(0.995f));
            var count = new int[6];
            for (int i = 0; i < 10000; i++) count[(int)Rules.RollRank(i / 10000f)]++;
            for (int i = 1; i < count.Length; i++) Assert.Less(count[i], count[i - 1], "higher rank must be rarer");
            Assert.Greater(count[5], 0);
        }

        [Test]
        public void PowerGrowsWithRankAndLevel()
        {
            Assert.Greater(Rules.Power(Fighter(Rank.D)), Rules.Power(Fighter(Rank.E)));
            Assert.Greater(Rules.Power(Fighter(Rank.E, 5)), Rules.Power(Fighter(Rank.E)));
            Assert.AreEqual(0f, Rules.Power(new Villager { Level = 10 }), "asleep villagers have no power");
        }

        [Test]
        public void ExperienceRaisesLevelAndSometimesRank()
        {
            Villager lucky = Rules.AddXp(Fighter(Rank.E, 4), Rules.XpToNext(4), () => 0f);
            Assert.AreEqual(5, lucky.Level);
            Assert.AreEqual(Rank.D, lucky.Rank);
            Villager unlucky = Rules.AddXp(Fighter(Rank.E, 4), Rules.XpToNext(4), () => 0.99f);
            Assert.AreEqual(Rank.E, unlucky.Rank);
            Assert.AreEqual(Rank.S, Rules.AddXp(Fighter(Rank.S, 4), 100000, () => 0f).Rank, "S is the limit");
        }

        [Test]
        public void SquadChanceIsNeverCertain()
        {
            Assert.AreEqual(0f, Rules.SquadChance(0f, Rank.E));
            Assert.AreEqual(0.95f, Rules.SquadChance(1e6f, Rank.S));
            Assert.AreEqual(0.05f, Rules.SquadChance(0.1f, Rank.S));
            Assert.Greater(Rules.SquadChance(20f, Rank.E), Rules.SquadChance(20f, Rank.C));
        }

        [Test]
        public void FirstPortalsAreWeak()
        {
            Assert.AreEqual(Rank.E, Rules.NextPortal(0, 0.99f));
            Assert.AreEqual(Rank.D, Rules.NextPortal(3, 0.99f));
            Assert.AreEqual(Rank.S, Rules.NextPortal(1000, 1f));
        }
    }
}
