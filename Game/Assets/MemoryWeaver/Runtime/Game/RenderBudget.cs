using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// Sets how much work goes into the picture. The 3D part is limited to a size that a laptop can fill sixty
    /// times a second, and scaled up to the screen. Text and menus are drawn afterwards at the full size.
    /// </summary>
    public sealed class RenderBudget : MonoBehaviour
    {
        [SerializeField] int mostLines = 1200;

        UniversalRenderPipelineAsset _pipeline;
        int _height, _mainShadows, _otherShadows, _vSync;
        float _shadowDistance, _share = 1;

        void Awake()
        {
            _pipeline = UniversalRenderPipeline.asset;
            _vSync = QualitySettings.vSyncCount;
            _mainShadows = _pipeline.mainLightShadowmapResolution;
            _otherShadows = _pipeline.additionalLightsShadowmapResolution;
            _shadowDistance = _pipeline.shadowDistance;
        }

        void Update()
        {
            if (Screen.height == _height) return;
            _height = Screen.height;
            SetScale();
        }

        // These are project settings, and the Editor would keep the change.
        void OnDestroy()
        {
            QualitySettings.vSyncCount = _vSync;
            _pipeline.renderScale = 1;
            SetShadows(1, 1);
        }

        public void Apply(GameSettings settings)
        {
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
            Application.targetFrameRate = settings.VSync || settings.FrameLimit == 0 ? -1 : settings.FrameLimit;
            _share = settings.RenderScale / 100f;
            _height = Screen.height;
            SetScale();
            switch (settings.Shadows)
            {
                case Detail.Low: SetShadows(0.5f, 0.6f); break;
                case Detail.Medium: SetShadows(1, 1); break;
                case Detail.High: SetShadows(2, 1.5f); break;
            }
            GetComponent<Camera>().GetUniversalAdditionalCameraData().antialiasing = settings.AntiAliasing switch
            {
                Smoothing.Off => AntialiasingMode.None,
                Smoothing.Low => AntialiasingMode.FastApproximateAntialiasing,
                _ => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
            };
            // Volume.profile is a copy for this run, so the asset stays as it is.
            foreach (var volume in FindObjectsByType<Volume>())
                if (volume.profile.TryGet(out Bloom bloom)) bloom.active = settings.Bloom;
        }

        /// <summary>Sets the size of the screen or window. Apart from the rest, because the picture blinks.</summary>
        public static void ApplyDisplay(GameSettings settings)
        {
            var display = Screen.mainWindowDisplayInfo;
            bool isWindow = settings.Mode == DisplayMode.Window;
            Vector2Int size = settings.Resolution;
            // A window as large as the display would hide its own frame.
            if (size == Vector2Int.zero) size = new Vector2Int(display.width, display.height) * (isWindow ? 3 : 4) / 4;
            var mode = isWindow ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if (size.x > 0 && (size.x != Screen.width || size.y != Screen.height || mode != Screen.fullScreenMode))
                Screen.SetResolution(size.x, size.y, mode);
        }

        /// <summary>True when the game was started with a size of its own, which then wins over the file.</summary>
        public static bool HasDisplayArguments =>
            Array.Exists(Environment.GetCommandLineArgs(), argument => argument is "-screen-width" or "-screen-height" or "-screen-fullscreen");

        void SetScale() => _pipeline.renderScale = Mathf.Min(1, mostLines / (float)Mathf.Max(1, _height)) * _share;

        void SetShadows(float size, float distance)
        {
            _pipeline.mainLightShadowmapResolution = Mathf.RoundToInt(_mainShadows * size);
            _pipeline.additionalLightsShadowmapResolution = Mathf.RoundToInt(_otherShadows * size);
            _pipeline.shadowDistance = _shadowDistance * distance;
        }
    }
}
