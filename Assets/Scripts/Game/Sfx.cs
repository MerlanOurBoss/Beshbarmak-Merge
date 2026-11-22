using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Sound effects, synthesized like in the prototype: a "dombra" pluck per pitch (cached) and a low thump.
    /// Volume is saved in PlayerPrefs ("dk_sfx").
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }

        const string PrefKey = "dk_sfx";
        const float Master = 0.55f;
        static readonly int[] Steps = { 0, 3, 5, 7, 10, 12, 15, 17, 19, 22, 24, 27 };

        [SerializeField] int voiceCount = 24;

        readonly Dictionary<int, AudioClip> plucks = new();
        readonly System.Random rnd = new();
        AudioClip thump;
        AudioSource[] voices;
        int nextVoice;
        float volume = 1f;
        float lastImpact;

        public float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefKey, volume);
            }
        }

        public static float Note(int i) => 293.66f * Mathf.Pow(2f, Steps[Mathf.Clamp(i, 0, Steps.Length - 1)] / 12f);

        void Awake()
        {
            I = this;
            // The first version only had an on/off switch ("dk_sound").
            volume = PlayerPrefs.HasKey(PrefKey) ? PlayerPrefs.GetFloat(PrefKey) : PlayerPrefs.GetInt("dk_sound", 1) != 0 ? 1f : 0f;
            voices = new AudioSource[voiceCount];
            for (int i = 0; i < voices.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                voices[i] = s;
            }
            thump = Synth.ToClip("thump", Synth.Thump());
        }

        public void Pluck(float freq, float delay = 0f, float vol = 0.5f) => Play(GetPluck(freq), delay, vol);
        public void Thump(float vol = 0.2f, float delay = 0f) => Play(thump, delay, vol);

        public void Merge(int level)
        {
            float n = Note(level);
            Pluck(n, 0f, 0.5f);
            Pluck(n * 1.5f, 0.05f, 0.22f);
            if (level >= 7) Pluck(n * 2f, 0.1f, 0.2f);
        }

        public void Toy()
        {
            for (int k = 0; k < 7; k++) Pluck(Note(k + 4), k * 0.085f, 0.4f);
        }

        public void Over()
        {
            int[] notes = { 7, 5, 3, 0 };
            for (int i = 0; i < notes.Length; i++) Pluck(Note(notes[i]) / 2f, i * 0.2f, 0.45f);
        }

        public void Achievement()
        {
            Pluck(Note(5), 0f, 0.35f);
            Pluck(Note(7), 0.09f, 0.35f);
            Pluck(Note(10), 0.18f, 0.4f);
        }

        public void Spoon()
        {
            Pluck(Note(9), 0f, 0.35f);
            Pluck(Note(6), 0.07f, 0.3f);
        }

        public void Shake()
        {
            Thump(0.3f);
            Thump(0.22f, 0.13f);
            Pluck(Note(0) / 2f, 0f, 0.3f);
            Pluck(Note(3) / 2f, 0.06f, 0.3f);
        }

        public void HelperGained()
        {
            Pluck(Note(8), 0f, 0.3f);
            Pluck(Note(11), 0.06f, 0.3f);
        }

        /// <summary>Soft knock when a dish lands hard. Rate-limited so piles don't rattle.</summary>
        public void Impact(float speed)
        {
            if (Time.unscaledTime - lastImpact < 0.06f) return;
            lastImpact = Time.unscaledTime;
            Thump(Mathf.Clamp((speed - 3f) / 40f, 0.02f, 0.1f));
        }

        void Play(AudioClip clip, float delay, float vol)
        {
            if (volume <= 0f || clip == null) return;
            var s = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            s.Stop();
            s.clip = clip;
            s.volume = Mathf.Clamp01(vol * Master * volume);
            if (delay <= 0f) s.Play();
            else s.PlayScheduled(AudioSettings.dspTime + delay);
        }

        AudioClip GetPluck(float freq)
        {
            int key = Mathf.RoundToInt(freq);
            if (!plucks.TryGetValue(key, out var clip))
            {
                clip = Synth.ToClip("pluck_" + key, Synth.Pluck(freq, 1.1f, rnd));
                plucks[key] = clip;
            }
            return clip;
        }
    }
}
