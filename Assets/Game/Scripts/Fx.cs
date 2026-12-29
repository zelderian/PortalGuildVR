using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    /// <summary>Short visual effects, drawn on this computer only.</summary>
    public class Fx : MonoBehaviour
    {
        const int RingPoints = 40, PooledNumbers = 24;

        [SerializeField] Material glow;
        [SerializeField] Missile arrowPrefab;
        [SerializeField] Missile ballPrefab;
        [SerializeField] TextMesh numberPrefab;

        static Fx instance;
        ParticleSystem sparks;
        readonly List<Floating> numbers = new List<Floating>();
        readonly List<Line> lines = new List<Line>();
        int nextNumber;

        class Floating
        {
            public TextMesh Text;
            public Vector3 Position;
            public float Age = 10f;
        }

        class Line
        {
            public LineRenderer Renderer;
            public Vector3 Center;
            public Color Color;
            public float FromRadius, ToRadius, Age, Life;
            public bool IsRing, Steady;
        }

        public static Missile Arrow => instance.arrowPrefab;
        public static Missile Ball => instance.ballPrefab;
        public static Material Glow => instance.glow;

        public static Color RankColor(Rank rank) => rank switch
        {
            Rank.E => new Color(0.75f, 0.75f, 0.75f), Rank.D => new Color(0.4f, 0.9f, 0.4f), Rank.C => new Color(0.35f, 0.65f, 1f),
            Rank.B => new Color(0.75f, 0.4f, 1f), Rank.A => new Color(1f, 0.6f, 0.15f), _ => new Color(1f, 0.9f, 0.3f),
        };

        void Awake()
        {
            instance = this;
            // The glyph texture of the built-in font is created at run time.
            numberPrefab.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = numberPrefab.font.material.mainTexture;
            var holder = new GameObject("Sparks");
            holder.transform.SetParent(transform, false);
            sparks = holder.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = 0.5f;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = glow;
            look.maxParticleSize = 0.016f; // sparks right before the eyes must not cover the view
            sparks.Play();

            for (int i = 0; i < PooledNumbers; i++)
            {
                var number = new Floating { Text = Instantiate(numberPrefab, transform) };
                number.Text.gameObject.SetActive(false);
                numbers.Add(number);
            }
        }

        public static void Burst(Vector3 position, Color color, int count = 12, float speed = 2.5f, float size = 0.06f, float life = 0.5f)
        {
            if (instance == null) return;
            for (int i = 0; i < count; i++)
                instance.sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = position, velocity = Random.insideUnitSphere * speed + Vector3.up * speed * 0.3f, startColor = color,
                    startSize = size * Random.Range(0.6f, 1.4f), rotation = Random.value * 90f, startLifetime = life * Random.Range(0.6f, 1.3f),
                }, 1);
        }

        /// <summary>One slow particle, for smoke, embers and auras.</summary>
        public static void Puff(Vector3 position, Vector3 velocity, Color color, float size, float life)
        {
            if (instance == null) return;
            instance.sparks.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startColor = color, startSize = size, rotation = Random.value * 90f, startLifetime = life,
            }, 1);
        }

        public static void Number(Vector3 position, string text, Color color, float scale = 1f)
        {
            if (instance == null) return;
            Floating number = instance.numbers[instance.nextNumber++ % PooledNumbers];
            number.Position = position + Random.insideUnitSphere * 0.2f;
            number.Age = 0f;
            number.Text.text = text;
            number.Text.color = color;
            number.Text.transform.localScale = Vector3.one * scale;
            number.Text.gameObject.SetActive(true);
        }

        /// <summary>Wave that spreads over the ground.</summary>
        public static void Ring(Vector3 center, Color color, float radius, float time = 0.4f) => Circle(center, color, 0.2f, radius, time, false);

        /// <summary>Danger zone: the outline shows where the blow lands, the inner circle shows when.</summary>
        public static void Zone(Vector3 center, Color color, float radius, float time)
        {
            Circle(center, color, radius, radius, time, true);
            Circle(center, color, 0.1f, radius, time, true);
        }

        static void Circle(Vector3 center, Color color, float from, float to, float time, bool steady)
        {
            if (instance == null) return;
            Line line = instance.NewLine(color, time, 0.07f);
            line.IsRing = true;
            line.Steady = steady;
            line.Center = center + Vector3.up * 0.06f;
            line.FromRadius = from;
            line.ToRadius = to;
            line.Renderer.loop = true;
            line.Renderer.positionCount = RingPoints;
            Draw(line);
        }

        public static void Beam(Vector3 from, Vector3 to, Color color, float time = 0.25f, float jitter = 0.25f)
        {
            if (instance == null) return;
            Line line = instance.NewLine(color, time, 0.06f);
            line.Renderer.loop = false;
            const int parts = 8;
            line.Renderer.positionCount = parts + 1;
            for (int i = 0; i <= parts; i++)
                line.Renderer.SetPosition(i, Vector3.Lerp(from, to, i / (float)parts) + (i == 0 || i == parts ? Vector3.zero : Random.insideUnitSphere * jitter));
        }

        Line NewLine(Color color, float life, float width)
        {
            Line line = lines.Find(l => l.Age >= l.Life);
            if (line == null)
            {
                var renderer = new GameObject("Line").AddComponent<LineRenderer>();
                renderer.transform.SetParent(transform, false);
                renderer.sharedMaterial = glow;
                renderer.useWorldSpace = true;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line = new Line { Renderer = renderer };
                lines.Add(line);
            }
            line.IsRing = line.Steady = false;
            line.Age = 0f;
            line.Life = life;
            line.Color = color;
            line.Renderer.widthMultiplier = width;
            line.Renderer.startColor = line.Renderer.endColor = color;
            line.Renderer.enabled = true;
            return line;
        }

        static void Draw(Line line)
        {
            float radius = Mathf.Lerp(line.FromRadius, line.ToRadius, line.Age / line.Life);
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * Mathf.PI * 2f;
                line.Renderer.SetPosition(i, line.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
        }

        void LateUpdate()
        {
            foreach (Floating number in numbers)
            {
                if (number.Age > 0.9f) continue;
                number.Age += Time.deltaTime;
                if (number.Age > 0.9f)
                {
                    number.Text.gameObject.SetActive(false);
                    continue;
                }
                number.Text.transform.position = number.Position + Vector3.up * (number.Age * 0.9f);
                FaceCamera.Turn(number.Text.transform);
            }
            foreach (Line line in lines)
            {
                if (line.Age >= line.Life) continue;
                line.Age += Time.deltaTime;
                if (line.Age >= line.Life)
                {
                    line.Renderer.enabled = false;
                    continue;
                }
                Color color = line.Color;
                if (!line.Steady) color.a *= 1f - line.Age / line.Life;
                line.Renderer.startColor = line.Renderer.endColor = color;
                if (line.IsRing) Draw(line);
            }
        }
    }
}
