using Match3PvP.Core;
using PrimeTween;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Pooled visual representation of a single Core/ tile.
    /// Owns zero gameplay rules; tracks its own PrimeTween handles safely.
    /// </summary>
    public sealed class TileView : MonoBehaviour
    {
        private const int BaseSortingOrder = 10;
        private const int LiftedSortingOrder = 15;
        private const float SelectedScaleMultiplier = 1.08f;
        private const float DimmedBrightness = 0.72f;

        [SerializeField] private SpriteRenderer _tokenRenderer;
        [SerializeField] private SpriteRenderer _highlightRenderer;
        [SerializeField] private SpriteRenderer _contrastBackdropRenderer;

        private Vector3 _baseScale = Vector3.one;
        private Color _baseTokenTint = UnityEngine.Color.white;
        private Tween _scaleTween;
        private Tween _moveTween;

        public int TileId { get; private set; }
        public TokenColor Color { get; private set; }
        public SpecialType Special { get; private set; }
        public int GridX { get; private set; }
        public int GridY { get; private set; }
        public bool IsSelected { get; private set; }
        public bool IsDimmed { get; private set; }
        public Vector3 BaseScale => _baseScale;

        /// <summary>
        /// Programmatic initializer used when BoardView creates pooled TileViews at startup.
        /// </summary>
        public void InitializeRenderers(
            SpriteRenderer tokenRenderer,
            SpriteRenderer highlightRenderer,
            SpriteRenderer contrastBackdropRenderer,
            Vector3 baseScale)
        {
            _tokenRenderer = tokenRenderer;
            _highlightRenderer = highlightRenderer;
            _contrastBackdropRenderer = contrastBackdropRenderer;
            _baseScale = baseScale;
            transform.localScale = _baseScale;

            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = false;
            }

            if (_contrastBackdropRenderer != null)
            {
                _contrastBackdropRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Binds this pooled view to a Core/ TileData snapshot and grid position.
        /// Special pieces replace the base shape with a single grayscale-shaded special sprite tinted to TokenColor.
        /// </summary>
        public void Bind(TileData data, int gridX, int gridY, Sprite tokenSprite, Sprite specialSprite, bool highContrast)
        {
            StopActiveTweens();

            TileId = data.TileId;
            Color = data.Color;
            Special = data.Special;
            GridX = gridX;
            GridY = gridY;
            IsSelected = false;
            IsDimmed = false;

            bool useSpecialSprite = data.Special != SpecialType.None && specialSprite != null;
            Sprite activeSprite = useSpecialSprite ? specialSprite : tokenSprite;

            // Normal sprites are pre-colored (white tint); grayscale special sprites are tinted to match TokenColor.
            _baseTokenTint = (useSpecialSprite || activeSprite == null)
                ? TimberCampPalette.GetTokenColor(data.Color)
                : UnityEngine.Color.white;

            if (_tokenRenderer != null)
            {
                _tokenRenderer.sprite = activeSprite;
                _tokenRenderer.color = _baseTokenTint;
                _tokenRenderer.sortingOrder = BaseSortingOrder;
            }

            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = false;
                _highlightRenderer.sortingOrder = BaseSortingOrder + 1;
            }

            SetHighContrast(highContrast);
            transform.localScale = _baseScale;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Shows or hides the crisp brass/amber selection ring (used on hover and drag/select).
        /// </summary>
        public void SetHighlightRing(bool visible)
        {
            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = visible;
            }
        }

        /// <summary>
        /// Slightly dims non-matching neighbors during hover/drag to sharpen playable-state contrast.
        /// </summary>
        public void SetDimmed(bool dimmed)
        {
            if (IsDimmed == dimmed)
            {
                return;
            }

            IsDimmed = dimmed;
            float factor = dimmed ? DimmedBrightness : 1f;

            if (_tokenRenderer != null)
            {
                _tokenRenderer.color = new Color(
                    _baseTokenTint.r * factor,
                    _baseTokenTint.g * factor,
                    _baseTokenTint.b * factor,
                    _baseTokenTint.a);
            }
        }

        /// <summary>
        /// Toggles selected/lifted state with a snappy, non-overlapping PrimeTween scale beat.
        /// </summary>
        public void SetSelected(bool selected)
        {
            if (IsSelected == selected)
            {
                return;
            }

            IsSelected = selected;
            SetHighlightRing(selected);
            SetSortingLifted(selected);

            if (_scaleTween.isAlive)
            {
                _scaleTween.Stop();
            }

            Vector3 targetScale = selected ? _baseScale * SelectedScaleMultiplier : _baseScale;
            _scaleTween = Tween.Scale(transform, targetScale, duration: 0.10f, ease: Ease.OutQuad);
        }

        /// <summary>
        /// Toggles an extra dark backing silhouette for high-contrast accessibility mode.
        /// </summary>
        public void SetHighContrast(bool enabled)
        {
            if (_contrastBackdropRenderer != null)
            {
                _contrastBackdropRenderer.enabled = enabled;
                _contrastBackdropRenderer.sortingOrder = BaseSortingOrder - 1;
            }
        }

        public void SetGridCoordinates(int gridX, int gridY)
        {
            GridX = gridX;
            GridY = gridY;
        }

        public void SetSortingLifted(bool lifted)
        {
            if (_tokenRenderer != null)
            {
                _tokenRenderer.sortingOrder = lifted ? LiftedSortingOrder : BaseSortingOrder;
            }
        }

        public void StopActiveTweens()
        {
            if (_scaleTween.isAlive)
            {
                _scaleTween.Stop();
            }

            if (_moveTween.isAlive)
            {
                _moveTween.Stop();
            }
        }

        private void OnDisable()
        {
            StopActiveTweens();
        }

        private void OnDestroy()
        {
            StopActiveTweens();
        }
    }
}
