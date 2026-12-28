using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Damped springs, solved exactly, so they behave the same at any frame rate. Because a spring keeps its velocity,
    /// a pose that changes its goal never starts or stops at once.
    /// </summary>
    public static class Spring
    {
        /// <summary>Moves an offset toward zero. Damping 1 settles without passing it; less than 1 overshoots.</summary>
        /// <param name="frequency">Swings per second of the undamped spring.</param>
        public static void Settle(ref Vector3 offset, ref Vector3 velocity, float frequency, float damping, float deltaTime)
        {
            float w = frequency * 2 * Mathf.PI;
            if (damping > 0.999f)
            {
                Vector3 rise = velocity + offset * w;
                float fade = Mathf.Exp(-w * deltaTime);
                offset = (offset + rise * deltaTime) * fade;
                velocity = rise * fade - offset * w;
                return;
            }
            float swing = w * Mathf.Sqrt(1 - damping * damping), drag = damping * w;
            float decay = Mathf.Exp(-drag * deltaTime), cos = Mathf.Cos(swing * deltaTime), sin = Mathf.Sin(swing * deltaTime);
            Vector3 side = (velocity + offset * drag) / swing;
            Vector3 next = (offset * cos + side * sin) * decay;
            velocity = (side * cos - offset * sin) * (swing * decay) - next * drag;
            offset = next;
        }

        public static void Follow(ref Vector3 value, ref Vector3 velocity, Vector3 goal, float frequency, float damping, float deltaTime)
        {
            Vector3 offset = value - goal;
            Settle(ref offset, ref velocity, frequency, damping, deltaTime);
            value = goal + offset;
        }

        /// <param name="velocity">Radians per second around each axis.</param>
        public static void Follow(ref Quaternion value, ref Vector3 velocity, Quaternion goal, float frequency, float damping, float deltaTime)
        {
            Vector3 offset = ToVector(value * Quaternion.Inverse(goal));
            Settle(ref offset, ref velocity, frequency, damping, deltaTime);
            value = ToRotation(offset) * goal;
        }

        /// <summary>The axis of a rotation, as long as its angle in radians.</summary>
        public static Vector3 ToVector(Quaternion rotation)
        {
            if (rotation.w < 0) rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);
            var axis = new Vector3(rotation.x, rotation.y, rotation.z);
            float sin = axis.magnitude;
            return sin < 1e-6f ? axis * 2 : axis * (2 * Mathf.Atan2(sin, rotation.w) / sin);
        }

        public static Quaternion ToRotation(Vector3 vector)
        {
            float angle = vector.magnitude;
            return angle < 1e-6f ? Quaternion.identity : Quaternion.AngleAxis(angle * Mathf.Rad2Deg, vector / angle);
        }
    }
}
