using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace Match3PvP.View
{
    /// <summary>
    /// Lightweight, swappable procedural geometric background system for Match3PvP.
    /// Generates zero-moiré tileable Texture2Ds (SlateGrid, WarmHexTable, DraftChevrons) plus a
    /// smooth radial vignette / center spotlight, renders behind the 8x8 duel board, and exposes
    /// the live textures & UV drift to StartMenuView so menus and gameplay share one cohesive style.
    /// Supports smooth dim/focus transitions when popups or rematch overlays are open.
    /// </summary>
    public sealed class GeometricBackgroundView : MonoBehaviour
    {
        private const int PatternTexSize = 256;
        private const int VignetteTexSize = 256;

        [Header("Preset Selection")]
        [SerializeField] private BackgroundStyle _activeStyle = BackgroundStyle.SlateGrid;
        [SerializeField] private BackgroundPresetAsset _customPresetOverride;

        [Header("Readability & Motion Overrides")]
        [SerializeField] private bool _useCustomTuning;
        [Range(0.01f, 0.14f)] [SerializeField] private float _lineAlpha = 0.055f;
        [Range(2f, 16f)] [SerializeField] private float _gridScale = 6.0f;
        [Range(0f, 1.5f)] [SerializeField] private float _vignetteStrength = 0.90f;
        [SerializeField] private Vector2 _driftSpeed = new Vector2(0.007f, 0.004f);

        [Header("Popup / Modal Dimming")]
        [Range(0f, 0.75f)] [SerializeField] private float _dimOverlayAlpha = 0.42f;
        [SerializeField] private float _dimTransitionDuration = 0.22f;

        [Header("Layout")]
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private float _portraitTargetAspect = 9f / 16.5f;

        private GameObject _bgCanvasRoot;
        private RectTransform _safePortraitRoot;
        private RawImage _vignetteRawImage;
        private RawImage _patternRawImage;
        private Image _dimScrimImage;

        private Texture2D _vignetteTexture;
        private Texture2D _patternTexture;
        private BackgroundPresetSettings _currentSettings;
        private BackgroundStyle _appliedStyle;
        private Vector2 _uvOffset;
        private Tween _dimTween;

        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;

        public BackgroundStyle ActiveStyle => _activeStyle;
        public BackgroundPresetSettings CurrentSettings => _currentSettings;
        public Texture2D VignetteTexture => _vignetteTexture;
        public Texture2D PatternTexture => _patternTexture;
        public Vector2 CurrentUvOffset => _uvOffset;
        public float EffectiveGridScale => _useCustomTuning ? _gridScale : _currentSettings.GridScale;
        public Color EffectiveLineTint
        {
            get
            {
                Color c = _currentSettings.LineColor;
                c.a = _useCustomTuning ? _lineAlpha : _currentSettings.LineAlpha;
                return c;
            }
        }

        public event Action OnStyleChanged;

        private void Awake()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }

            BuildBackgroundCanvas();
            ApplyStyle(_activeStyle, forceRebuild: true);
            ApplySafePortraitBounds();
        }

        private void Update()
        {
            // Detect live Inspector style changes in Play Mode.
            if (_appliedStyle != _activeStyle)
            {
                ApplyStyle(_activeStyle, forceRebuild: true);
            }

            Vector2 speed = _useCustomTuning ? _driftSpeed : _currentSettings.DriftSpeed;
            if (speed.sqrMagnitude > 0.0000001f)
            {
                _uvOffset.x = (_uvOffset.x + speed.x * Time.unscaledDeltaTime) % 1f;
                _uvOffset.y = (_uvOffset.y + speed.y * Time.unscaledDeltaTime) % 1f;
                UpdatePatternUvRect(_patternRawImage);
            }
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastScreenW
                || Screen.height != _lastScreenH
                || Screen.safeArea != _lastSafeArea)
            {
                ApplySafePortraitBounds();
                UpdatePatternUvRect(_patternRawImage);
            }
        }

        /// <summary>
        /// Swaps the active geometric background preset live in Play Mode.
        /// </summary>
        public void SetStyle(BackgroundStyle style)
        {
            _activeStyle = style;
            ApplyStyle(style, forceRebuild: true);
        }

        /// <summary>
        /// Cycles SlateGrid -> WarmHexTable -> DraftChevrons -> SlateGrid.
        /// </summary>
        public BackgroundStyle CycleStyle()
        {
            int next = ((int)_activeStyle + 1) % 3;
            SetStyle((BackgroundStyle)next);
            return _activeStyle;
        }

        /// <summary>
        /// Smoothly dims or restores the board backdrop when popups or rematch dialogs open.
        /// </summary>
        public void SetDimmed(bool dimmed)
        {
            if (_dimScrimImage == null)
            {
                return;
            }

            if (_dimTween.isAlive) _dimTween.Stop();

            float targetAlpha = dimmed ? _dimOverlayAlpha : 0f;
            _dimTween = Tween.Alpha(_dimScrimImage, targetAlpha, _dimTransitionDuration, Ease.OutQuad);
        }

        /// <summary>
        /// Helper for StartMenuView (or other UI panels) to apply aspect-safe, zero-moiré UV tiling
        /// matching the active preset and slow drift.
        /// </summary>
        public void UpdatePatternUvRect(RawImage targetImage)
        {
            if (targetImage == null || _patternTexture == null)
            {
                return;
            }

            Rect rect = targetImage.rectTransform.rect;
            float aspect = (rect.width > 1f && rect.height > 1f)
                ? (rect.height / rect.width)
                : (16.5f / 9f);

            float scaleX = EffectiveGridScale;
            float scaleY = scaleX * aspect;

            targetImage.uvRect = new Rect(_uvOffset.x, _uvOffset.y, scaleX, scaleY);
            targetImage.color = EffectiveLineTint;
        }

        private void ApplyStyle(BackgroundStyle style, bool forceRebuild)
        {
            if (!forceRebuild && _appliedStyle == style && _vignetteTexture != null && _patternTexture != null)
            {
                return;
            }

            _appliedStyle = style;
            _currentSettings = (_customPresetOverride != null && _customPresetOverride.Settings.Style == style)
                ? _customPresetOverride.Settings
                : BackgroundPresetSettings.GetDefault(style);

            if (!_useCustomTuning)
            {
                _lineAlpha = _currentSettings.LineAlpha;
                _gridScale = _currentSettings.GridScale;
                _vignetteStrength = _currentSettings.VignetteStrength;
                _driftSpeed = _currentSettings.DriftSpeed;
            }

            RebuildTextures();

            if (_vignetteRawImage != null)
            {
                _vignetteRawImage.texture = _vignetteTexture;
                _vignetteRawImage.color = Color.white;
            }

            if (_patternRawImage != null)
            {
                _patternRawImage.texture = _patternTexture;
                UpdatePatternUvRect(_patternRawImage);
            }

            OnStyleChanged?.Invoke();
        }

        private void RebuildTextures()
        {
            ReleaseTextures();

            float vigStrength = _useCustomTuning ? _vignetteStrength : _currentSettings.VignetteStrength;
            _vignetteTexture = GenerateVignetteTexture(
                _currentSettings.CenterColor,
                _currentSettings.EdgeColor,
                vigStrength,
                _currentSettings.CenterSpotlightStrength);

            switch (_currentSettings.Style)
            {
                case BackgroundStyle.WarmHexTable:
                    _patternTexture = GenerateHexWireframeTexture();
                    break;
                case BackgroundStyle.DraftChevrons:
                    _patternTexture = GenerateDraftChevronsTexture();
                    break;
                case BackgroundStyle.SlateGrid:
                default:
                    _patternTexture = GenerateSlateGridTexture();
                    break;
            }
        }

        private void BuildBackgroundCanvas()
        {
            _bgCanvasRoot = new GameObject("GeometricBackgroundCanvas");
            _bgCanvasRoot.transform.SetParent(transform, false);

            var canvas = _bgCanvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _targetCamera;
            canvas.planeDistance = 15f; // Camera at z=-10 -> canvas at z=+5, cleanly behind 8x8 board at z=0.
            canvas.sortingOrder = -25;

            var scaler = _bgCanvasRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var safeGo = new GameObject("SafePortraitBgRoot");
            safeGo.transform.SetParent(_bgCanvasRoot.transform, false);
            _safePortraitRoot = safeGo.AddComponent<RectTransform>();

            // Layer 1: Smooth radial vignette + optional center spotlight
            var vigGo = new GameObject("VignetteLayer");
            vigGo.transform.SetParent(_safePortraitRoot, false);
            var vigRect = vigGo.AddComponent<RectTransform>();
            vigRect.anchorMin = Vector2.zero;
            vigRect.anchorMax = Vector2.one;
            vigRect.offsetMin = Vector2.zero;
            vigRect.offsetMax = Vector2.zero;
            _vignetteRawImage = vigGo.AddComponent<RawImage>();
            _vignetteRawImage.raycastTarget = false;

            // Layer 2: Tileable anti-aliased geometric pattern
            var patGo = new GameObject("PatternLayer");
            patGo.transform.SetParent(_safePortraitRoot, false);
            var patRect = patGo.AddComponent<RectTransform>();
            patRect.anchorMin = Vector2.zero;
            patRect.anchorMax = Vector2.one;
            patRect.offsetMin = Vector2.zero;
            patRect.offsetMax = Vector2.zero;
            _patternRawImage = patGo.AddComponent<RawImage>();
            _patternRawImage.raycastTarget = false;

            // Layer 3: Optional popup/modal dim scrim
            var dimGo = new GameObject("DimScrimLayer");
            dimGo.transform.SetParent(_safePortraitRoot, false);
            var dimRect = dimGo.AddComponent<RectTransform>();
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            _dimScrimImage = dimGo.AddComponent<Image>();
            _dimScrimImage.color = new Color(0.04f, 0.05f, 0.07f, 0f);
            _dimScrimImage.raycastTarget = false;
        }

        private void ApplySafePortraitBounds()
        {
            if (_safePortraitRoot == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            _lastSafeArea = Screen.safeArea;

            float screenAspect = (float)Screen.width / Screen.height;
            float minX = 0f;
            float maxX = 1f;

            if (screenAspect > _portraitTargetAspect + 0.04f)
            {
                float normalizedPortraitWidth = _portraitTargetAspect / screenAspect;
                float margin = (1f - normalizedPortraitWidth) * 0.5f;
                minX = margin;
                maxX = 1f - margin;
            }

            _safePortraitRoot.anchorMin = new Vector2(minX, 0f);
            _safePortraitRoot.anchorMax = new Vector2(maxX, 1f);
            _safePortraitRoot.offsetMin = Vector2.zero;
            _safePortraitRoot.offsetMax = Vector2.zero;
        }

        private static Texture2D GenerateVignetteTexture(
            Color centerColor,
            Color edgeColor,
            float vignetteStrength,
            float spotlightStrength)
        {
            var tex = new Texture2D(VignetteTexSize, VignetteTexSize, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "BgVignette_Procedural"
            };

            var pixels = new Color32[VignetteTexSize * VignetteTexSize];
            float inv = 1f / (VignetteTexSize - 1);

            for (int y = 0; y < VignetteTexSize; y++)
            {
                float ny = (y * inv - 0.5f) * 2f;
                // Slightly offset spotlight center toward the 8x8 board area (slightly below vertical center).
                float spotDy = (y * inv - 0.46f) * 2f;

                for (int x = 0; x < VignetteTexSize; x++)
                {
                    float nx = (x * inv - 0.5f) * 2f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float vigT = Mathf.SmoothStep(0f, 1.28f, dist * Mathf.Clamp(vignetteStrength, 0.1f, 1.5f));
                    Color col = Color.Lerp(centerColor, edgeColor, vigT);

                    if (spotlightStrength > 0.001f)
                    {
                        float spotDist = Mathf.Sqrt(nx * nx + spotDy * spotDy);
                        float spot = Mathf.Pow(Mathf.Clamp01(1f - spotDist * 0.95f), 2.2f) * spotlightStrength;
                        col.r = Mathf.Clamp01(col.r + spot * 0.20f);
                        col.g = Mathf.Clamp01(col.g + spot * 0.22f);
                        col.b = Mathf.Clamp01(col.b + spot * 0.24f);
                    }

                    col.a = 1f;
                    pixels[y * VignetteTexSize + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        /// <summary>
        /// Preset 1: SlateGrid — faint architectural hairline grid + subtle "+" crosshairs at intersections.
        /// Softly anti-aliased to prevent mipmap/scaling moiré.
        /// </summary>
        private static Texture2D GenerateSlateGridTexture()
        {
            var tex = CreatePatternTexture("BgPattern_SlateGrid");
            var pixels = new Color32[PatternTexSize * PatternTexSize];

            const float lineHalfWidth = 1.15f;
            const float crossArmLength = 13.0f;
            const float crossHalfWidth = 1.75f;

            for (int y = 0; y < PatternTexSize; y++)
            {
                float dyEdge = Mathf.Min(y, PatternTexSize - y);
                for (int x = 0; x < PatternTexSize; x++)
                {
                    float dxEdge = Mathf.Min(x, PatternTexSize - x);

                    // Faint hairline grid along tile boundaries
                    float gx = SmoothLine(dxEdge, lineHalfWidth);
                    float gy = SmoothLine(dyEdge, lineHalfWidth);
                    float gridAlpha = Mathf.Max(gx, gy) * 0.55f;

                    // Crisp subtle "+" crosshair at intersections (0, 0)
                    float crossH = (dxEdge <= crossArmLength) ? SmoothLine(dyEdge, crossHalfWidth) : 0f;
                    float crossV = (dyEdge <= crossArmLength) ? SmoothLine(dxEdge, crossHalfWidth) : 0f;
                    float crossAlpha = Mathf.Max(crossH, crossV) * 1.0f;

                    float a = Mathf.Clamp01(Mathf.Max(gridAlpha, crossAlpha));
                    pixels[y * PatternTexSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        /// <summary>
        /// Preset 2: WarmHexTable — seamless low-opacity hexagonal / isometric wireframe tessellation.
        /// </summary>
        private static Texture2D GenerateHexWireframeTexture()
        {
            var tex = CreatePatternTexture("BgPattern_WarmHexTable");
            var pixels = new Color32[PatternTexSize * PatternTexSize];

            // Seamless 2x2 brick-offset hexagon cell layout inside [0, 1) x [0, 1).
            const float lineThickness = 0.018f;
            const float feather = 0.012f;

            for (int y = 0; y < PatternTexSize; y++)
            {
                float v = (y + 0.5f) / PatternTexSize;
                for (int x = 0; x < PatternTexSize; x++)
                {
                    float u = (x + 0.5f) / PatternTexSize;

                    // Tileable hex distance using dual offset grids (guarantees seamless wrapping on all 4 edges).
                    float d1 = HexEdgeDistance(u * 2f, v * 2f);
                    float d2 = HexEdgeDistance((u * 2f) + 0.5f, (v * 2f) + 0.5f);
                    float edgeDist = Mathf.Min(d1, d2);

                    float a = 1f - Mathf.SmoothStep(lineThickness, lineThickness + feather, edgeDist);
                    pixels[y * PatternTexSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static float HexEdgeDistance(float gx, float gy)
        {
            float fx = Mathf.Abs(gx - Mathf.Floor(gx) - 0.5f);
            float fy = Mathf.Abs(gy - Mathf.Floor(gy) - 0.5f);
            // Distance to regular hex boundary inside unit cell
            float hexDist = Mathf.Max(fx * 1.0f + fy * 0.57735f, fy * 1.1547f);
            return Mathf.Abs(0.50f - hexDist);
        }

        /// <summary>
        /// Preset 3: DraftChevrons — subtle angled 45-degree architectural stripes/chevrons.
        /// </summary>
        private static Texture2D GenerateDraftChevronsTexture()
        {
            var tex = CreatePatternTexture("BgPattern_DraftChevrons");
            var pixels = new Color32[PatternTexSize * PatternTexSize];

            const float stripeCount = 4f; // Seamless integer frequency on [0, 1)

            for (int y = 0; y < PatternTexSize; y++)
            {
                float v = (y + 0.5f) / PatternTexSize;
                for (int x = 0; x < PatternTexSize; x++)
                {
                    float u = (x + 0.5f) / PatternTexSize;

                    // Folded chevron wave: 45-degree architectural herringbone/chevron bands
                    float foldU = Mathf.Abs((u * 2f) - 1f);
                    float phase = (foldU + v) * stripeCount;
                    float frac = phase - Mathf.Floor(phase);

                    // Soft anti-aliased architectural band + fine drafting edge line
                    float band = Mathf.SmoothStep(0.06f, 0.14f, frac) * (1f - Mathf.SmoothStep(0.46f, 0.54f, frac));
                    float edgeLine = 1f - Mathf.SmoothStep(0.012f, 0.036f, Mathf.Min(frac, 1f - frac));
                    float a = Mathf.Clamp01((band * 0.42f) + (edgeLine * 0.65f));

                    pixels[y * PatternTexSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static Texture2D CreatePatternTexture(string texName)
        {
            return new Texture2D(PatternTexSize, PatternTexSize, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = texName
            };
        }

        private static float SmoothLine(float distancePx, float halfWidthPx)
        {
            return 1f - Mathf.SmoothStep(halfWidthPx * 0.45f, halfWidthPx + 0.9f, distancePx);
        }

        private void ReleaseTextures()
        {
            if (_vignetteTexture != null)
            {
                Destroy(_vignetteTexture);
                _vignetteTexture = null;
            }

            if (_patternTexture != null)
            {
                Destroy(_patternTexture);
                _patternTexture = null;
            }
        }

        private void OnDestroy()
        {
            if (_dimTween.isAlive) _dimTween.Stop();
            ReleaseTextures();
        }
    }
}
