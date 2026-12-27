using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// The one source of colour. Style: hand-painted fantasy anime, banded light, thin ink lines.
    /// Mood: amber windows against slate-blue dusk; white threads are the thing that does not belong.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Slate = Hex(0x4A5C76);
        public static readonly Color Indigo = Hex(0x26304F);
        public static readonly Color Night = Hex(0x141A2E);
        public static readonly Color Brass = Hex(0xD1A34D);
        public static readonly Color Amber = Hex(0xFFC46B);
        public static readonly Color Stone = Hex(0x8B90A0);
        public static readonly Color Cloud = Hex(0xEDE9E2);
        public static readonly Color Rust = Hex(0xAB5438);
        public static readonly Color Thread = Hex(0xF3F6FF);
        public static readonly Color EnemySpark = Hex(0x59607C);
        public static readonly Color Ink = Hex(0x1A1729);
        public static readonly Color Grass = Hex(0x5D7363);
        public static readonly Color Path = Hex(0x8C7D6B);
        public static readonly Color Pine = Hex(0x33504F);
        public static readonly Color Skin = Hex(0xF4CBB1);
        public static readonly Color Silver = Hex(0xCCD4E6);
        public static readonly Color Navy = Hex(0x2C3A66);
        public static readonly Color DarkHair = Hex(0x2A4050);
        public static readonly Color BrownHair = Hex(0x54392C);
        public static readonly Color Leather = Hex(0x5C3F30);
        public static readonly Color Olive = Hex(0x68704C);
        public static readonly Color Steel = Hex(0xB9C6D8);
        public static readonly Color Pale = Hex(0xE4E7EF);

        static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public static Color WithAlpha(this Color color, float alpha) => new(color.r, color.g, color.b, alpha);
    }

    public static class Ease
    {
        public static float InOut(float t) => t * t * (3f - 2f * t);
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;

        public static float OutBack(float t)
        {
            const float overshoot = 1.70158f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        /// <summary>Frame-rate independent approach toward a target.</summary>
        public static float Damp(float rate, float deltaTime) => 1f - Mathf.Exp(-rate * deltaTime);
    }
}
