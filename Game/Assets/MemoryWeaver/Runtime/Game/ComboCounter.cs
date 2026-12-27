using System;

namespace MemoryWeaver.Game
{
    /// <summary>Counts hits in a row. It is only shown to the player and changes no damage.</summary>
    public sealed class ComboCounter
    {
        public const float Window = 3.5f;

        static readonly int[] TierStarts = { 10, 25, 50 };

        float _left;

        public int Count { get; private set; }

        /// <summary>0 below 10 hits, then 1, 2 and 3 from 10, 25 and 50.</summary>
        public int Tier
        {
            get
            {
                int tier = 0;
                foreach (int start in TierStarts)
                    if (Count >= start) tier++;
                return tier;
            }
        }

        /// <summary>Returns true when this hit reaches a new tier.</summary>
        public bool Hit()
        {
            Count++;
            _left = Window;
            return Array.IndexOf(TierStarts, Count) >= 0;
        }

        public void Tick(float seconds)
        {
            if (Count > 0 && (_left -= seconds) <= 0) Break();
        }

        public void Break() => Count = 0;
    }
}
