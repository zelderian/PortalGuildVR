using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Guild
{
    public enum Sound : byte
    {
        Swing, Hit, HitHeavy, Block, Parry, Hurt, Die, Growl, Howl, BowDraw, BowShot, Fire, Explosion, Ice, Heal, Zap, Push, Meteor,
        Gravity, Blades, ShieldUp, RuneFail, RuneStart, Horn, PortalOpen, Victory, Anvil, Built, Collapse, Button, Order, Awaken, Drink, Chest, Empowered,
        Chop, Mine, TreeFall, Pick, Charge, Slash, Step,
    }

    /// <summary>All sounds are synthesized on the first use, so the project needs no audio files.</summary>
    public static class Sfx
    {
        const int Rate = 22050, Voices = 20;

        enum Wave { Sine, Saw, Square, Noise }

        /// <summary>One tone or noise band sliding from one frequency to another.</summary>
        readonly struct Layer
        {
            public readonly Wave Wave;
            public readonly float From, To, Length, Volume, Delay, Attack;

            public Layer(Wave wave, float from, float to, float length, float volume, float delay = 0f, float attack = 0.004f)
            {
                Wave = wave;
                From = from;
                To = to;
                Length = length;
                Volume = volume;
                Delay = delay;
                Attack = attack;
            }
        }

        static readonly Dictionary<Sound, AudioClip> Clips = new Dictionary<Sound, AudioClip>();
        static AudioSource[] sources;
        static int next;

        public static Vector3 Ear => PlayerBody.Local != null ? PlayerBody.Local.HeadPosition : Vector3.zero;

        public static void Play(Sound sound, Vector3 position, float volume = 1f)
        {
            if (!Application.isPlaying || (position - Ear).sqrMagnitude > 45f * 45f) return;
            if (sources == null || sources[0] == null) CreateSources();
            AudioSource source = sources[next++ % Voices];
            source.transform.position = position;
            source.clip = Clip(sound);
            source.volume = volume;
            source.pitch = Random.Range(0.93f, 1.07f);
            source.Play();
        }

        static void CreateSources()
        {
            var root = new GameObject("Sounds").transform;
            sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                sources[i] = new GameObject("Voice").AddComponent<AudioSource>();
                sources[i].transform.SetParent(root, false);
                sources[i].spatialBlend = 1f;
                sources[i].minDistance = 2f;
                sources[i].maxDistance = 40f;
                sources[i].playOnAwake = false;
            }
        }

        static AudioClip Clip(Sound sound)
        {
            if (!Clips.TryGetValue(sound, out AudioClip clip) || clip == null) Clips[sound] = clip = Bake(sound.ToString(), Recipe(sound));
            return clip;
        }

        static Layer[] Recipe(Sound sound) => sound switch
        {
            Sound.Step => new[] { new Layer(Wave.Noise, 950, 260, 0.09f, 0.5f, 0f, 0.012f), new Layer(Wave.Sine, 95, 60, 0.06f, 0.35f) },
            Sound.Swing => new[] { new Layer(Wave.Noise, 700, 2600, 0.18f, 0.35f, 0f, 0.07f) },
            Sound.Hit => new[] { new Layer(Wave.Noise, 3500, 400, 0.12f, 0.8f), new Layer(Wave.Sine, 170, 70, 0.14f, 0.8f) },
            Sound.HitHeavy => new[] { new Layer(Wave.Noise, 2500, 200, 0.28f, 0.9f), new Layer(Wave.Sine, 130, 38, 0.35f, 1f) },
            Sound.Block => new[] { new Layer(Wave.Square, 520, 480, 0.12f, 0.25f), new Layer(Wave.Noise, 5000, 900, 0.1f, 0.5f), new Layer(Wave.Sine, 200, 120, 0.12f, 0.5f) },
            Sound.Parry => new[] { new Layer(Wave.Sine, 2100, 2080, 0.7f, 0.4f), new Layer(Wave.Sine, 3170, 3150, 0.5f, 0.3f), new Layer(Wave.Noise, 7000, 2000, 0.06f, 0.6f) },
            Sound.Hurt => new[] { new Layer(Wave.Saw, 190, 90, 0.25f, 0.35f), new Layer(Wave.Noise, 900, 200, 0.2f, 0.6f) },
            Sound.Die => new[] { new Layer(Wave.Saw, 230, 45, 0.55f, 0.35f), new Layer(Wave.Noise, 1200, 100, 0.5f, 0.45f, 0.1f) },
            Sound.Growl => new[] { new Layer(Wave.Saw, 95, 130, 0.35f, 0.4f, 0f, 0.1f), new Layer(Wave.Noise, 500, 900, 0.35f, 0.35f, 0f, 0.1f) },
            Sound.Howl => new[] { new Layer(Wave.Sine, 280, 520, 0.5f, 0.35f, 0f, 0.2f), new Layer(Wave.Sine, 520, 380, 0.7f, 0.35f, 0.45f, 0.05f) },
            Sound.BowDraw => new[] { new Layer(Wave.Noise, 300, 900, 0.35f, 0.25f, 0f, 0.15f) },
            Sound.BowShot => new[] { new Layer(Wave.Square, 190, 120, 0.12f, 0.3f), new Layer(Wave.Noise, 3000, 800, 0.2f, 0.5f) },
            Sound.Fire => new[] { new Layer(Wave.Noise, 400, 2200, 0.45f, 0.8f, 0f, 0.05f), new Layer(Wave.Sine, 110, 60, 0.35f, 0.6f) },
            Sound.Explosion => new[] { new Layer(Wave.Noise, 2600, 70, 0.8f, 1f), new Layer(Wave.Sine, 90, 28, 0.7f, 1f) },
            Sound.Ice => new[] { new Layer(Wave.Sine, 2600, 1300, 0.35f, 0.3f), new Layer(Wave.Sine, 3900, 2500, 0.25f, 0.2f, 0.06f), new Layer(Wave.Noise, 8000, 4000, 0.3f, 0.35f) },
            Sound.Heal => new[] { new Layer(Wave.Sine, 523, 523, 0.5f, 0.3f, 0f, 0.03f), new Layer(Wave.Sine, 659, 659, 0.5f, 0.3f, 0.12f, 0.03f), new Layer(Wave.Sine, 784, 784, 0.7f, 0.3f, 0.24f, 0.03f) },
            Sound.Zap => new[] { new Layer(Wave.Saw, 1800, 120, 0.22f, 0.4f), new Layer(Wave.Noise, 9000, 1500, 0.3f, 0.7f), new Layer(Wave.Sine, 70, 35, 0.4f, 0.7f) },
            Sound.Push => new[] { new Layer(Wave.Noise, 200, 1500, 0.3f, 0.8f, 0f, 0.03f), new Layer(Wave.Sine, 70, 140, 0.3f, 0.8f) },
            Sound.Meteor => new[] { new Layer(Wave.Noise, 300, 1800, 1.1f, 0.6f, 0f, 0.8f), new Layer(Wave.Saw, 420, 90, 1.1f, 0.15f, 0f, 0.5f) },
            Sound.Gravity => new[] { new Layer(Wave.Sine, 60, 110, 1.4f, 0.8f, 0f, 0.3f), new Layer(Wave.Sine, 63, 118, 1.4f, 0.6f, 0f, 0.3f) },
            Sound.Blades => new[] { new Layer(Wave.Sine, 900, 1500, 0.4f, 0.25f, 0f, 0.1f), new Layer(Wave.Noise, 5000, 8000, 0.4f, 0.25f, 0f, 0.1f) },
            Sound.ShieldUp => new[] { new Layer(Wave.Sine, 220, 440, 0.4f, 0.5f, 0f, 0.05f), new Layer(Wave.Sine, 330, 660, 0.4f, 0.3f, 0f, 0.05f) },
            Sound.RuneFail => new[] { new Layer(Wave.Square, 160, 110, 0.18f, 0.2f), new Layer(Wave.Square, 120, 80, 0.2f, 0.2f, 0.15f) },
            Sound.RuneStart => new[] { new Layer(Wave.Sine, 700, 1100, 0.15f, 0.15f, 0f, 0.04f) },
            Sound.Horn => new[] { new Layer(Wave.Saw, 146, 147, 1.6f, 0.4f, 0f, 0.15f), new Layer(Wave.Saw, 220, 219, 1.6f, 0.3f, 0f, 0.2f), new Layer(Wave.Sine, 73, 73, 1.6f, 0.5f, 0f, 0.1f) },
            Sound.PortalOpen => new[] { new Layer(Wave.Sine, 50, 190, 1.5f, 0.8f, 0f, 0.4f), new Layer(Wave.Noise, 200, 3000, 1.5f, 0.3f, 0f, 0.9f), new Layer(Wave.Sine, 600, 1200, 0.8f, 0.15f, 0.7f, 0.2f) },
            Sound.Victory => new[]
            {
                new Layer(Wave.Saw, 392, 392, 0.22f, 0.25f), new Layer(Wave.Saw, 523, 523, 0.22f, 0.25f, 0.18f), new Layer(Wave.Saw, 659, 659, 0.22f, 0.25f, 0.36f),
                new Layer(Wave.Saw, 784, 784, 0.9f, 0.3f, 0.54f), new Layer(Wave.Sine, 392, 392, 0.9f, 0.4f, 0.54f),
            },
            Sound.Anvil => new[] { new Layer(Wave.Sine, 1450, 1440, 0.8f, 0.4f), new Layer(Wave.Sine, 2330, 2320, 0.6f, 0.3f), new Layer(Wave.Noise, 6000, 1500, 0.05f, 0.8f) },
            Sound.Built => new[] { new Layer(Wave.Sine, 440, 440, 0.25f, 0.4f), new Layer(Wave.Sine, 660, 660, 0.5f, 0.4f, 0.15f), new Layer(Wave.Noise, 1500, 300, 0.4f, 0.5f) },
            Sound.Collapse => new[] { new Layer(Wave.Noise, 1200, 80, 1.3f, 1f), new Layer(Wave.Sine, 60, 25, 1f, 0.8f), new Layer(Wave.Noise, 3000, 300, 0.4f, 0.6f, 0.4f) },
            Sound.Button => new[] { new Layer(Wave.Sine, 880, 660, 0.07f, 0.3f), new Layer(Wave.Noise, 3000, 1000, 0.03f, 0.3f) },
            Sound.Order => new[] { new Layer(Wave.Square, 330, 330, 0.1f, 0.18f), new Layer(Wave.Square, 495, 495, 0.18f, 0.18f, 0.1f) },
            Sound.Awaken => new[] { new Layer(Wave.Sine, 220, 880, 1.2f, 0.4f, 0f, 0.5f), new Layer(Wave.Sine, 1320, 1320, 1.2f, 0.25f, 0.8f, 0.02f), new Layer(Wave.Noise, 500, 7000, 1f, 0.3f, 0f, 0.8f) },
            Sound.Drink => new[] { new Layer(Wave.Sine, 300, 480, 0.12f, 0.5f), new Layer(Wave.Sine, 280, 500, 0.12f, 0.5f, 0.18f), new Layer(Wave.Sine, 320, 540, 0.14f, 0.5f, 0.36f) },
            Sound.Chest => new[] { new Layer(Wave.Noise, 300, 900, 0.5f, 0.5f, 0f, 0.2f), new Layer(Wave.Sine, 1046, 1046, 0.6f, 0.25f, 0.4f), new Layer(Wave.Sine, 1568, 1568, 0.7f, 0.2f, 0.5f) },
            Sound.Chop => new[] { new Layer(Wave.Noise, 2200, 500, 0.08f, 0.9f), new Layer(Wave.Square, 210, 130, 0.09f, 0.35f), new Layer(Wave.Sine, 320, 180, 0.12f, 0.5f) },
            Sound.Mine => new[] { new Layer(Wave.Sine, 1750, 1650, 0.18f, 0.3f), new Layer(Wave.Noise, 5500, 900, 0.1f, 0.9f), new Layer(Wave.Sine, 160, 80, 0.12f, 0.6f) },
            Sound.TreeFall => new[] { new Layer(Wave.Noise, 900, 2400, 0.9f, 0.35f, 0f, 0.5f), new Layer(Wave.Saw, 90, 160, 0.5f, 0.2f, 0f, 0.2f), new Layer(Wave.Noise, 1800, 90, 0.8f, 1f, 0.95f), new Layer(Wave.Sine, 75, 35, 0.5f, 1f, 0.95f) },
            Sound.Pick => new[] { new Layer(Wave.Noise, 1800, 3600, 0.12f, 0.5f, 0f, 0.03f), new Layer(Wave.Sine, 620, 930, 0.1f, 0.25f, 0.05f) },
            Sound.Charge => new[] { new Layer(Wave.Sine, 330, 990, 0.45f, 0.35f, 0f, 0.1f), new Layer(Wave.Sine, 495, 1485, 0.45f, 0.25f, 0.05f, 0.1f), new Layer(Wave.Noise, 2000, 8000, 0.4f, 0.2f, 0f, 0.2f) },
            Sound.Slash => new[] { new Layer(Wave.Noise, 6000, 700, 0.45f, 0.8f, 0f, 0.02f), new Layer(Wave.Saw, 1400, 220, 0.35f, 0.2f), new Layer(Wave.Sine, 180, 60, 0.3f, 0.7f) },
            _ => new[] { new Layer(Wave.Sine, 880, 1760, 0.3f, 0.3f), new Layer(Wave.Sine, 1320, 2640, 0.3f, 0.2f, 0.08f) },
        };

        static AudioClip Bake(string name, Layer[] layers)
        {
            float length = 0f;
            foreach (Layer layer in layers) length = Mathf.Max(length, layer.Delay + layer.Length);
            var samples = new float[Mathf.CeilToInt((length + 0.02f) * Rate)];
            foreach (Layer layer in layers) Mix(samples, layer);
            for (int i = 0; i < samples.Length; i++) samples[i] = (float)Math.Tanh(samples[i]);
            return ToClip(name, samples);
        }

        static AudioClip ToClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static void Mix(float[] samples, Layer layer)
        {
            var random = new System.Random(7);
            int start = (int)(layer.Delay * Rate), count = (int)(layer.Length * Rate);
            float phase = 0f, low = 0f, lower = 0f;
            for (int i = 0; i < count && start + i < samples.Length; i++)
            {
                float t = i / (float)count;
                float frequency = layer.From * Mathf.Pow(layer.To / layer.From, t);
                phase = (phase + frequency / Rate) % 1f;
                float value;
                if (layer.Wave == Wave.Noise)
                {
                    // White noise through a moving low-pass filter.
                    float k = 1f - Mathf.Exp(-2f * Mathf.PI * frequency / Rate);
                    low += k * ((float)random.NextDouble() * 2f - 1f - low);
                    lower += k * (low - lower);
                    value = lower * 2.2f;
                }
                else value = layer.Wave switch { Wave.Sine => Mathf.Sin(phase * 2f * Mathf.PI), Wave.Saw => phase * 2f - 1f, _ => phase < 0.5f ? 1f : -1f };
                float envelope = Mathf.Min(1f, i / (float)Rate / layer.Attack) * Mathf.Pow(1f - t, 1.6f);
                samples[start + i] += value * envelope * layer.Volume;
            }
        }

        // ---------- background loops ----------

        public enum Mood { Home, Dungeon, Battle }

        /// <summary>Wind with a quiet chord for the settlement, a low hum with drips for dungeons, drums for a fight.</summary>
        public static AudioClip Loop(Mood mood)
        {
            const float length = 8f;
            var samples = new float[(int)(length * Rate)];
            var random = new System.Random(3);
            bool battle = mood == Mood.Battle, dungeon = mood == Mood.Dungeon;
            float[] chord = battle ? new[] { 55f, 82.4f } : dungeon ? new[] { 49f, 51.5f, 73.4f } : new[] { 110f, 164.8f, 220f, 277.2f };
            // Whole number of periods per loop, so the end meets the beginning.
            for (int c = 0; c < chord.Length; c++) chord[c] = Mathf.Round(chord[c] * length) / length;
            float tone = dungeon ? 0.12f : battle ? 0.1f : 0.035f, low = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, value = 0f;
                for (int c = 0; c < chord.Length; c++)
                    value += Mathf.Sin(2f * Mathf.PI * chord[c] * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (c + 1) / length * t)) * tone;
                float wind = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 2f / length * t);
                low += (dungeon ? 0.01f : 0.03f + 0.03f * wind) * ((float)random.NextDouble() * 2f - 1f - low);
                float edge = Mathf.Clamp01(Mathf.Min(t, length - t) / 0.3f); // noise cannot be periodic, fade it
                samples[i] = value + low * (battle ? 0.1f : 0.5f) * edge;
            }
            if (battle)
                foreach ((float beat, float power) in new[] { (0f, 1f), (0.75f, 0.5f), (1f, 0.9f), (1.5f, 0.5f), (1.75f, 0.6f) })
                    for (int bar = 0; bar < 4; bar++) Mix(samples, new Layer(Wave.Sine, 120, 40, 0.35f, 0.6f * power, bar * 2f + beat));
            if (dungeon)
                for (int i = 0; i < 4; i++) Mix(samples, new Layer(Wave.Sine, 1500 + 300 * i, 900, 0.12f, 0.06f, 0.7f + i * 1.9f));
            return ToClip(mood.ToString(), samples);
        }
    }
}
