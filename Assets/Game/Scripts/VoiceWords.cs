using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Words of power: the player records any word for a spell and says it while holding the wand trigger.
    /// Nothing is sent anywhere; only sound features of the words are stored on this device.
    /// </summary>
    public static class VoiceWords
    {
        const int BufferSeconds = 10, SamplesPerWord = 3;
        public const float MaxDistance = 1.75f, Margin = 1.2f;

        [Serializable]
        class Sample
        {
            public int Rune;
            public int Frames;
            public float[] Data;

            [NonSerialized] public float[][] Features;
        }

        [Serializable]
        class Book
        {
            public List<Sample> Samples = new List<Sample>();
        }

        static Book book;
        static AudioClip clip;
        static int start;
        static bool listening;

        public static string PathOverride; // for tests
        static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "words.json");
        static Book Words => book ??= Load();

        public static bool Any => Words.Samples.Count > 0;
        public static int Count(Rune rune) => Words.Samples.FindAll(s => s.Rune == (int)rune).Count;
        public static bool HasMicrophone => Microphone.devices.Length > 0;

        static Book Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new Book();
                Book loaded = JsonUtility.FromJson<Book>(File.ReadAllText(FilePath)) ?? new Book();
                foreach (Sample sample in loaded.Samples)
                {
                    int width = sample.Data.Length / sample.Frames;
                    sample.Features = new float[sample.Frames][];
                    for (int i = 0; i < sample.Frames; i++)
                    {
                        sample.Features[i] = new float[width];
                        Array.Copy(sample.Data, i * width, sample.Features[i], 0, width);
                    }
                }
                return loaded;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Words of power were not loaded: {error.Message}");
                return new Book();
            }
        }

        static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Words));
            }
            catch (IOException error)
            {
                Debug.LogWarning($"Words of power were not saved: {error.Message}");
            }
        }

        // ---------- microphone ----------

        /// <summary>The microphone works only while the wand is in the hand and at least one word is recorded.</summary>
        public static void Prepare(bool on)
        {
            if (on && Any) TurnOn();
            else if (!on) TurnOff();
        }

        static bool TurnOn()
        {
            if (clip != null) return true;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                return false;
            }
#endif
            if (!HasMicrophone) return false;
            clip = Microphone.Start(null, true, BufferSeconds, Speech.Rate);
            return clip != null;
        }

        static void TurnOff()
        {
            listening = false;
            if (clip == null) return;
            Microphone.End(null);
            UnityEngine.Object.Destroy(clip);
            clip = null;
        }

        public static void Listen()
        {
            listening = Any && clip != null;
            if (listening) start = Microphone.GetPosition(null);
        }

        /// <returns>True when one of the recorded words was heard.</returns>
        public static bool Stop(out Rune word)
        {
            word = Rune.None;
            if (!listening) return false;
            listening = false;
            return Recognize(Cut(), out word);
        }

        static float[] Cut()
        {
            int length = Microphone.GetPosition(null) - start;
            if (length < 0) length += clip.samples;
            if (length <= 0) return new float[0];
            var samples = new float[length * clip.channels];
            clip.GetData(samples, start); // wraps around the end of the looping clip
            return Mono(samples, clip.channels, clip.frequency);
        }

        /// <summary>One channel at the rate that Speech expects; some devices ignore the requested one.</summary>
        static float[] Mono(float[] samples, int channels, int rate)
        {
            if (channels == 1 && rate == Speech.Rate) return samples;
            float ratio = rate / (float)Speech.Rate;
            var result = new float[Mathf.FloorToInt(samples.Length / channels / ratio)];
            for (int i = 0; i < result.Length; i++) result[i] = samples[Mathf.Min(samples.Length / channels - 1, Mathf.RoundToInt(i * ratio)) * channels];
            return result;
        }

        // ---------- words ----------

        public static bool Recognize(float[] samples, out Rune word)
        {
            word = Rune.None;
            float[][] heard = Speech.Analyze(samples);
            if (heard == null) return false;
            float best = float.MaxValue, second = float.MaxValue;
            foreach (Rune rune in RuneRecognizer.Runes)
            {
                float distance = float.MaxValue;
                foreach (Sample sample in Words.Samples)
                    if (sample.Rune == (int)rune) distance = Mathf.Min(distance, Speech.Distance(heard, sample.Features));
                if (distance < best)
                {
                    second = best;
                    best = distance;
                    word = rune;
                }
                else second = Mathf.Min(second, distance);
            }
            if (best < MaxDistance && second > best * Margin) return true;
            word = Rune.None;
            return false;
        }

        /// <summary>Remembers one more example of a word; the oldest of three is replaced.</summary>
        public static bool Teach(Rune rune, float[] samples)
        {
            float[][] features = Speech.Analyze(samples);
            if (features == null) return false;
            int width = features[0].Length;
            var sample = new Sample { Rune = (int)rune, Frames = features.Length, Data = new float[features.Length * width], Features = features };
            for (int i = 0; i < features.Length; i++) Array.Copy(features[i], 0, sample.Data, i * width, width);
            if (Count(rune) >= SamplesPerWord) Words.Samples.Remove(Words.Samples.Find(s => s.Rune == (int)rune));
            Words.Samples.Add(sample);
            Save();
            return true;
        }

        public static void Forget(Rune rune)
        {
            Words.Samples.RemoveAll(s => s.Rune == (int)rune);
            Save();
        }

        /// <summary>Tests keep their own words only in memory.</summary>
        public static void ClearMemory() => book = new Book();

        // ---------- recording from the menu ----------

        static float recordUntil;
        static Rune recordRune;

        /// <summary>Text for the menu.</summary>
        public static string Note { get; private set; } = "";
        public static bool Recording => recordUntil > 0f;

        public static void Record(Rune rune)
        {
            if (Recording) return;
            if (!TurnOn())
            {
                Note = "Нет доступа к микрофону. Разреши его и нажми ещё раз";
                return;
            }
            recordRune = rune;
            recordUntil = Time.time + 2.4f;
            start = -1;
            Note = "Приготовься...";
        }

        /// <summary>Called by the menu every time it refreshes.</summary>
        public static void Tick()
        {
            if (!Recording) return;
            if (clip == null)
            {
                recordUntil = 0f;
                return;
            }
            float left = recordUntil - Time.time;
            if (start < 0 && left < 2f)
            {
                start = Microphone.GetPosition(null);
                Note = $"Говори слово для руны «{Spellbook.Info(recordRune).Title}»!";
            }
            if (left > 0f) return;
            recordUntil = 0f;
            Note = Teach(recordRune, Cut()) ? $"Запомнил. Примеров: {Count(recordRune)} из {SamplesPerWord}" : "Ничего не слышно, попробуй ещё раз";
        }
    }
}
