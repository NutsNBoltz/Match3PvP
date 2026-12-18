using System;
using System.Collections.Generic;
using Match3PvP.Core;
using PrimeTween;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Plays ordered Core/ BoardEvent streams sequentially via PrimeTween 1.5.2.
    /// Owns the _isAnimating input lock and guarantees clean unlock on completion, error, or teardown.
    /// </summary>
    public sealed class AnimationQueue : MonoBehaviour
    {
        private const float SwapDuration = 0.14f;
        private const float InvalidNudgeDuration = 0.095f;
        private const float InvalidReturnDuration = 0.105f;
        private const float ClearSwellDuration = 0.04f;
        private const float ClearPopDuration = 0.10f;
        private const float ClearStagger = 0.015f;
        private const float DropBaseDuration = 0.13f;
        private const float DropPerRowDuration = 0.018f;
        private const float DropMaxDuration = 0.25f;
        private const float DropColumnRipple = 0.012f;
        private const float ReshuffleFlipHalfDuration = 0.14f;

        private BoardView _boardView;
        private List<BoardEvent> _pendingEvents;
        private int _eventIndex;
        private Sequence _activeSequence;
        private bool _isAnimating;

        public bool IsAnimating => _isAnimating;
        public event Action<TurnChangedEvent> OnTurnChanged;
        public event Action<MatchEndedEvent> OnMatchEnded;

        public void Initialize(BoardView boardView)
        {
            _boardView = boardView;
        }

        /// <summary>
        /// Locks input synchronously and begins sequential playback of the BoardEvent list.
        /// </summary>
        public void PlayEvents(List<BoardEvent> events)
        {
            StopPlayback();

            if (events == null || events.Count == 0 || _boardView == null)
            {
                _isAnimating = false;
                return;
            }

            _isAnimating = true;
            _pendingEvents = events;
            _eventIndex = 0;

            PlayNextEvent();
        }

        private void PlayNextEvent()
        {
            if (this == null || _boardView == null)
            {
                _isAnimating = false;
                return;
            }

            if (_pendingEvents == null || _eventIndex >= _pendingEvents.Count)
            {
                CompletePlayback();
                return;
            }

            BoardEvent current = _pendingEvents[_eventIndex++];
            try
            {
                switch (current)
                {
                    case SwapEvent swap:
                        PlaySwap(swap);
                        break;

                    case InvalidSwapEvent invalidSwap:
                        PlayInvalidSwap(invalidSwap);
                        break;

                    case ClearEvent clear:
                        PlayClear(clear);
                        break;

                    case GravityDropEvent drop:
                        PlayGravityDrop(drop);
                        break;

                    case BoardReshuffledEvent reshuffle:
                        PlayReshuffle(reshuffle);
                        break;

                    case TurnChangedEvent turnChanged:
                        OnTurnChanged?.Invoke(turnChanged);
                        PlayNextEvent();
                        break;

                    case MatchEndedEvent matchEnded:
                        OnMatchEnded?.Invoke(matchEnded);
                        PlayNextEvent();
                        break;

                    default:
                        PlayNextEvent();
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Match3PvP] AnimationQueue error during {current?.GetType().Name}: {ex}");
                CompletePlayback();
            }
        }

        private void PlaySwap(SwapEvent e)
        {
            TileView tileA = _boardView.GetTileViewAt(e.X1, e.Y1);
            TileView tileB = _boardView.GetTileViewAt(e.X2, e.Y2);
            if (tileA == null || tileB == null)
            {
                _boardView.SwapGridViews(e.X1, e.Y1, e.X2, e.Y2);
                PlayNextEvent();
                return;
            }

            tileA.StopActiveTweens();
            tileB.StopActiveTweens();
            tileA.SetSelected(false);
            tileB.SetSelected(false);
            tileA.SetSortingLifted(true);

            Vector3 posA = _boardView.GridToLocalPosition(e.X1, e.Y1);
            Vector3 posB = _boardView.GridToLocalPosition(e.X2, e.Y2);

            _boardView.SwapGridViews(e.X1, e.Y1, e.X2, e.Y2);

            _activeSequence = Sequence.Create()
                .Group(Tween.LocalPosition(tileA.transform, posB, SwapDuration, Ease.OutQuad))
                .Group(Tween.LocalPosition(tileB.transform, posA, SwapDuration, Ease.OutQuad))
                .Group(Sequence.Create()
                    .Chain(Tween.Scale(tileA.transform, tileA.BaseScale * 1.08f, SwapDuration * 0.5f, Ease.OutQuad))
                    .Chain(Tween.Scale(tileA.transform, tileA.BaseScale, SwapDuration * 0.5f, Ease.InQuad)))
                .ChainCallback(tileA, t => t.SetSortingLifted(false))
                .OnComplete(this, q => q.PlayNextEvent());
        }

        private void PlayInvalidSwap(InvalidSwapEvent e)
        {
            TileView tileA = _boardView.GetTileViewAt(e.X1, e.Y1);
            TileView tileB = _boardView.GetTileViewAt(e.X2, e.Y2);
            if (tileA == null || tileB == null)
            {
                PlayNextEvent();
                return;
            }

            tileA.StopActiveTweens();
            tileB.StopActiveTweens();
            tileA.SetSelected(false);
            tileB.SetSelected(false);

            Vector3 posA = _boardView.GridToLocalPosition(e.X1, e.Y1);
            Vector3 posB = _boardView.GridToLocalPosition(e.X2, e.Y2);
            Vector3 nudgeA = Vector3.Lerp(posA, posB, 0.42f);
            Vector3 nudgeB = Vector3.Lerp(posB, posA, 0.42f);

            _activeSequence = Sequence.Create()
                .Group(Tween.LocalPosition(tileA.transform, nudgeA, InvalidNudgeDuration, Ease.OutQuad))
                .Group(Tween.LocalPosition(tileB.transform, nudgeB, InvalidNudgeDuration, Ease.OutQuad))
                .Chain(Tween.LocalPosition(tileA.transform, posA, InvalidReturnDuration, Ease.InOutQuad))
                .Group(Tween.LocalPosition(tileB.transform, posB, InvalidReturnDuration, Ease.InOutQuad))
                .OnComplete(this, q => q.PlayNextEvent());
        }

        private void PlayClear(ClearEvent e)
        {
            IReadOnlyList<(int x, int y)> cells = e.Cells;
            if (cells == null || cells.Count == 0)
            {
                PlayNextEvent();
                return;
            }

            Sequence seq = Sequence.Create();
            bool anyAnimated = false;

            for (int i = 0; i < cells.Count; i++)
            {
                (int cx, int cy) = cells[i];
                TileView tile = _boardView.GetTileViewAt(cx, cy);
                if (tile == null)
                {
                    continue;
                }

                tile.StopActiveTweens();
                float delay = i * ClearStagger;
                Sequence popSeq = Sequence.Create()
                    .Chain(Tween.Scale(tile.transform, tile.BaseScale * 1.12f, ClearSwellDuration, Ease.OutQuad, startDelay: delay))
                    .Chain(Tween.Scale(tile.transform, Vector3.zero, ClearPopDuration, Ease.InBack));

                seq.Group(popSeq);
                anyAnimated = true;
            }

            if (!anyAnimated)
            {
                ReleaseClearedCells(cells);
                PlayNextEvent();
                return;
            }

            _activeSequence = seq.OnComplete(this, q =>
            {
                q.ReleaseClearedCells(cells);
                q.PlayNextEvent();
            });
        }

        private void ReleaseClearedCells(IReadOnlyList<(int x, int y)> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                (int cx, int cy) = cells[i];
                _boardView.ReleaseTileAt(cx, cy);
            }
        }

        private void PlayGravityDrop(GravityDropEvent e)
        {
            IReadOnlyList<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> moves = e.Moves;
            if (moves == null || moves.Count == 0)
            {
                PlayNextEvent();
                return;
            }

            Sequence seq = Sequence.Create();
            bool anyAnimated = false;

            for (int i = 0; i < moves.Count; i++)
            {
                (int fromX, int fromY, int toX, int toY, int tileId, TokenColor color) = moves[i];
                TileView tile = _boardView.PrepareDropTileView(fromX, fromY, toX, toY, tileId, color);
                if (tile == null)
                {
                    continue;
                }

                tile.StopActiveTweens();

                int dropRows = Mathf.Max(1, fromY - toY);
                float duration = Mathf.Clamp(DropBaseDuration + dropRows * DropPerRowDuration, DropBaseDuration, DropMaxDuration);
                float columnDelay = toX * DropColumnRipple;
                Vector3 targetPos = _boardView.GridToLocalPosition(toX, toY);

                // Crisp gravity drop with a subtle tactile wood landing squash (never rubbery jelly).
                Vector3 squashScale = new Vector3(tile.BaseScale.x * 1.04f, tile.BaseScale.y * 0.95f, tile.BaseScale.z);
                Sequence tileSeq = Sequence.Create()
                    .Chain(Tween.LocalPosition(tile.transform, targetPos, duration, Ease.OutQuad, startDelay: columnDelay))
                    .Chain(Tween.Scale(tile.transform, squashScale, 0.035f, Ease.OutQuad))
                    .Chain(Tween.Scale(tile.transform, tile.BaseScale, 0.045f, Ease.OutQuad));

                seq.Group(tileSeq);
                anyAnimated = true;
            }

            if (!anyAnimated)
            {
                PlayNextEvent();
                return;
            }

            _activeSequence = seq.OnComplete(this, q => q.PlayNextEvent());
        }

        private void PlayReshuffle(BoardReshuffledEvent e)
        {
            Sequence shrinkSeq = Sequence.Create();
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TileView tile = _boardView.GetTileViewAt(x, y);
                    if (tile == null)
                    {
                        continue;
                    }

                    tile.StopActiveTweens();
                    shrinkSeq.Group(Tween.ScaleX(tile.transform, 0f, ReshuffleFlipHalfDuration, Ease.InQuad));
                }
            }

            _activeSequence = shrinkSeq.OnComplete(this, q => q.CompleteReshuffleFlip(e.Tiles));
        }

        private void CompleteReshuffleFlip(IReadOnlyList<(int x, int y, int tileId, TokenColor color)> tiles)
        {
            _boardView.ApplyReshuffleVisuals(tiles);

            Sequence expandSeq = Sequence.Create();
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TileView tile = _boardView.GetTileViewAt(x, y);
                    if (tile == null)
                    {
                        continue;
                    }

                    Vector3 startScale = new Vector3(0f, tile.BaseScale.y, tile.BaseScale.z);
                    tile.transform.localScale = startScale;
                    expandSeq.Group(Tween.ScaleX(tile.transform, tile.BaseScale.x, ReshuffleFlipHalfDuration, Ease.OutQuad));
                }
            }

            _activeSequence = expandSeq.OnComplete(this, q => q.PlayNextEvent());
        }

        private void CompletePlayback()
        {
            _pendingEvents = null;
            _eventIndex = 0;
            _isAnimating = false;
        }

        public void StopPlayback()
        {
            if (_activeSequence.isAlive)
            {
                _activeSequence.Stop();
            }

            _pendingEvents = null;
            _eventIndex = 0;
            _isAnimating = false;
        }

        private void OnDisable()
        {
            StopPlayback();
        }

        private void OnDestroy()
        {
            StopPlayback();
        }
    }
}
