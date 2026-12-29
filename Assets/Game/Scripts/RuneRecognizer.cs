using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    public enum Rune { None, Triangle, Circle, Zigzag, Vee, Peak, Bolt, Spiral, Star, Hourglass }

    /// <summary>
    /// Compares a 2D stroke with templates. Size, position, drawing direction and
    /// (for closed shapes) the starting corner do not matter; tilt and stretching are tolerated.
    /// </summary>
    public static class RuneRecognizer
    {
        const int SampleCount = 32;
        const float MinStrokeLength = 0.15f; // metres
        // Distance between the ends as a fraction of stroke length. In between both kinds are tried.
        const float MaxClosedGap = 0.35f, MinOpenGap = 0.2f;
        static readonly float[] Stretches = { 0.6f, 0.8f, 1f, 1.3f, 1.7f, 2.2f }; // width to height
        static readonly float[] Tilts = { -20f, -10f, 0f, 10f, 20f };

        class Template
        {
            public Rune Rune;
            public bool Closed;
            public Vector2[] Points;
            public float MinGap; // open shapes: smaller distance between the ends means another rune
        }

        public static readonly Rune[] Runes =
        {
            Rune.Triangle, Rune.Circle, Rune.Zigzag, Rune.Vee, Rune.Peak, Rune.Bolt, Rune.Spiral, Rune.Star, Rune.Hourglass,
        };

        static readonly Template[] Templates = BuildTemplates();

        /// <param name="score">0..1, where 1 is a perfect match.</param>
        public static Rune Recognize(IReadOnlyList<Vector2> stroke, out float score, float minScore = 0.6f)
        {
            score = 0f;
            float length = Length(stroke);
            if (stroke.Count < 5 || length < MinStrokeLength || IsLine(stroke)) return Rune.None;

            float gap = Vector2.Distance(stroke[0], stroke[stroke.Count - 1]) / length;
            Vector2[] points = Normalize(Resample(stroke, SampleCount));
            Rune best = Rune.None;

            foreach (Template template in Templates)
            {
                if (template.Rune is Rune.Vee or Rune.Peak && !IsCorner(stroke, template.Rune == Rune.Peak)) continue;
                if (template.Closed ? gap > MaxClosedGap : gap < template.MinGap) continue;
                float s = Mathf.Clamp01(1f - BestDistance(points, template) / 0.5f);
                if (s <= score || (template.Rune is Rune.Vee or Rune.Peak && s < 0.7f)) continue;
                score = s;
                best = template.Rune;
            }
            return score >= minScore ? best : Rune.None;
        }

        static float BestDistance(Vector2[] points, Template template)
        {
            float best = float.MaxValue;
            int shifts = template.Closed ? SampleCount : 1;
            foreach (float tilt in Tilts)
            {
                Vector2[] rotated = Rotate(points, tilt);
                for (int shift = 0; shift < shifts; shift++)
                {
                    best = Mathf.Min(best, Distance(rotated, template.Points, shift, false, best));
                    best = Mathf.Min(best, Distance(rotated, template.Points, shift, true, best));
                }
            }
            return best;
        }

        static float Distance(Vector2[] a, Vector2[] b, int shift, bool reversed, float giveUpAt)
        {
            float sum = 0f;
            for (int i = 0; i < SampleCount; i++)
            {
                int j = (i + shift) % SampleCount;
                if (reversed) j = SampleCount - 1 - j;
                sum += Vector2.Distance(a[i], b[j]);
                if (sum >= giveUpAt * SampleCount) return giveUpAt;
            }
            return sum / SampleCount;
        }

        static float Length(IReadOnlyList<Vector2> points)
        {
            float sum = 0f;
            for (int i = 1; i < points.Count; i++) sum += Vector2.Distance(points[i - 1], points[i]);
            return sum;
        }

        static Vector2[] Resample(IReadOnlyList<Vector2> points, int count)
        {
            var result = new Vector2[count];
            float step = Length(points) / (count - 1);
            float walked = 0f;
            int segment = 1;
            result[0] = points[0];
            for (int i = 1; i < count - 1; i++)
            {
                float target = step * i;
                while (segment < points.Count - 1 &&
                       walked + Vector2.Distance(points[segment - 1], points[segment]) < target)
                {
                    walked += Vector2.Distance(points[segment - 1], points[segment]);
                    segment++;
                }
                float segmentLength = Vector2.Distance(points[segment - 1], points[segment]);
                float t = segmentLength > 0f ? (target - walked) / segmentLength : 0f;
                result[i] = Vector2.Lerp(points[segment - 1], points[segment], t);
            }
            result[count - 1] = points[points.Count - 1];
            return result;
        }

        static Vector2[] Normalize(Vector2[] points)
        {
            Vector2 center = Vector2.zero, min = points[0], max = points[0];
            foreach (Vector2 p in points)
            {
                center += p;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            center /= points.Length;
            float size = Mathf.Max(max.x - min.x, max.y - min.y, 0.0001f);
            for (int i = 0; i < points.Length; i++) points[i] = (points[i] - center) / size;
            return points;
        }

        static Vector2[] Rotate(Vector2[] points, float degrees)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            var result = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                result[i] = new Vector2(points[i].x * c - points[i].y * s, points[i].x * s + points[i].y * c);
            return result;
        }

        /// <summary>Ideal drawing of a rune in a square from -1 to 1.</summary>
        public static Vector2[] Shape(Rune rune)
        {
            switch (rune)
            {
                case Rune.Triangle: return new Vector2[] { new(0f, 1f), new(1f, -0.7f), new(-1f, -0.7f), new(0f, 1f) };
                case Rune.Zigzag: return new Vector2[] { new(-1f, 1f), new(1f, 1f), new(-1f, -1f), new(1f, -1f) };
                case Rune.Vee: return new Vector2[] { new(-1f, 1f), new(0f, -1f), new(1f, 1f) };
                case Rune.Peak: return new Vector2[] { new(-1f, -1f), new(0f, 1f), new(1f, -1f) };
                case Rune.Bolt: return new Vector2[] { new(-1f, -1f), new(-1f, 1f), new(1f, -1f), new(1f, 1f) };
                case Rune.Hourglass: return new Vector2[] { new(-1f, 1f), new(1f, 1f), new(-1f, -1f), new(1f, -1f), new(-1f, 1f) };
                case Rune.Star:
                    var star = new Vector2[6];
                    for (int i = 0; i < star.Length; i++) star[i] = OnCircle(90f + i * 144f);
                    return star;
                case Rune.Spiral:
                    var spiral = new Vector2[40];
                    for (int i = 0; i < spiral.Length; i++) spiral[i] = OnCircle(90f - i * 18f) * ((i + 2f) / (spiral.Length + 1f));
                    return spiral;
                default:
                    var circle = new Vector2[37];
                    for (int i = 0; i < circle.Length; i++) circle[i] = OnCircle(i * 10f);
                    return circle;
            }
        }

        /// <summary>Spread across the main direction compared with the spread along it.</summary>
        static bool IsLine(IReadOnlyList<Vector2> stroke)
        {
            Vector2 middle = Vector2.zero;
            foreach (Vector2 p in stroke) middle += p / stroke.Count;
            float xx = 0f, yy = 0f, xy = 0f;
            foreach (Vector2 p in stroke)
            {
                Vector2 d = p - middle;
                xx += d.x * d.x;
                yy += d.y * d.y;
                xy += d.x * d.y;
            }
            float half = (xx + yy) / 2f, root = Mathf.Sqrt((xx - yy) * (xx - yy) / 4f + xy * xy);
            return half - root < 0.04f * (half + root);
        }

        /// <summary>The simplest runes look like any careless stroke, so their corner is checked on the stroke itself.</summary>
        static bool IsCorner(IReadOnlyList<Vector2> stroke, bool up)
        {
            Vector2 start = stroke[0], chord = stroke[stroke.Count - 1] - start;
            if (Mathf.Abs(chord.x) < 2f * Mathf.Abs(chord.y)) return false; // the ends must be at the same height
            if (chord.x < 0f)
            {
                start += chord;
                chord = -chord;
            }
            float width = chord.magnitude, far = 0f, along = 0f;
            foreach (Vector2 point in stroke)
            {
                Vector2 from = point - start;
                float height = (chord.x * from.y - chord.y * from.x) / width;
                if (Mathf.Abs(height) <= Mathf.Abs(far)) continue;
                far = height;
                along = Vector2.Dot(from, chord) / (width * width);
            }
            return far > 0f == up && Mathf.Abs(far) > 0.35f * width && along > 0.2f && along < 0.8f;
        }

        static Vector2 OnCircle(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        static Template[] BuildTemplates()
        {
            var templates = new List<Template>();
            foreach (float stretch in Stretches)
            {
                foreach (Rune rune in Runes) Add(rune, Shape(rune));

                void Add(Rune rune, Vector2[] points)
                {
                    for (int i = 0; i < points.Length; i++) points[i].x *= stretch;
                    templates.Add(Make(rune, (points[0] - points[points.Length - 1]).sqrMagnitude < 0.01f, points));
                }
            }
            return templates.ToArray();
        }

        static Template Make(Rune rune, bool closed, Vector2[] points) =>
            new Template
            {
                Rune = rune, Closed = closed, Points = Normalize(Resample(points, SampleCount)),
                MinGap = Mathf.Min(MinOpenGap, 0.6f * Vector2.Distance(points[0], points[points.Length - 1]) / Length(points)),
            };
    }
}
