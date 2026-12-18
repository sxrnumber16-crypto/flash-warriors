using System.Collections.Generic;
using UnityEngine;

namespace NeonClash
{
    /// Synthesized sound effects (no audio files). Same recipes as the HTML/Godot builds.
    public sealed class Sfx : MonoBehaviour
    {
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private AudioSource _source;
        public bool Enabled = true;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _clips["punch"] = NoiseHit(0.09f, 0.55f, 700f);
            _clips["kick"] = NoiseHit(0.14f, 0.65f, 450f);
            _clips["block"] = NoiseHit(0.06f, 0.35f, 1200f);
            _clips["whiff"] = NoiseHit(0.05f, 0.16f, 1600f);
            _clips["jump"] = Sweep(0.12f, 320f, 640f, 0.2f);
            _clips["land"] = NoiseHit(0.05f, 0.25f, 300f);
            _clips["dash"] = NoiseHit(0.08f, 0.22f, 2000f);
            _clips["special"] = Sweep(0.3f, 180f, 900f, 0.4f);
            _clips["throw"] = NoiseHit(0.18f, 0.7f, 260f);
            _clips["fireball"] = NoiseHit(0.32f, 0.32f, 900f);
            _clips["ko"] = Sweep(0.6f, 400f, 60f, 0.6f);
            _clips["bell"] = Tone(0.5f, 880f, 0.3f);
        }

        public void Play(string name)
        {
            if (!Enabled) return;
            if (_clips.TryGetValue(name, out AudioClip clip))
                _source.PlayOneShot(clip);
        }

        private static AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, 22050, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip NoiseHit(float dur, float vol, float cutoff)
        {
            int n = (int)(dur * 22050);
            var samples = new float[n];
            var rng = new System.Random(42);
            float lp = 0f;
            float alpha = Mathf.Clamp01(cutoff / 11025f);
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2 - 1);
                lp += alpha * (white - lp);
                float env = 1f - i / (float)n;
                samples[i] = lp * vol * env * env;
            }
            return MakeClip("noise", samples);
        }

        private static AudioClip Sweep(float dur, float f0, float f1, float vol)
        {
            int n = (int)(dur * 22050);
            var samples = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += freq / 22050f * 2f * Mathf.PI;
                samples[i] = Mathf.Sin(phase) * vol * (1f - t * 0.6f);
            }
            return MakeClip("sweep", samples);
        }

        private static AudioClip Tone(float dur, float freq, float vol)
        {
            int n = (int)(dur * 22050);
            var samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                samples[i] = Mathf.Sin(i / 22050f * 2f * Mathf.PI * freq) * vol * (1f - t);
            }
            return MakeClip("tone", samples);
        }
    }
}
