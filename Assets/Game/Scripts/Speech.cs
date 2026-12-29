using System;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Compares two recordings of a word: sound "fingerprints" (MFCC) matched with time stretching (DTW).
    /// Works offline on any device and in any language, because the player records the words.
    /// </summary>
    public static class Speech
    {
        public const int Rate = 16000;
        const int Window = 400, Step = 160, Fft = 512, Bands = 24, Features = 12;
        const int MinFrames = 12; // 0.12 s

        static readonly float[] Hamming = BuildHamming();
        static readonly float[][] Filters = BuildFilters();

        /// <returns>Features of the spoken part, or null if there is only silence.</returns>
        public static float[][] Analyze(float[] samples)
        {
            int count = samples.Length < Window ? 0 : (samples.Length - Window) / Step + 1;
            if (count < MinFrames) return null;
            var energy = new float[count];
            float loudest = 0f;
            for (int i = 0; i < count; i++)
            {
                float sum = 0f;
                for (int j = 0; j < Window; j++) sum += samples[i * Step + j] * samples[i * Step + j];
                energy[i] = Mathf.Sqrt(sum / Window);
                loudest = Mathf.Max(loudest, energy[i]);
            }
            if (loudest < 0.01f) return null;

            // Keep the part between the first and the last loud moment.
            float threshold = Mathf.Max(0.004f, loudest * 0.08f);
            int first = 0, last = count - 1;
            while (first < count && energy[first] < threshold) first++;
            while (last > first && energy[last] < threshold) last--;
            if (last - first + 1 < MinFrames) return null;

            var frames = new float[last - first + 1][];
            for (int i = 0; i < frames.Length; i++) frames[i] = Cepstrum(samples, (first + i) * Step);
            Normalize(frames);
            return frames;
        }

        /// <summary>The microphone and the room change every feature by a constant: subtract it.</summary>
        static void Normalize(float[][] frames)
        {
            for (int k = 0; k < Features; k++)
            {
                float mean = 0f, spread = 0f;
                foreach (float[] frame in frames) mean += frame[k];
                mean /= frames.Length;
                foreach (float[] frame in frames) spread += (frame[k] - mean) * (frame[k] - mean);
                spread = Mathf.Sqrt(spread / frames.Length) + 0.001f;
                foreach (float[] frame in frames) frame[k] = (frame[k] - mean) / spread;
            }
        }

        static float[] Cepstrum(float[] samples, int start)
        {
            var re = new float[Fft];
            var im = new float[Fft];
            for (int i = 0; i < Window; i++)
            {
                float before = start + i > 0 ? samples[start + i - 1] : 0f;
                re[i] = (samples[start + i] - 0.97f * before) * Hamming[i];
            }
            Transform(re, im);

            var bands = new float[Bands];
            for (int b = 0; b < Bands; b++)
            {
                float sum = 0f;
                float[] filter = Filters[b];
                for (int i = 0; i < filter.Length; i++) if (filter[i] > 0f) sum += filter[i] * (re[i] * re[i] + im[i] * im[i]);
                bands[b] = Mathf.Log(sum + 1e-7f);
            }
            var result = new float[Features];
            for (int k = 0; k < Features; k++)
                for (int b = 0; b < Bands; b++) result[k] += bands[b] * Mathf.Cos(Mathf.PI * (k + 1) * (b + 0.5f) / Bands);
            return result;
        }

        /// <summary>Average difference along the best alignment, 0 for equal recordings.</summary>
        public static float Distance(float[][] a, float[][] b)
        {
            // Too different length cannot be the same word.
            if (a.Length > b.Length * 2.2f || b.Length > a.Length * 2.2f) return float.MaxValue;
            int width = b.Length;
            var above = new float[width + 1];
            var row = new float[width + 1];
            for (int j = 1; j <= width; j++) above[j] = float.MaxValue;
            for (int i = 1; i <= a.Length; i++)
            {
                row[0] = float.MaxValue;
                for (int j = 1; j <= width; j++)
                {
                    float sum = 0f;
                    for (int k = 0; k < Features; k++)
                    {
                        float d = a[i - 1][k] - b[j - 1][k];
                        sum += d * d;
                    }
                    float best = Mathf.Min(above[j - 1], Mathf.Min(above[j], row[j - 1]));
                    row[j] = best == float.MaxValue ? best : best + Mathf.Sqrt(sum);
                }
                (above, row) = (row, above);
            }
            return above[width] / (a.Length + width);
        }

        static float[] BuildHamming()
        {
            var window = new float[Window];
            for (int i = 0; i < Window; i++) window[i] = 0.54f - 0.46f * Mathf.Cos(2f * Mathf.PI * i / (Window - 1));
            return window;
        }

        static float[][] BuildFilters()
        {
            static float Mel(float hz) => 2595f * Mathf.Log10(1f + hz / 700f);
            static float Hz(float mel) => 700f * (Mathf.Pow(10f, mel / 2595f) - 1f);
            float low = Mel(100f), high = Mel(7000f);
            var filters = new float[Bands][];
            for (int b = 0; b < Bands; b++)
            {
                float left = Hz(Mathf.Lerp(low, high, b / (Bands + 1f)));
                float middle = Hz(Mathf.Lerp(low, high, (b + 1) / (Bands + 1f)));
                float right = Hz(Mathf.Lerp(low, high, (b + 2) / (Bands + 1f)));
                filters[b] = new float[Fft / 2];
                for (int i = 0; i < filters[b].Length; i++)
                {
                    float hz = i * (float)Rate / Fft;
                    filters[b][i] = Mathf.Max(0f, Mathf.Min((hz - left) / (middle - left), (right - hz) / (right - middle)));
                }
            }
            return filters;
        }

        /// <summary>Fast Fourier transform in place, length is a power of two.</summary>
        static void Transform(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }
            for (int length = 2; length <= n; length <<= 1)
            {
                double angle = -2.0 * Math.PI / length;
                for (int k = 0; k < length / 2; k++)
                {
                    float c = (float)Math.Cos(angle * k), s = (float)Math.Sin(angle * k);
                    for (int i = k; i < n; i += length)
                    {
                        int o = i + length / 2;
                        float x = re[o] * c - im[o] * s, y = re[o] * s + im[o] * c;
                        re[o] = re[i] - x;
                        im[o] = im[i] - y;
                        re[i] += x;
                        im[i] += y;
                    }
                }
            }
        }
    }
}
