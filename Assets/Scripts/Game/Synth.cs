using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Sound synthesis shared by effects and music.</summary>
    public static class Synth
    {
        public const int SampleRate = 44100;

        /// <summary>Plucked string (Karplus–Strong), like the prototype's dombra sound.</summary>
        public static float[] Pluck(float freq, float seconds, System.Random rnd, int sampleRate = SampleRate)
        {
            int len = Mathf.Max(1, (int)(sampleRate * seconds));
            var d = new float[len];
            int n = Mathf.Max(2, Mathf.RoundToInt(sampleRate / freq));
            float prev = 0f;
            for (int i = 0; i <= n && i < len; i++)
            {
                prev = prev * 0.45f + ((float)rnd.NextDouble() * 2f - 1f) * 0.55f;
                d[i] = prev;
            }
            for (int i = n + 1; i < len; i++) d[i] = 0.4985f * (d[i - n] + d[i - n - 1]);
            int fade = Mathf.Min(3000, len);
            for (int i = len - fade; i < len; i++) d[i] *= (len - i) / (float)fade;
            return d;
        }

        /// <summary>Short low "thump": a sine sweeping 240 → 70 Hz with a fast decay.</summary>
        public static float[] Thump(int sampleRate = SampleRate)
        {
            int len = (int)(sampleRate * 0.2f);
            var d = new float[len];
            double phase = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sampleRate;
                float f = t < 0.12f ? 240f * Mathf.Pow(70f / 240f, t / 0.12f) : 70f;
                float env = Mathf.Pow(0.00625f, Mathf.Min(t, 0.16f) / 0.16f);
                phase += 2.0 * Mathf.PI * f / sampleRate;
                d[i] = (float)System.Math.Sin(phase) * env;
            }
            return d;
        }

        public static AudioClip ToClip(string name, float[] data, int sampleRate = SampleRate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
