using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Guild.Tests
{
    public class EconomyTests
    {
        [Test]
        public void EveryBuildingHasInfoAndGrowingPrice()
        {
            foreach (Building type in Enum.GetValues(typeof(Building)))
            {
                if (type == Building.None) continue;
                Assert.IsNotEmpty(Buildings.Info(type).Title);
                Assert.Greater(Sum(Buildings.Cost(type, 1)), Sum(Buildings.Cost(type, 0)));
                Assert.Less(Sum(Buildings.RepairCost(type, 1)), Sum(Buildings.Cost(type, 0)));
            }
            Assert.AreEqual(Enum.GetValues(typeof(EnemyKind)).Length, Bestiary.Count);
        }

        static int Sum(Bundle bundle)
        {
            int sum = 0;
            for (int i = 0; i < Bundle.Kinds; i++) sum += bundle[i];
            return sum;
        }

        [Test]
        public void FirstToolsAreMadeFromWhatLiesAround()
        {
            var around = new[] { Resource.Wood, Resource.Stone, Resource.Fiber };
            foreach (ItemKind kind in new[] { ItemKind.Hatchet, ItemKind.Pickaxe, ItemKind.Hammer })
            {
                Assert.AreEqual(1, Crafts.Next(kind, 0), kind.ToString());
                Assert.IsNull(Crafts.Station(kind, 1), $"{kind} is made by hand");
                Bundle cost = Crafts.Cost(kind, 1);
                for (int i = 0; i < Bundle.Kinds; i++)
                    if (cost[i] > 0) Assert.Contains((Resource)i, around, kind.ToString());
            }
        }

        [Test]
        public void EveryTierCostsMoreAndNeedsAStation()
        {
            foreach (ItemKind kind in Arsenal.All)
                for (int tier = Crafts.Next(kind, 0); tier > 0 && Crafts.Next(kind, tier) > 0; tier = Crafts.Next(kind, tier))
                {
                    int next = Crafts.Next(kind, tier);
                    Assert.Greater(Sum(Crafts.Cost(kind, next)), 0, $"{kind} {next}");
                    Assert.IsNotNull(Crafts.Station(kind, next), $"{kind} {next} needs a station");
                    Assert.Greater(Crafts.Power(next), Crafts.Power(tier));
                }
        }

        [Test]
        public void NewWorldStartsWithNothing()
        {
            SaveData start = SaveData.NewWorld();
            Assert.AreEqual(SaveData.CurrentVersion, start.Version);
            Assert.IsFalse(start.Founded);
            Assert.AreEqual(0, start.Villagers.Count);
            Assert.AreEqual(0, start.Stock.Sum());
            Assert.IsTrue(start.Tiers.All(t => t == 0), "no tools at the start");
            Assert.AreEqual(Buildings.PlotCount, start.Plots.Count);
            SaveData again = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(start)).Complete();
            Assert.AreEqual(start.Stock, again.Stock);
        }

        [Test]
        public void PortalsHaveMobsOfTheirTheme()
        {
            var random = new System.Random(1);
            foreach (Theme theme in Enum.GetValues(typeof(Theme)))
                foreach (Rank rank in Enum.GetValues(typeof(Rank)))
                {
                    List<EnemyKind> band = Bestiary.Band(theme, rank, Bestiary.RaidSize(rank), () => (float)random.NextDouble());
                    Assert.AreEqual(Bestiary.RaidSize(rank), band.Count);
                    foreach (EnemyKind kind in band) Assert.IsFalse(Bestiary.Stats(kind).Boss || kind == EnemyKind.Dummy);
                }
        }

        [Test]
        public void SwingsAreNamedAsPlayerSeesThem()
        {
            Vector3 up = Vector3.up, forward = Vector3.forward;
            Assert.AreEqual(Swing.Left, Arsenal.Classify(Vector3.left, forward, forward));
            Assert.AreEqual(Swing.Right, Arsenal.Classify(Vector3.right, forward, forward));
            Assert.AreEqual(Swing.Overhead, Arsenal.Classify(Vector3.down, forward, forward));
            Assert.AreEqual(Swing.Uppercut, Arsenal.Classify(up, forward, forward));
            Assert.AreEqual(Swing.Thrust, Arsenal.Classify(forward, forward, forward));
            Assert.AreEqual(Swing.Left, Arsenal.Classify(Vector3.forward, Vector3.right, Vector3.right), "the player looks to the right");
        }

        [Test]
        public void TechniquesNeedOrderAndLevel()
        {
            var chain = new List<Swing> { Swing.Left, Swing.Right, Swing.Overhead };
            Assert.AreEqual(Techniques.Cross, Techniques.Find(chain, 1));
            chain = new List<Swing> { Swing.Uppercut, Swing.Overhead };
            Assert.IsNull(Techniques.Find(chain, 1));
            Assert.AreEqual(Techniques.Comet, Techniques.Find(chain, 3));
            Assert.AreEqual(Techniques.Rain, Techniques.Find(new List<Swing> { Swing.Left, Swing.Thrust, Swing.Thrust, Swing.Thrust }, 4));
            Assert.IsNull(Techniques.Find(new List<Swing> { Swing.Thrust, Swing.Left, Swing.Thrust }, 9));
        }

        [Test]
        public void AddressIsRead()
        {
            Assert.IsTrue(Session.TryParse("26.1.2.3", out string address, out ushort port));
            Assert.AreEqual(("26.1.2.3", 7777), (address, (int)port));
            Assert.IsTrue(Session.TryParse("10.0.0.5:7779", out _, out port));
            Assert.AreEqual(7779, port);
            foreach (string wrong in new[] { "", "1.2.3", "1.2.3.400", "1.2.3.4:", "1.2.3.4:99999", "7" }) Assert.IsFalse(Session.TryParse(wrong, out _, out _), wrong);
        }

        /// <summary>Word made of several vowel-like parts with given formants.</summary>
        static float[] Word(int seed, float speed, float pitch, params (float, float)[] parts)
        {
            var random = new System.Random(seed);
            var samples = new List<float>(new float[3000]);
            foreach ((float first, float second) in parts)
            {
                int length = (int)(Speech.Rate * 0.14f / speed);
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)Speech.Rate, sum = 0f;
                    for (int h = 1; h < 30; h++)
                    {
                        float hz = h * pitch;
                        float gain = Mathf.Exp(-Mathf.Pow((hz - first) / 150f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((hz - second) / 200f, 2f)) + 0.01f;
                        sum += Mathf.Sin(2f * Mathf.PI * hz * t) * gain;
                    }
                    samples.Add(sum * 0.15f * Mathf.Sin(Mathf.PI * i / length));
                }
            }
            samples.AddRange(new float[3000]);
            for (int i = 0; i < samples.Count; i++) samples[i] += ((float)random.NextDouble() - 0.5f) * 0.004f;
            return samples.ToArray();
        }

        [Test]
        public void SameWordIsCloserThanAnother()
        {
            (float, float)[] one = { (300, 2200), (700, 1200), (500, 900) }, two = { (700, 1200), (300, 800), (300, 2200) };
            float[][] sample = Speech.Analyze(Word(1, 1f, 120f, one));
            float same = Speech.Distance(sample, Speech.Analyze(Word(2, 1.25f, 130f, one)));
            float other = Speech.Distance(sample, Speech.Analyze(Word(3, 1f, 120f, two)));
            Assert.Less(same * 1.2f, other);
            Assert.AreEqual(0f, Speech.Distance(sample, sample), 0.001f);
            Assert.IsNull(Speech.Analyze(new float[16000]), "silence is not a word");
        }
    }
}
