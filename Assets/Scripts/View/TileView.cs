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

        [SerializeField] private SpriteRenderer _tokenRenderer;
        [SerializeField] private SpriteRenderer _specialBadgeRenderer;
        [SerializeField] private SpriteRenderer _highlightRenderer;
        [SerializeField] private SpriteRenderer _contrastBackdropRenderer;

        private Vector3 _baseScale = Vector3.one;
        private Tween _scaleTween;
        private Tween _moveTween;

        public int TileId { get; private set; }
        public TokenColor Color { get; private set; }
        public SpecialType Special { get; private set; }
        public int GridX { get; private set; }
        public int GridY { get; private set; }
        public bool IsSelected { get; private set; }

        /// <summary>
        /// Programmatic initializer used when BoardView creates pooled TileViews at startup.
        /// </summary>
        public void InitializeRenderers(
            SpriteRenderer tokenRenderer,
            SpriteRenderer specialBadgeRenderer,
            SpriteRenderer highlightRenderer,
            SpriteRenderer contrastBackdropRenderer,
            Vector3 baseScale)
        {
            _tokenRenderer = tokenRenderer;
            _specialBadgeRenderer = specialBadgeRenderer;
            _highlightRenderer = highlightRenderer;
            _contrastBackdropRenderer = contrastBackdropRenderer;
            _baseScale = baseScale;
            transform.localScale = _baseScale;

            if (_specialBadgeRenderer != null)
            {
                _specialBadgeRenderer.enabled = false;
            }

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
        /// </summary>
        public void Bind(TileData data, int gridX, int gridY, Sprite tokenSprite, Sprite specialBadgeSprite, bool highContrast)
        {
            StopActiveTweens();

            TileId = data.TileId;
            Color = data.Color;
            Special = data.Special;
            GridX = gridX;
            GridY = gridY;
            IsSelected = false;

            if (_tokenRenderer != null)
            {
                _tokenRenderer.sprite = tokenSprite;
                // Keep white tint when using pre-colored carved sprites; fall back to palette tint if sprite is missing.
                _tokenRenderer.color = tokenSprite != null ? UnityEngine.Color.white : TimberCampPalette.GetTokenColor(data.Color);
                _tokenRenderer.sortingOrder = BaseSortingOrder;
            }

            if (_specialBadgeRenderer != null)
            {
                bool hasSpecial = data.Special != SpecialType.None && specialBadgeSprite != null;
                _specialBadgeRenderer.sprite = specialBadgeSprite;
                _specialBadgeRenderer.enabled = hasSpecial;
                _specialBadgeRenderer.sortingOrder = BaseSortingOrder + 2;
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
        /// Toggles selected/lifted state with a snappy, non-overlapping PrimeTween scale beat.
        /// </summary>
        public void SetSelected(bool selected)
        {
            if (IsSelected == selected)
            {
                return;
            }

            IsSelected = selected;

            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = selected;
            }

            if (_tokenRenderer != null)
            {
                _tokenRenderer.sortingOrder = selected ? LiftedSortingOrder : BaseSortingOrder;
            }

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

        public Vector3 BaseScale => _baseScale;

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

            if (_specialBadgeRenderer != null)
            {
                _specialBadgeRenderer.sortingOrder = lifted ? LiftedSortingOrder + 2 : BaseSortingOrder + 2;
            }
        }

        public void RebindSprite(TokenColor color, Sprite tokenSprite)
        {
            Color = color;
            if (_tokenRenderer != null)
            {
                _tokenRenderer.sprite = tokenSprite;
                _tokenRenderer.color = tokenSprite != null
                    ? UnityEngine.Color.white
                    : TimberCampPalette.GetTokenColor(color);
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
