using MemoryWeaver.Combat;
using UnityEngine;
using static MemoryWeaver.Game.Joint;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Poses for every character, tuned on the Blender models. Limbs hang along -Y: negative X swings a limb forward,
    /// and positive Z opens the right arm. The blade points forward from the fist.
    /// </summary>
    public static class Poses
    {
        const float Tick = 1f / 60f;

        static Vector3 Hip(float x, float y, float z) => new(x, y, z);

        public static readonly Pose Calm = new Pose(Vector3.zero,
            (ArmR, 4, 0, 7), (ArmL, 4, 0, -7), (ForeR, -12, 0, 0), (ForeL, -12, 0, 0),
            (LegR, 2, 8, 3), (LegL, -2, -8, -3), (ShinR, 3, 0, 0), (ShinL, 5, 0, 0)).AsStance();

        public static readonly Pose Guard = new Pose(Hip(0, -0.09f, 0),
            (Hips, 0, 28, 0), (Chest, 6, -14, 0), (Head, 0, -14, 0),
            (ArmR, -28, 18, 16), (ForeR, -58, 0, 0), (HandR, 6, -22, 0),
            (ArmL, -22, -10, -16), (ForeL, -62, 0, 0),
            (LegR, 16, 0, 10), (ShinR, 26, 0, 0), (LegL, -30, 0, -8), (ShinL, 24, 0, 0)).AsStance();

        /// <summary>The blade trails low on the right, out of the way of the legs.</summary>
        public static readonly Pose ArmedRun = new Pose(Hip(0, -0.04f, 0),
            (Chest, 8, -8, 0), (Head, -6, 8, 0),
            (ArmR, 40, 0, 24), (ForeR, -16, 0, 0), (HandR, 74, 30, 0),
            (ArmL, 0, 0, -9), (ForeL, -24, 0, 0)).AsStance();

        public static readonly Pose Sit = new Pose(Hip(0, -0.47f, 0),
            (Chest, 12, 0, 0), (Head, 14, 0, 0),
            (LegR, -84, 8, 0), (ShinR, 82, 0, 0), (LegL, -84, -8, 0), (ShinL, 82, 0, 0),
            (ArmR, -34, -16, 10), (ForeR, -72, 0, 0), (ArmL, -34, 16, -10), (ForeL, -72, 0, 0)).AsStance();

        public static readonly Pose Looming = new Pose(Hip(0, -0.10f, 0),
            (Chest, 16, 0, 0), (Head, -10, 0, 9),
            (ArmR, -14, 0, 9), (ForeR, -16, 0, 0), (ArmL, -10, 0, -11), (ForeL, -20, 0, 0),
            (LegR, 10, 0, 6), (ShinR, 22, 0, 0), (LegL, -18, 0, -6), (ShinL, 24, 0, 0)).AsStance();

        public static PoseKey[] Attack(uint step, AttackConfig timing)
        {
            float start = timing.startup * Tick, end = (timing.startup + timing.active) * Tick, total = timing.Total * Tick;
            var keys = step switch
            {
                0 => Keys((0, SlashRightHigh), (start * 0.62f, LaidBack), (end, SlashLeftLow), (end + 0.09f, SlashLeftLow), (total, Guard)),
                1 => Keys((0, SlashLeftLow), (start * 0.62f, SlashLeftBack), (end, SlashRightRise), (end + 0.09f, SlashRightRise), (total, Guard)),
                _ => Keys((0, Overhead), (start * 0.78f, Overhead), (end, Cleave), (end + 0.17f, Cleave), (total, Guard)),
            };
            return Stroke(keys, 2);
        }

        static readonly Pose SlashRightHigh = new(Hip(-0.04f, -0.12f, -0.06f),
            (Hips, 0, 44, 0), (Chest, 4, 34, 0), (Head, 0, -52, 0),
            (ArmR, -98, 62, 0), (ForeR, -44, 0, 0), (HandR, 10, 40, 0), (ArmL, -50, -34, -10), (ForeL, -40, 0, 0),
            (LegR, 24, 0, 12), (ShinR, 30, 0, 0), (LegL, -26, 0, -8), (ShinL, 26, 0, 0));

        // The blade lies back while the hips turn, so it cuts at the height of a body.
        static readonly Pose LaidBack = new(Hip(-0.04f, -0.12f, -0.06f),
            (Hips, 0, 44, 0), (Chest, 4, 34, 0), (Head, 0, -52, 0),
            (ArmR, -78, 62, 0), (ForeR, -32, 0, 0), (HandR, 30, 40, 0), (ArmL, -50, -34, -10), (ForeL, -40, 0, 0),
            (LegR, 24, 0, 12), (ShinR, 30, 0, 0), (LegL, -26, 0, -8), (ShinL, 26, 0, 0));

        static readonly Pose SlashLeftLow = new(Hip(0.05f, -0.17f, 0.16f),
            (Hips, 0, -34, 0), (Chest, 14, -34, 0), (Head, 0, 44, 0),
            (ArmR, -52, -50, 0), (ForeR, -14, 0, 0), (HandR, 84, -10, 0), (ArmL, 26, 0, -42), (ForeL, -40, 0, 0),
            (LegR, 30, 0, 8), (ShinR, 22, 0, 0), (LegL, -52, 0, -6), (ShinL, 48, 0, 0));

        static readonly Pose SlashLeftBack = new(Hip(0.05f, -0.18f, 0.06f),
            (Hips, 0, -44, 0), (Chest, 14, -44, 0), (Head, 0, 56, 0),
            (ArmR, -62, -74, 0), (ForeR, -44, 0, 0), (HandR, 20, -30, 0), (ArmL, 20, 0, -36), (ForeL, -46, 0, 0),
            (LegR, 26, 0, 8), (ShinR, 24, 0, 0), (LegL, -46, 0, -6), (ShinL, 50, 0, 0));

        static readonly Pose SlashRightRise = new(Hip(-0.03f, -0.10f, 0.20f),
            (Hips, 0, 34, 0), (Chest, -6, 40, 0), (Head, 0, -46, 0),
            (ArmR, -112, 66, 0), (ForeR, -8, 0, 0), (HandR, 64, 12, 0), (ArmL, -30, -40, -20), (ForeL, -36, 0, 0),
            (LegR, -44, 0, 8), (ShinR, 42, 0, 0), (LegL, 30, 0, -8), (ShinL, 22, 0, 0));

        static readonly Pose Overhead = new(Hip(0, 0.02f, -0.05f),
            (Hips, 0, 16, 0), (Chest, -20, 10, 0), (Head, 14, -20, 0),
            (ArmR, -156, 10, 0), (ForeR, -76, 0, 0), (HandR, 10, 0, 0), (ArmL, -150, -14, 0), (ForeL, -78, 0, 0),
            (LegR, 20, 0, 8), (ShinR, 22, 0, 0), (LegL, -36, 0, -6), (ShinL, 60, 0, 0));

        static readonly Pose Cleave = new(Hip(0, -0.30f, 0.24f),
            (Hips, 10, -6, 0), (Chest, 40, -4, 0), (Head, -34, 6, 0),
            (ArmR, -46, -8, 0), (ForeR, -8, 0, 0), (HandR, 58, 0, 0), (ArmL, -44, 16, 0), (ForeL, -18, 0, 0),
            (LegR, 36, 0, 10), (ShinR, 38, 0, 0), (LegL, -76, 0, -6), (ShinL, 74, 0, 0));

        public static PoseKey[] Dodge(float seconds, bool isBackStep = false) => isBackStep
            ? Keys((0, HopBack), (seconds * 0.5f, HopBack), (seconds * 0.72f, Settle), (seconds, Guard))
            : Keys((0, Slip), (seconds * 0.5f, Slip), (seconds * 0.72f, Settle), (seconds, Guard));

        static readonly Pose HopBack = new(Hip(0, -0.10f, 0),
            (Hips, -6, 14, 0), (Chest, 16, -10, 0), (Head, -12, -4, 0), (ArmR, -44, 24, 26), (ForeR, -50, 0, 0), (HandR, 10, -10, 0),
            (ArmL, -50, 0, -34), (ForeL, -44, 0, 0), (LegR, -8, 0, 10), (ShinR, 46, 0, 0), (LegL, -48, 0, -8), (ShinL, 34, 0, 0));

        // The landing: low, with the weight over both feet.
        static readonly Pose Settle = new(Hip(0, -0.26f, 0.02f),
            (Hips, 0, 20, 0), (Chest, 22, -8, 0), (Head, -18, -10, 0), (ArmR, -14, 16, 26), (ForeR, -48, 0, 0), (HandR, 14, -10, 0),
            (ArmL, -30, 0, -34), (ForeL, -52, 0, 0), (LegR, 6, 0, 14), (ShinR, 54, 0, 0), (LegL, -52, 0, -12), (ShinL, 56, 0, 0));

        static readonly Pose Slip = new(Hip(0, -0.36f, 0.10f),
            (Chest, 44, 0, -10), (Head, -34, 0, 8), (ArmR, 34, 0, 26), (ForeR, -24, 0, 0), (HandR, 40, 0, 0),
            (ArmL, -40, 0, -20), (ForeL, -70, 0, 0), (LegR, 36, 0, 8), (ShinR, 54, 0, 0), (LegL, -72, 0, -6), (ShinL, 84, 0, 0));

        public static PoseKey[] Parry(float window, float total) => Keys((0, Block), (window, Block), (window + 0.08f, Lowered), (total, Guard));

        // The blade stands upright in front of the body, held with both hands.
        static readonly Pose Block = new(Hip(0, -0.16f, -0.04f),
            (Hips, 0, 22, 0), (Chest, 2, -18, 0), (Head, 0, -6, 0),
            (ArmR, -62, -34, 0), (ForeR, -62, 0, 0), (HandR, -48, 0, 24), (ArmL, -58, 40, 0), (ForeL, -74, 0, 0),
            (LegR, 26, 0, 10), (ShinR, 30, 0, 0), (LegL, -36, 0, -8), (ShinL, 34, 0, 0));

        // A missed parry leaves the blade low and the body open.
        static readonly Pose Lowered = new(Hip(0, -0.14f, 0.04f),
            (Hips, 0, 10, 0), (Chest, 18, -10, 0), (Head, -10, 0, 0),
            (ArmR, -34, -10, 8), (ForeR, -26, 0, 0), (HandR, 44, 0, 0), (ArmL, -16, 0, -18), (ForeL, -36, 0, 0),
            (LegR, 20, 0, 10), (ShinR, 26, 0, 0), (LegL, -32, 0, -8), (ShinL, 30, 0, 0));

        static readonly Pose Thrown = new(Hip(0.02f, -0.12f, 0.12f),
            (Hips, 0, 30, 0), (Chest, -6, 36, 0), (Head, 0, -50, 0),
            (ArmR, -104, 58, 0), (ForeR, -18, 0, 0), (HandR, 10, 20, 0), (ArmL, -34, -30, -18), (ForeL, -40, 0, 0),
            (LegR, 28, 0, 10), (ShinR, 26, 0, 0), (LegL, -44, 0, -8), (ShinL, 40, 0, 0));

        public static readonly PoseKey[] Deflect = Keys((0, Thrown), (0.16f, Thrown), (0.42f, Guard));

        public static readonly PoseKey[] Hurt = Keys((0, Flinch()), (0.16f, Flinch()), (0.42f, Guard));

        static Pose Flinch() => new(Hip(0, -0.12f, -0.12f),
            (Chest, -18, 18, 8), (Head, -16, -10, -8), (ArmR, -20, 30, 36), (ForeR, -40, 0, 0), (ArmL, -40, 0, -46), (ForeL, -56, 0, 0),
            (LegR, 28, 0, 10), (ShinR, 30, 0, 0), (LegL, -16, 0, -10), (ShinL, 26, 0, 0));

        public static readonly PoseKey[] Kneel = Keys((0, KneelPose()), (0.5f, KneelPose()));

        static Pose KneelPose() => new(Hip(0, -0.50f, 0),
            (Chest, 26, 0, 0), (Head, 18, 0, 0), (ArmR, -30, -10, 6), (ForeR, -50, 0, 0), (ArmL, -52, 24, 0), (ForeL, -96, 0, 0),
            (LegR, 8, 0, 6), (ShinR, 84, 0, 0), (LegL, -88, 0, -6), (ShinL, 86, 0, 0));

        public static readonly PoseKey[] Reach = Keys((0, Calm), (0.35f, ReachPose()));

        static Pose ReachPose() => new(Hip(0, -0.08f, 0.05f),
            (Chest, 6, 14, 0), (Head, -8, -10, 0), (ArmL, -96, -12, 0), (ForeL, -8, 0, 0), (ArmR, 14, 0, 18), (ForeR, -40, 0, 0),
            (LegR, 18, 0, 6), (ShinR, 20, 0, 0), (LegL, -24, 0, -6), (ShinL, 18, 0, 0));

        public static readonly PoseKey[] Cast = Keys((0, CastBack()), (0.22f, CastBack()), (0.36f, CastOut()), (1.05f, CastOut()), (1.4f, Calm));

        static Pose CastBack() => new(Hip(0, -0.05f, -0.05f),
            (Chest, -8, -12, 0), (ArmL, -60, 20, 0), (ForeL, -100, 0, 0), (ArmR, -60, -20, 0), (ForeR, -100, 0, 0));

        static Pose CastOut() => new(Hip(0, -0.08f, 0.06f),
            (Chest, 8, 8, 0), (Head, -4, 0, 0), (ArmL, -96, -6, 0), (ForeL, -6, 0, 0), (ArmR, -88, 26, 0), (ForeR, -34, 0, 0));

        public static readonly PoseKey[] GiveHand = Keys((0, Calm), (0.35f, GivePose()), (1.3f, GivePose()), (1.7f, Calm));

        static Pose GivePose() => new(Vector3.zero, (Chest, 6, 8, 0), (ArmL, -58, 6, 0), (ForeL, -34, 0, 0));

        public static readonly PoseKey[] Shout = Keys((0, Calm), (0.25f, ShoutPose()), (1.6f, ShoutPose()), (2f, Calm));

        static Pose ShoutPose() => new(Hip(0, -0.05f, 0.05f),
            (Chest, -10, 0, 0), (Head, -10, 0, 0), (ArmL, -128, 10, 0), (ForeL, -86, 0, 0), (ArmR, -100, -20, 0), (ForeR, -84, 0, 0));

        // The enemy

        public static readonly PoseKey[] SwipeWindup = Keys((0, Looming), (0.34f, SwipeBack()), (0.6f, SwipeBack()));
        public static readonly PoseKey[] Swipe = Stroke(Keys((0, SwipeBack()), (0.12f, SwipeOut()), (0.34f, SwipeOut()), (0.75f, Looming)), 1);

        static Pose SwipeBack() => new(Hip(0, -0.16f, -0.10f),
            (Hips, 0, 26, 0), (Chest, 4, 40, 0), (Head, 0, -48, 12), (ArmR, -96, 86, 0), (ForeR, -30, 0, 0), (ArmL, -30, 0, -24), (ForeL, -40, 0, 0),
            (LegR, 22, 0, 10), (ShinR, 34, 0, 0), (LegL, -30, 0, -8), (ShinL, 34, 0, 0));

        static Pose SwipeOut() => new(Hip(0, -0.24f, 0.22f),
            (Hips, 0, -30, 0), (Chest, 24, -48, 0), (Head, -10, 52, -8), (ArmR, -74, -70, 0), (ForeR, -6, 0, 0), (ArmL, 34, 0, -36), (ForeL, -20, 0, 0),
            (LegR, 34, 0, 8), (ShinR, 26, 0, 0), (LegL, -54, 0, -6), (ShinL, 52, 0, 0));

        public static readonly PoseKey[] LungeWindup = Keys((0, Looming), (0.4f, Crouch()), (0.7f, Crouch()));
        public static readonly PoseKey[] Lunge = Keys((0, Crouch()), (0.1f, Grab()), (0.42f, Grab()), (0.95f, Looming));

        static Pose Crouch() => new(Hip(0, -0.42f, -0.16f),
            (Chest, 46, 0, 0), (Head, -46, 0, 0), (ArmR, 50, 0, 22), (ForeR, -20, 0, 0), (ArmL, 50, 0, -22), (ForeL, -20, 0, 0),
            (LegR, -52, 0, 14), (ShinR, 98, 0, 0), (LegL, -52, 0, -14), (ShinL, 98, 0, 0));

        static Pose Grab() => new(Hip(0, -0.24f, 0.2f),
            (Chest, 50, 0, 0), (Head, -44, 0, 0), (ArmR, -140, -6, 0), (ForeR, -6, 0, 0), (ArmL, -140, 6, 0), (ForeL, -6, 0, 0),
            (LegR, 46, 0, 6), (ShinR, 30, 0, 0), (LegL, -50, 0, -6), (ShinL, 56, 0, 0));

        public static readonly PoseKey[] EnemyHurt = Keys((0, Recoil(0.6f)), (0.10f, Recoil(0.6f)), (0.30f, Looming));
        public static readonly PoseKey[] Stagger = Keys((0, Recoil(1)), (0.22f, Recoil(1)), (0.55f, Reel()), (0.95f, Sag()), (1.5f, Looming));

        // Thrown back, it catches itself on the other side and sinks before it rises.
        static Pose Reel() => new(Hip(0.06f, -0.24f, -0.06f),
            (Chest, 4, -20, -10), (Head, 10, 12, -16), (ArmR, 24, 10, 30), (ForeR, -40, 0, 0), (ArmL, -26, 0, -34), (ForeL, -30, 0, 0),
            (LegR, 16, 0, 12), (ShinR, 42, 0, 0), (LegL, -34, 0, -12), (ShinL, 46, 0, 0));

        static Pose Sag() => new(Hip(0, -0.30f, 0),
            (Chest, 34, -8, -4), (Head, 14, 0, -8), (ArmR, -26, 0, 12), (ForeR, -12, 0, 0), (ArmL, -30, 0, -14), (ForeL, -14, 0, 0),
            (LegR, 4, 0, 12), (ShinR, 54, 0, 0), (LegL, -40, 0, -12), (ShinL, 58, 0, 0));

        static Pose Recoil(float k) => new(Hip(0, -0.2f * k, -0.2f * k),
            (Chest, -26 * k, 24 * k, 12 * k), (Head, -30 * k, 0, 20 * k), (ArmR, 10, 30 * k, 40 * k), (ForeR, -26, 0, 0), (ArmL, 16, 0, -54 * k), (ForeL, -34, 0, 0),
            (LegR, 26 * k, 0, 10), (ShinR, 36 * k, 0, 0), (LegL, -26 * k, 0, -10), (ShinL, 40 * k, 0, 0));

        public static readonly PoseKey[] TouchName = Keys((0, Looming), (0.5f, Touch()));

        static Pose Touch() => new(Hip(0, -0.10f, 0.05f),
            (Chest, 22, -14, 0), (Head, -4, 14, 16), (ArmR, -82, -8, 0), (ForeR, -8, 0, 0), (HandR, -14, 0, 0), (ArmL, 6, 0, -12), (ForeL, -22, 0, 0));

        public static readonly PoseKey[] Leap = Keys((0, Crouch()), (0.4f, Crouch()), (0.55f, Rise()), (1.6f, Rise()));

        static Pose Rise() => new(Hip(0, 0, 0),
            (Chest, -10, 0, 0), (Head, -24, 0, 0), (ArmR, -162, 0, 10), (ForeR, -14, 0, 0), (ArmL, -162, 0, -10), (ForeL, -14, 0, 0),
            (LegR, 12, 0, 4), (ShinR, 14, 0, 0), (LegL, 30, 0, -4), (ShinL, 44, 0, 0));

        /// <summary>Makes the way to one key a blow.</summary>
        static PoseKey[] Stroke(PoseKey[] keys, int at)
        {
            keys[at] = new PoseKey(keys[at].Time, keys[at].Pose, true);
            return keys;
        }

        static PoseKey[] Keys(params (float time, Pose pose)[] keys)
        {
            var result = new PoseKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                // A pose given twice in a row is one held pose, which the figure keeps alive.
                var pose = i > 0 && keys[i].pose.Matches(result[i - 1].Pose) ? result[i - 1].Pose : keys[i].pose;
                result[i] = new PoseKey(keys[i].time, pose);
            }
            return result;
        }
    }
}
