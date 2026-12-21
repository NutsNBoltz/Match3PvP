using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Frames the 8x8 Timber Camp board inside a clean portrait mobile screen container.
    /// On widescreen Editor/WebGL displays, renders a centered portrait phone canvas over a dark
    /// outer letterbox; on actual portrait mobile devices, expands cleanly to fill the screen.
    /// </summary>
    public sealed class MobileViewportFrame : MonoBehaviour
    {
        private const int ScreenBgSortingOrder = -20;
        private const int ZoneShadeSortingOrder = -15;
        private const int BorderSortingOrder = -10;

        private static readonly Color OuterLetterboxColor = new Color32(0x11, 0x16, 0x18, 0xFF);
        private static readonly Color ScreenBorderColor = new Color32(0x36, 0x42, 0x47, 0xFF);
        private static readonly Color SafeZoneBandColor = new Color32(0x18, 0x20, 0x23, 0xAA);

        [Header("References")]
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private BoardView _boardView;
        [SerializeField] private GeometricBackgroundView _geometricBackground;
        [SerializeField] private Sprite _solidSquareSprite;

        [Header("Mobile Portrait Container")]
        [SerializeField] private float _targetAspectWidth = 9f;
        [SerializeField] private float _targetAspectHeight = 16.5f;
        [SerializeField] private float _sideMarginUnits = 0.26f;
        [SerializeField] private float _outerLetterboxPadding = 0.35f;
        [SerializeField] private float _boardVerticalOffset = -0.25f;
        [SerializeField] private float _borderThickness = 0.055f;

        private Transform _containerRoot;
        private Transform _screenBg;
        private Transform _topHudBand;
        private Transform _bottomTrayBand;
        private Transform _borderTop;
        private Transform _borderBottom;
        private Transform _borderLeft;
        private Transform _borderRight;

        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;

        public float MobileScreenWidth { get; private set; }
        public float MobileScreenHeight { get; private set; }

        private void Awake()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }

            if (_boardView == null)
            {
                _boardView = GetComponent<BoardView>();
            }

            if (_geometricBackground == null)
            {
                _geometricBackground = GetComponent<GeometricBackgroundView>();
                if (_geometricBackground == null)
                {
                    _geometricBackground = FindAnyObjectByType<GeometricBackgroundView>();
                }
            }

            BuildContainerVisuals();
            ApplyLayout(force: true);
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                ApplyLayout(force: false);
            }
        }

        private void BuildContainerVisuals()
        {
            if (_solidSquareSprite == null)
            {
                return;
            }

            _containerRoot = new GameObject("MobileScreenContainer").transform;
            _containerRoot.SetParent(transform, false);
            _containerRoot.localPosition = Vector3.zero;

            _screenBg = CreateQuad("MobileSlateBackdrop", TimberCampPalette.SlateBackdrop, ScreenBgSortingOrder);
            // When GeometricBackgroundView is active behind the board, hide the flat slate quad so
            // the procedural vignette + geometric pattern shines through cleanly.
            if (_geometricBackground != null)
            {
                _screenBg.gameObject.SetActive(false);
            }

            Color bandTint = _geometricBackground != null
                ? new Color32(0x10, 0x15, 0x18, 0x55)
                : SafeZoneBandColor;
            _topHudBand = CreateQuad("TopHudBandPreview", bandTint, ZoneShadeSortingOrder);
            _bottomTrayBand = CreateQuad("BottomTrayBandPreview", bandTint, ZoneShadeSortingOrder);

            _borderTop = CreateQuad("BorderTop", ScreenBorderColor, BorderSortingOrder);
            _borderBottom = CreateQuad("BorderBottom", ScreenBorderColor, BorderSortingOrder);
            _borderLeft = CreateQuad("BorderLeft", ScreenBorderColor, BorderSortingOrder);
            _borderRight = CreateQuad("BorderRight", ScreenBorderColor, BorderSortingOrder);
        }

        private Transform CreateQuad(string name, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_containerRoot, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _solidSquareSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return go.transform;
        }

        private void ApplyLayout(bool force)
        {
            if (_targetCamera == null)
            {
                return;
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            float boardFrameSize = _boardView != null ? _boardView.FrameWorldSize : 8.78f;
            float targetAspect = _targetAspectWidth / Mathf.Max(0.1f, _targetAspectHeight);
            float viewportAspect = _targetCamera.aspect > 0.01f ? _targetCamera.aspect : targetAspect;

            bool isWidescreenHost = viewportAspect > targetAspect + 0.04f;

            // Keep board comfortably padded from left/right mobile edges (protects OS back gestures).
            MobileScreenWidth = boardFrameSize + (_sideMarginUnits * 2f);
            MobileScreenHeight = isWidescreenHost
                ? MobileScreenWidth / targetAspect
                : MobileScreenWidth / viewportAspect;

            // Offset board slightly below vertical center so top HUD (notch + P1/P2 cards + 5 pips) has room.
            if (_boardView != null)
            {
                _boardView.SetBoardVisualOffset(new Vector3(0f, _boardVerticalOffset, 0f));
            }

            // Configure camera backdrop and orthographic fit.
            _targetCamera.orthographic = true;
            _targetCamera.clearFlags = CameraClearFlags.SolidColor;
            _targetCamera.backgroundColor = isWidescreenHost ? OuterLetterboxColor : TimberCampPalette.SlateBackdrop;
            _targetCamera.transform.position = new Vector3(0f, 0f, -10f);

            float fitHeight = isWidescreenHost
                ? (MobileScreenHeight + _outerLetterboxPadding * 2f)
                : MobileScreenHeight;
            float fitWidth = isWidescreenHost
                ? (MobileScreenWidth + _outerLetterboxPadding * 2f)
                : MobileScreenWidth;

            float sizeForHeight = fitHeight * 0.5f;
            float sizeForWidth = (fitWidth / viewportAspect) * 0.5f;
            _targetCamera.orthographicSize = Mathf.Max(sizeForHeight, sizeForWidth);

            UpdateContainerQuads(boardFrameSize, isWidescreenHost);
        }

        private void UpdateContainerQuads(float boardFrameSize, bool showOuterBorder)
        {
            if (_containerRoot == null)
            {
                return;
            }

            float halfW = MobileScreenWidth * 0.5f;
            float halfH = MobileScreenHeight * 0.5f;

            _screenBg.localPosition = Vector3.zero;
            _screenBg.localScale = new Vector3(MobileScreenWidth, MobileScreenHeight, 1f);

            // Subtle top HUD band (above the board frame) and bottom resting/tray band (below the board frame).
            float boardTop = _boardVerticalOffset + (boardFrameSize * 0.5f);
            float boardBottom = _boardVerticalOffset - (boardFrameSize * 0.5f);

            float topBandHeight = Mathf.Max(0f, (halfH - boardTop) - 0.35f);
            _topHudBand.gameObject.SetActive(topBandHeight > 0.2f);
            if (topBandHeight > 0.2f)
            {
                _topHudBand.localPosition = new Vector3(0f, halfH - (topBandHeight * 0.5f), 0f);
                _topHudBand.localScale = new Vector3(MobileScreenWidth, topBandHeight, 1f);
            }

            float bottomBandHeight = Mathf.Max(0f, (boardBottom - (-halfH)) - 0.35f);
            _bottomTrayBand.gameObject.SetActive(bottomBandHeight > 0.2f);
            if (bottomBandHeight > 0.2f)
            {
                _bottomTrayBand.localPosition = new Vector3(0f, -halfH + (bottomBandHeight * 0.5f), 0f);
                _bottomTrayBand.localScale = new Vector3(MobileScreenWidth, bottomBandHeight, 1f);
            }

            // Show subtle phone-edge border only when previewing on widescreen desktop/WebGL.
            _borderTop.gameObject.SetActive(showOuterBorder);
            _borderBottom.gameObject.SetActive(showOuterBorder);
            _borderLeft.gameObject.SetActive(showOuterBorder);
            _borderRight.gameObject.SetActive(showOuterBorder);

            if (showOuterBorder)
            {
                float t = _borderThickness;
                _borderTop.localPosition = new Vector3(0f, halfH + t * 0.5f, 0f);
                _borderTop.localScale = new Vector3(MobileScreenWidth + t * 2f, t, 1f);

                _borderBottom.localPosition = new Vector3(0f, -halfH - t * 0.5f, 0f);
                _borderBottom.localScale = new Vector3(MobileScreenWidth + t * 2f, t, 1f);

                _borderLeft.localPosition = new Vector3(-halfW - t * 0.5f, 0f, 0f);
                _borderLeft.localScale = new Vector3(t, MobileScreenHeight, 1f);

                _borderRight.localPosition = new Vector3(halfW + t * 0.5f, 0f, 0f);
                _borderRight.localScale = new Vector3(t, MobileScreenHeight, 1f);
            }
        }
    }
}
