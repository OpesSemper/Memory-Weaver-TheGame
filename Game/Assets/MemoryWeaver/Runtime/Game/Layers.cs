using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>The few physics layers of the demo.</summary>
    public static class Layers
    {
        /// <summary>Characters, and limits that only stop them. Cameras and ground rays pass through.</summary>
        public const int People = 2;
        /// <summary>Things that swing or can be pushed.</summary>
        public const int Loose = 8;

        /// <summary>What a foot can stand on.</summary>
        public const int Floor = ~((1 << People) | (1 << Loose));
    }
}
