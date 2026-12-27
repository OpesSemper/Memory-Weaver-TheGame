using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>How well a hit landed. It follows from aim and combo step, never from chance.</summary>
    public enum HitTier { Glance, Normal, Critical, Devastating }

    public readonly struct HitInfo
    {
        /// <summary>Damage of the strongest swing, which counts as full force.</summary>
        const float FullForce = 28f;

        public readonly uint Step;
        public readonly bool OnLine;
        public readonly HitTier Tier;
        public readonly int Dealt;
        public readonly Vector3 At;

        public HitInfo(uint step, bool onLine, bool armoured, int dealt, Vector3 at)
        {
            Step = step;
            OnLine = onLine;
            Dealt = dealt;
            At = at;
            Tier = TierOf(step, onLine, armoured);
        }

        /// <summary>0 to 1, for everything that should grow with the hit.</summary>
        public float Force => Mathf.Clamp01(Dealt / FullForce);

        public static HitTier TierOf(uint step, bool onLine, bool armoured)
        {
            if (armoured && !onLine) return HitTier.Glance;
            if (onLine && step == 2) return HitTier.Devastating;
            return onLine || step == 2 ? HitTier.Critical : HitTier.Normal;
        }
    }
}
