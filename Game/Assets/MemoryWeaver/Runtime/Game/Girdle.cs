using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// How the collar bone and shoulder blade follow a raised arm, from measured adults. The same numbers, with their
    /// sources, are in Tools/Blender/anime/anatomy.py. Everything is worked out for a left arm, in the axes of the chest.
    /// </summary>
    public static class Girdle
    {
        /// <summary>Degrees a thigh goes back before the pelvis tips along, and the most it tips.</summary>
        public const float HipExtension = 18, PelvisTip = 22;
        const float Roll = 45, BladePlane = 35;

        // Degrees by how high the arm is: 0 hangs, 180 points straight up.
        static readonly Vector2[] Upward = { new(0, 0), new(15, 1), new(30, 5), new(60, 16), new(90, 27), new(120, 38), new(150, 47), new(175, 54) };
        static readonly Vector2[] Tilt = { new(0, 0), new(30, 2), new(90, 10), new(150, 21), new(175, 25) };
        static readonly Vector2[] Lift = { new(0, 0), new(30, 2), new(90, 7), new(150, 11), new(175, 13) };
        static readonly Vector2[] BackAtTheSide = { new(0, 0), new(30, 3), new(90, 11), new(150, 18), new(175, 20) };
        static readonly Vector2[] BackInFront = { new(0, 0), new(30, -2), new(90, -4), new(130, 6), new(150, 14), new(175, 20) };

        static float Table(Vector2[] rows, float x)
        {
            for (int i = 1; i < rows.Length; i++)
                if (x <= rows[i].x) return Mathf.Lerp(rows[i - 1].y, rows[i].y, Mathf.InverseLerp(rows[i - 1].x, rows[i].x, x));
            return rows[^1].y;
        }

        static float Smooth(float t) => Mathf.SmoothStep(0, 1, t);

        /// <summary>The same turn on the other side of the body.</summary>
        public static Quaternion Mirror(Quaternion q) => new(q.x, -q.y, -q.z, q.w);
        public static Vector3 Mirror(Vector3 v) => new(-v.x, v.y, v.z);

        /// <summary>Turns of the collar bone and the shoulder blade when the upper arm points along a direction.</summary>
        public static (Quaternion collar, Quaternion blade) Follow(Vector3 arm)
        {
            arm.Normalize();
            float high = Vector3.Angle(arm, Vector3.down), flat = Mathf.Max(new Vector2(arm.x, arm.z).magnitude, 1e-6f);
            float side = -arm.x / flat, front = arm.z / flat;
            float ahead = Smooth(front), behind = Smooth(-front), across = Smooth(-side * 1.2f) * Smooth(front + 0.3f);
            // Straight up is one place, however the arm got there.
            float ends = Smooth((165 - high) / 40);
            float up = Table(Upward, high) * (1 - 0.55f * behind * ends), tilt = Table(Tilt, high) * (1 - behind * ends);
            float back = Mathf.Lerp(Table(BackAtTheSide, high), Table(BackInFront, high), ahead) - 12 * across * Smooth(high / 70) * ends;
            var turn = Quaternion.AngleAxis(-back, Vector3.up);
            Vector3 outward = new(-Mathf.Cos(BladePlane * Mathf.Deg2Rad), 0, Mathf.Sin(BladePlane * Mathf.Deg2Rad));
            return (turn * Quaternion.AngleAxis(-Table(Lift, high), Vector3.forward),
                turn * Quaternion.AngleAxis(up, Vector3.Cross(outward, Vector3.up)) * Quaternion.AngleAxis(tilt, outward));
        }

        /// <summary>
        /// Turns of the flesh over the joint and along the upper arm. The joint bends half way over the ball of the
        /// shoulder, and the skin takes up the roll of the arm little by little on the way to the elbow.
        /// </summary>
        /// <param name="rest">Direction of the arm at rest.</param>
        /// <param name="arm">Turn of the arm from rest.</param>
        public static (Quaternion over, Quaternion along) Carry(Vector3 rest, Quaternion blade, Quaternion arm)
        {
            Vector3 now = Quaternion.Inverse(blade) * (arm * rest);
            float roll = Roll * Smooth(Vector3.Angle(rest, now) / 110);
            var natural = blade * Quaternion.FromToRotation(rest, now) * Quaternion.AngleAxis(roll, rest.normalized);
            return (Quaternion.Slerp(blade, natural, 0.5f), Quaternion.Slerp(natural, arm, 0.5f));
        }
    }
}
