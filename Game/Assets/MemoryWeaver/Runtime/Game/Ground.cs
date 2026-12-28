using UnityEngine;

namespace MemoryWeaver.Game
{
    public enum Surface { Dirt, Stone, Wood }

    /// <summary>Marks what a floor collider is made of, for footsteps.</summary>
    public sealed class Ground : MonoBehaviour
    {
        public Surface surface;

        /// <summary>What lies under someone's feet. Unmarked ground counts as dirt.</summary>
        public static Surface Under(Vector3 feet) =>
            Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out var hit, 1.5f, Layers.Floor)
            && hit.collider.TryGetComponent(out Ground ground) ? ground.surface : Surface.Dirt;
    }
}
