using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Background music: a looping dombra tune (two strings tuned D–G, drone + melody, 3/4 strumming),
    /// synthesized once at startup. Volume is saved in PlayerPrefs ("dk_music").
    /// </summary>
    public class Music : MonoBehaviour
    {
        public static Music I { get; private set; }

        const string PrefKey = "dk_music";
        const float MaxVolume = 0.5f;
        const float Bpm = 116f;

        AudioSource source;
        float volume = 0.6f;

        public float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefKey, volume);
                if (source != null) source.volume = volume * MaxVolume;
            }
        }

        void Awake()
        {
            I = this;
            volume = PlayerPrefs.HasKey(PrefKey) ? PlayerPrefs.GetFloat(PrefKey) : PlayerPrefs.GetInt("dk_sound", 1) != 0 ? 0.6f : 0f;
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume * MaxVolume;
        }

        void Start()
        {
            source.clip = Synth.ToClip("dombra_loop", Compose());
            source.Play();
        }

        // Pitches (Hz)
        const float G3 = 196.00f, A3 = 220.00f, D3 = 146.83f;
        const float D4 = 293.66f, E4 = 329.63f, F4 = 349.23f, G4 = 392.00f, A4 = 440.00f, C5 = 523.25f, D5 = 587.33f;

        // Two melody notes per bar (beat 1 and beat 2½), 16 bars.
        static readonly float[,] Melody =
        {
            { A4, G4 }, { F4, G4 }, { A4, C5 }, { A4, G4 }, { F4, E4 }, { D4, F4 }, { G4, F4 }, { E4, D4 },
            { D5, C5 }, { A4, G4 }, { A4, C5 }, { D5, A4 }, { G4, F4 }, { E4, F4 }, { G4, E4 }, { D4, D4 },
        };

        /// <summary>Builds the loop. Note tails that run past the end wrap to the start, so it loops seamlessly.</summary>
        public static float[] Compose(int sampleRate = Synth.SampleRate)
        {
            float eighth = 60f / Bpm / 2f;
            int bars = Melody.GetLength(0);
            int len = Mathf.RoundToInt(bars * 6 * eighth * sampleRate);
            var mix = new float[len];
            var cache = new Dictionary<float, float[]>();
            var rnd = new System.Random(4242);

            void Note(float freq, float time, float vol)
            {
                if (!cache.TryGetValue(freq, out var wave)) cache[freq] = wave = Synth.Pluck(freq, 1.3f, rnd, sampleRate);
                int start = Mathf.RoundToInt(time * sampleRate);
                for (int i = 0; i < wave.Length; i++) mix[(start + i) % len] += wave[i] * vol;
            }

            for (int bar = 0; bar < bars; bar++)
            {
                float drone = (bar % 8) == 2 ? A3 : (bar % 8) == 6 ? G3 : D3;
                float m0 = Melody[bar, 0], m1 = Melody[bar, 1];
                float t = bar * 6 * eighth;
                float Swing() => (float)(rnd.NextDouble() - 0.5) * 0.008f;

                // Strumming: down (both strings) – up (top) – down – down+melody – up – down
                Note(drone, t + Swing(), 0.30f);
                Note(m0, t + 0.012f + Swing(), 0.42f);
                Note(m0, t + eighth + Swing(), 0.12f);
                Note(drone, t + 2 * eighth + Swing(), 0.17f);
                Note(m0, t + 2 * eighth + 0.01f + Swing(), 0.18f);
                Note(drone, t + 3 * eighth + Swing(), 0.22f);
                Note(m1, t + 3 * eighth + 0.012f + Swing(), 0.36f);
                Note(m1, t + 4 * eighth + Swing(), 0.12f);
                Note(drone, t + 5 * eighth + Swing(), 0.15f);
                Note(m1, t + 5 * eighth + 0.01f + Swing(), 0.16f);
            }

            float peak = 0f;
            foreach (float s in mix) peak = Mathf.Max(peak, Mathf.Abs(s));
            if (peak > 0f)
            {
                float k = 0.8f / peak;
                for (int i = 0; i < len; i++) mix[i] *= k;
            }
            return mix;
        }
    }
}
