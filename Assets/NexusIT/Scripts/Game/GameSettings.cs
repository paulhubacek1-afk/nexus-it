using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NexusIT.Game
{
    /// <summary>
    /// Graphics and display options, stored in PlayerPrefs. The quality presets change a private copy of the URP asset,
    /// so the asset in the project is never modified (not even when testing in the editor).
    /// </summary>
    public static class GameSettings
    {
        public static readonly string[] QualityNames = { "Niedrig", "Mittel", "Hoch" };

        public static int Quality { get; private set; } = 2;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSync { get; private set; } = true;
        public static bool ShowFps { get; private set; }
        public static bool ShowTips { get; private set; } = true;

        static bool _loaded;
        static UniversalRenderPipelineAsset _baseAsset, _asset;

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Quality = Mathf.Clamp(PlayerPrefs.GetInt("nx_gfx", 2), 0, 2);
            Fullscreen = PlayerPrefs.GetInt("nx_full", Screen.fullScreen ? 1 : 0) == 1;
            VSync = PlayerPrefs.GetInt("nx_vsync", 1) == 1;
            ShowFps = PlayerPrefs.GetInt("nx_fps", 0) == 1;
            ShowTips = PlayerPrefs.GetInt("nx_tips", 1) == 1;
            Apply(applyWindow: false); // the player starts in the mode Unity remembered; only explicit changes switch it
        }

        public static void SetQuality(int q) { Quality = Mathf.Clamp(q, 0, 2); PlayerPrefs.SetInt("nx_gfx", Quality); Apply(false); }
        public static void SetFullscreen(bool on) { Fullscreen = on; PlayerPrefs.SetInt("nx_full", on ? 1 : 0); Apply(true); }
        public static void SetVSync(bool on) { VSync = on; PlayerPrefs.SetInt("nx_vsync", on ? 1 : 0); Apply(false); }
        public static void SetShowFps(bool on) { ShowFps = on; PlayerPrefs.SetInt("nx_fps", on ? 1 : 0); }
        public static void SetShowTips(bool on) { ShowTips = on; PlayerPrefs.SetInt("nx_tips", on ? 1 : 0); }

        /// <summary>Applies the preset to the render pipeline and every camera. Call again when cameras are created.</summary>
        public static void Apply(bool applyWindow)
        {
            var urp = EnsureAsset();
            if (urp != null)
            {
                switch (Quality)
                {
                    case 0:
                        urp.renderScale = 0.75f; urp.msaaSampleCount = 1;
                        urp.shadowDistance = 12f; urp.mainLightShadowmapResolution = 512;
                        break;
                    case 1:
                        urp.renderScale = 0.9f; urp.msaaSampleCount = 1;
                        urp.shadowDistance = 25f; urp.mainLightShadowmapResolution = 1024;
                        break;
                    default:
                        urp.renderScale = _baseAsset.renderScale; urp.msaaSampleCount = _baseAsset.msaaSampleCount;
                        urp.shadowDistance = _baseAsset.shadowDistance; urp.mainLightShadowmapResolution = _baseAsset.mainLightShadowmapResolution;
                        break;
                }
            }
            ApplyCameras();

            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : 240;

            if (applyWindow && !Application.isEditor)
            {
                if (Fullscreen)
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                }
                else Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            }
        }

        /// <summary>Post-processing (bloom, colour grading, vignette) is off on "Niedrig".</summary>
        public static void ApplyCameras()
        {
            foreach (var cam in Camera.allCameras)
                if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                    data.renderPostProcessing = Quality > 0;
        }

        static UniversalRenderPipelineAsset EnsureAsset()
        {
            if (_asset != null) return _asset;
            _baseAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_baseAsset == null) return null;
            _asset = Object.Instantiate(_baseAsset);
            _asset.name = _baseAsset.name + " (Laufzeit)";
            QualitySettings.renderPipeline = _asset;
            return _asset;
        }

        /// <summary>Describes what is active right now (for tests and the debug log).</summary>
        public static string Describe()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return $"{QualityNames[Quality]}: scale {urp?.renderScale:0.00}, schatten {urp?.shadowDistance:0} m/{urp?.mainLightShadowmapResolution}, " +
                   $"vsync {QualitySettings.vSyncCount}, fps-limit {Application.targetFrameRate}, asset {urp?.name}";
        }
    }
}
