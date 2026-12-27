using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Limits the 3D picture to a size that a laptop can fill sixty times a second, and scales it up to the screen.
    /// Text and menus are drawn afterwards at the full size.
    /// </summary>
    public sealed class RenderBudget : MonoBehaviour
    {
        [SerializeField] int mostLines = 1200;

        int _height;

        void Update()
        {
            if (Screen.height == _height) return;
            _height = Screen.height;
            SetScale(Mathf.Min(1, mostLines / (float)_height));
        }

        // The pipeline settings are an asset, and the Editor would keep the change.
        void OnDisable() => SetScale(1);

        static void SetScale(float scale)
        {
            UniversalRenderPipeline.asset.renderScale = scale;
        }
    }
}
