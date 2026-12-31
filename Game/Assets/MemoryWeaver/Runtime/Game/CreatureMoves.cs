using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>When the attack clips of a four-legged creature warn, hit and end. Seconds from the start of the clip.</summary>
    public sealed class CreatureMoves
    {
        public static readonly CreatureMoves Pounce = new()
        {
            Clip = CreatureClip.Pounce, Warn = 0.84f, HitFrom = 1.10f, HitTo = 1.24f, End = 1.86f, Reach = 1.7f, HalfAngle = 50, Damage = 24, Force = 9,
        };
        public static readonly CreatureMoves Bite = new()
        {
            Clip = CreatureClip.Bite, Warn = 0.42f, HitFrom = 0.52f, HitTo = 0.60f, End = 1.20f, Reach = 1.75f, HalfAngle = 42, Damage = 15, Force = 5,
        };

        /// <summary>The hurt clip is held at this time, bent away from the blow, for as long as a stagger lasts.</summary>
        public const float ReelAt = 0.17f, HurtEnd = 0.55f;
        /// <summary>Metres per second at which the paws of the clip hold the ground.</summary>
        public const float WalkPace = 0.90f, RunPace = 6.67f;

        // Off the ground, where a leap can be longer than in the clip without a paw that slides.
        const float LeavesGround = 0.84f, Lands = 1.16f, LongestExtra = 2f;
        // Between the middle of the body and the player when the forepaws arrive.
        const float LandingRoom = 1.0f;

        // How far the Pounce clip carries the body forward: seconds, metres.
        static readonly Vector2[] Path = { new(0.74f, 0), new(0.84f, 0.42f), new(1.02f, 0.95f), new(1.18f, 1.42f), new(1.30f, 1.56f), new(1.86f, 1.60f) };

        public CreatureClip Clip { get; private set; }
        public float Warn { get; private set; }
        public float HitFrom { get; private set; }
        public float HitTo { get; private set; }
        public float End { get; private set; }
        public float Reach { get; private set; }
        public float HalfAngle { get; private set; }
        public int Damage { get; private set; }
        public float Force { get; private set; }

        public int GlintTick => Mathf.RoundToInt(HitFrom * 60) - Foe.GlintTicks;

        /// <summary>Metres that the Pounce clip has moved the body by now.</summary>
        public static float ClipTravel(float time)
        {
            for (int i = 1; i < Path.Length; i++)
                if (time < Path[i].x) return Mathf.Lerp(Path[i - 1].y, Path[i].y, Mathf.InverseLerp(Path[i - 1].x, Path[i].x, time));
            return Path[^1].y;
        }

        /// <summary>The way over the ground of a pounce that goes some metres further than the clip.</summary>
        public static float Travel(float time, float extra) => ClipTravel(time) + extra * Mathf.InverseLerp(LeavesGround, Lands, time);

        /// <summary>What a pounce needs on top of the clip to arrive in front of someone this far away at take-off.</summary>
        public static float ExtraFor(float distance) =>
            Mathf.Clamp(distance - LandingRoom - (ClipTravel(Lands) - ClipTravel(LeavesGround)), 0, LongestExtra);
    }
}
