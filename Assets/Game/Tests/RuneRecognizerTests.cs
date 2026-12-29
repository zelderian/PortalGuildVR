using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Guild.Tests
{
    public class RuneRecognizerTests
    {
        static readonly Vector2[] Triangle = { new(0, 1), new(1, -0.7f), new(-1, -0.7f), new(0, 1) };
        static readonly Vector2[] Zigzag = { new(-1, 1), new(1, 1), new(-1, -1), new(1, -1) };

        static Vector2[] Circle()
        {
            var points = new Vector2[41];
            for (int i = 0; i < points.Length; i++)
            {
                float a = i / 40f * Mathf.PI * 2f + 1f;
                points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return points;
        }

        // Simulates a hand: jitter, tilt, size and offset.
        static List<Vector2> Draw(Vector2[] shape, int seed, bool reverse = false)
        {
            var random = new System.Random(seed);
            float Noise(float range) => ((float)random.NextDouble() * 2f - 1f) * range;
            float scale = 0.2f + Noise(0.08f), tilt = Noise(15f) * Mathf.Deg2Rad;
            var offset = new Vector2(Noise(2f), Noise(2f));
            var result = new List<Vector2>();
            for (int i = 1; i < shape.Length; i++)
                for (int k = 0; k < 12; k++)
                {
                    Vector2 p = Vector2.Lerp(shape[i - 1], shape[i], k / 11f) + new Vector2(Noise(0.07f), Noise(0.07f));
                    p = new Vector2(p.x * Mathf.Cos(tilt) - p.y * Mathf.Sin(tilt), p.x * Mathf.Sin(tilt) + p.y * Mathf.Cos(tilt));
                    result.Add(p * scale + offset);
                }
            if (reverse) result.Reverse();
            return result;
        }

        [Test]
        public void RecognizesShakyRunes([Values] bool reverse)
        {
            for (int seed = 0; seed < 50; seed++)
            {
                Assert.AreEqual(Rune.Triangle, RuneRecognizer.Recognize(Draw(Triangle, seed, reverse), out _), $"triangle {seed}");
                Assert.AreEqual(Rune.Zigzag, RuneRecognizer.Recognize(Draw(Zigzag, seed, reverse), out _), $"zigzag {seed}");
            }
        }

        [Test]
        public void RecognizesZigzagFromPlayerScreenshot()
        {
            // Wide Z drawn with a mouse, screen pixels. It used to score 59%.
            var corners = new Vector2[] { new(425, -267), new(530, -262), new(677, -268), new(660, -290), new(485, -385), new(463, -410), new(677, -425) };
            var points = new List<Vector2>();
            for (int i = 1; i < corners.Length; i++)
                for (int k = 0; k < 8; k++) points.Add(Vector2.Lerp(corners[i - 1], corners[i], k / 7f) * 0.001f);
            Assert.AreEqual(Rune.Zigzag, RuneRecognizer.Recognize(points, out float score));
            Assert.Greater(score, 0.8f);
        }

        [Test]
        public void EveryRuneIsTellable([ValueSource(typeof(RuneRecognizer), nameof(RuneRecognizer.Runes))] Rune rune, [Values(0.75f, 1f, 1.4f)] float stretch)
        {
            Vector2[] shape = System.Array.ConvertAll(RuneRecognizer.Shape(rune), p => new Vector2(p.x * stretch, p.y));
            int wrong = 0;
            string seen = "";
            for (int seed = 0; seed < 60; seed++)
            {
                // Curves consist of many short parts: less noise on each.
                Rune result = RuneRecognizer.Recognize(shape.Length > 10 ? Smooth(shape, seed) : Draw(shape, seed), out float score);
                if (result == rune) continue;
                wrong++;
                seen += $"{result} {score:F2}, ";
            }
            Assert.LessOrEqual(wrong, 3, $"{rune}: {seen}");
        }

        static List<Vector2> Smooth(Vector2[] shape, int seed)
        {
            var random = new System.Random(seed);
            float a = (float)random.NextDouble() * 6f, strength = 0.06f;
            var result = new List<Vector2>();
            for (int i = 0; i < shape.Length; i++)
                result.Add((shape[i] + new Vector2(Mathf.Sin(a + i * 0.4f), Mathf.Cos(a * 2f + i * 0.5f)) * strength) * 0.2f);
            return result;
        }

        [Test]
        public void RecognizesStretchedRunes([Values(0.6f, 0.8f, 1.2f, 1.6f, 2.2f)] float stretch)
        {
            for (int seed = 0; seed < 50; seed++)
            {
                Assert.AreEqual(Rune.Zigzag, RuneRecognizer.Recognize(Draw(Stretch(Zigzag), seed), out _), $"zigzag {seed}");
                Assert.AreEqual(Rune.Triangle, RuneRecognizer.Recognize(Draw(Stretch(Triangle), seed), out _), $"triangle {seed}");
            }
            Assert.AreEqual(Rune.Circle, RuneRecognizer.Recognize(Stretch(Circle()), out _), "circle");

            Vector2[] Stretch(Vector2[] shape) => System.Array.ConvertAll(shape, p => new Vector2(p.x * stretch, p.y));
        }

        [Test]
        public void RejectsOtherShapes()
        {
            var shapes = new Dictionary<string, Vector2[]>
            {
                ["L"] = new Vector2[] { new(-1, 1), new(-1, -1), new(1, -1) },
                ["M"] = new Vector2[] { new(-1, -1), new(-0.6f, 1), new(0, -0.5f), new(0.6f, 1), new(1, -1) },
            };
            foreach (KeyValuePair<string, Vector2[]> shape in shapes)
                for (int seed = 0; seed < 20; seed++)
                {
                    Rune rune = RuneRecognizer.Recognize(Draw(shape.Value, seed), out float score);
                    Assert.AreEqual(Rune.None, rune, $"{shape.Key} {seed}: {score}");
                }
        }

        [Test]
        public void RecognizesCircle([Values] bool reverse)
        {
            // Little jitter: the circle already consists of many short segments.
            var points = new List<Vector2>();
            foreach (Vector2 p in Circle()) points.Add(new Vector2(p.x, p.y * 0.85f) * 0.2f);
            if (reverse) points.Reverse();
            Assert.AreEqual(Rune.Circle, RuneRecognizer.Recognize(points, out _));
        }

        [Test]
        public void RejectsLineAndTinyStroke()
        {
            Assert.AreEqual(Rune.None, RuneRecognizer.Recognize(Draw(new Vector2[] { new(-1, 0), new(1, 0) }, 1), out _));
            var tiny = new List<Vector2>();
            foreach (Vector2 p in Triangle) { tiny.Add(p * 0.01f); tiny.Add(p * 0.01f); }
            Assert.AreEqual(Rune.None, RuneRecognizer.Recognize(tiny, out _));
        }
    }
}
