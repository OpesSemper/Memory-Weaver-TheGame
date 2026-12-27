using System;
using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>Sounds the trial set does not have yet, made from maths so they need no licence.</summary>
    public static class SynthClips
    {
        const int Rate = 48000;

        /// <summary>Hand bell: inharmonic partials with their own decay.</summary>
        public static AudioClip Bell()
        {
            float[] ratio = { 1f, 2.02f, 2.74f, 4.07f, 5.43f, 6.8f };
            float[] level = { 0.55f, 0.34f, 0.26f, 0.18f, 0.12f, 0.07f };
            float[] decay = { 1.5f, 2.2f, 3.1f, 4.6f, 6.5f, 9f };
            return Make("bell", 2.6f, t =>
            {
                float v = 0;
                for (int i = 0; i < ratio.Length; i++)
                    v += level[i] * Mathf.Exp(-decay[i] * t) * Mathf.Sin(2 * Mathf.PI * 742f * ratio[i] * t * (1 + 0.0008f * Mathf.Sin(31 * t)));
                return v * 0.42f;
            });
        }

        /// <summary>A white line being cut: a bright glass strike that falls in pitch.</summary>
        public static AudioClip LineCut()
        {
            var noise = new System.Random(3);
            return Make("line cut", 0.6f, t =>
            {
                float f = 3200 * Mathf.Exp(-t * 3.2f) + 900;
                float glass = Mathf.Sin(2 * Mathf.PI * f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * f * 1.51f * t) * 0.22f;
                float tear = ((float)noise.NextDouble() * 2 - 1) * Mathf.Exp(-t * 38);
                return (glass * Mathf.Exp(-t * 8.5f) + tear * 0.5f) * 0.6f;
            });
        }

        /// <summary>Armour gives way: low thump, then a shower of the same glass.</summary>
        public static AudioClip Shatter()
        {
            var noise = new System.Random(5);
            float last = 0;
            return Make("shatter", 1.4f, t =>
            {
                float white = (float)noise.NextDouble() * 2 - 1;
                last += (white - last) * 0.55f;
                float grains = (white - last) * Mathf.Exp(-t * 4.2f) * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * 71) * Mathf.Sin(t * 43)));
                float thump = Mathf.Sin(2 * Mathf.PI * (52 + 90 * Mathf.Exp(-t * 22)) * t) * Mathf.Exp(-t * 6);
                return thump * 0.7f + grains * 0.5f;
            });
        }

        /// <summary>Being forgotten: a breath that closes and sinks.</summary>
        public static AudioClip Fading()
        {
            var noise = new System.Random(9);
            float low = 0;
            return Make("fading", 2.8f, t =>
            {
                float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.8f));
                low += (((float)noise.NextDouble() * 2 - 1) - low) * Mathf.Lerp(0.16f, 0.015f, t / 2.8f);
                float tone = Mathf.Sin(2 * Mathf.PI * (196 - 34 * t) * t) * 0.16f + Mathf.Sin(2 * Mathf.PI * (293.7f - 58 * t) * t) * 0.09f;
                return (low * 1.5f + tone) * open * 0.55f;
            });
        }

        public static AudioClip Heartbeat() => Make("heartbeat", 1.0f, t =>
        {
            float Beat(float at, float level)
            {
                float u = t - at;
                return u < 0 ? 0 : Mathf.Sin(2 * Mathf.PI * (44 + 40 * Mathf.Exp(-u * 30)) * u) * Mathf.Exp(-u * 15) * level;
            }
            return Beat(0, 0.9f) + Beat(0.26f, 0.6f);
        });

        /// <summary>A rope pulled tight.</summary>
        public static AudioClip Rope()
        {
            var noise = new System.Random(13);
            float low = 0;
            return Make("rope", 0.34f, t =>
            {
                low += (((float)noise.NextDouble() * 2 - 1) - low) * 0.22f;
                float creak = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * (70 + 120 * t) * t)) * 0.08f;
                return (low * 1.1f + creak) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.34f)) * 0.7f;
            });
        }

        /// <summary>A step on floorboards: a dull knock with a little grit. As quiet as the recorded steps.</summary>
        public static AudioClip WoodStep(int variant)
        {
            var noise = new System.Random(20 + variant);
            float pitch = 1 + (variant - 1.5f) * 0.07f;
            float low = 0;
            return Make("wood step " + variant, 0.22f, t =>
            {
                low += (((float)noise.NextDouble() * 2 - 1) - low) * 0.25f;
                float body = Mathf.Sin(2 * Mathf.PI * 118 * pitch * t) * Mathf.Exp(-t * 34);
                float board = Mathf.Sin(2 * Mathf.PI * 287 * pitch * t) * Mathf.Exp(-t * 48) * 0.55f;
                return (body + board + low * Mathf.Exp(-t * 60) * 0.8f) * 0.10f;
            });
        }

        /// <summary>A blow that missed: air drawn upward with a thin glass tone.</summary>
        public static AudioClip Evade()
        {
            var noise = new System.Random(31);
            float low = 0;
            return Make("evade", 0.55f, t =>
            {
                float u = t / 0.55f;
                low += (((float)noise.NextDouble() * 2 - 1) - low) * Mathf.Lerp(0.06f, 0.5f, u);
                float tone = Mathf.Sin(2 * Mathf.PI * (880 + 520 * u) * t) * Mathf.Exp(-t * 7) * 0.22f;
                return (low * Mathf.Sin(Mathf.PI * u) * 0.45f + tone) * 0.6f;
            });
        }

        /// <summary>A blow turned aside: a hard click and a ringing blade.</summary>
        public static AudioClip Parry()
        {
            float[] ratio = { 1f, 1.62f, 2.41f, 3.37f, 4.63f };
            float[] level = { 0.30f, 0.26f, 0.20f, 0.14f, 0.10f };
            float[] decay = { 5f, 7f, 9f, 13f, 18f };
            var noise = new System.Random(41);
            return Make("parry", 0.9f, t =>
            {
                float v = ((float)noise.NextDouble() * 2 - 1) * Mathf.Exp(-t * 90) * 0.7f;
                for (int i = 0; i < ratio.Length; i++) v += level[i] * Mathf.Exp(-decay[i] * t) * Mathf.Sin(2 * Mathf.PI * 1480f * ratio[i] * t);
                return v * 0.42f;
            });
        }

        /// <summary>The cue to parry: one short, high note.</summary>
        public static AudioClip Glint() => Make("glint", 0.22f, t =>
            (Mathf.Sin(2 * Mathf.PI * 2637 * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 3951 * t)) * Mathf.Exp(-t * 20) * 0.16f);

        /// <summary>A longer combo: two, three or four rising notes.</summary>
        public static AudioClip ComboUp(int tier)
        {
            float[] notes = { 587.3f, 784f, 987.8f, 1174.7f };
            const float gap = 0.07f;
            return Make("combo " + tier, 0.75f, t =>
            {
                float v = 0;
                for (int i = 0; i <= tier; i++)
                {
                    float u = t - i * gap;
                    if (u > 0) v += Mathf.Sin(2 * Mathf.PI * notes[i] * u) * Mathf.Exp(-u * 9) * Mathf.Clamp01(u / 0.004f);
                }
                return v * 0.13f;
            });
        }

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            var samples = new float[(int)(seconds * Rate)];
            const float edge = 0.005f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float fade = Mathf.Clamp01(t / edge) * Mathf.Clamp01((seconds - t) / edge);
                samples[i] = Mathf.Clamp(wave(t) * fade, -1, 1);
            }
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
