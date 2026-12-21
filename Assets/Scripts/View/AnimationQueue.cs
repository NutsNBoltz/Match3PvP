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
        private readonly List<(int x, int y)> _activeSweepOrigins = new List<(int x, int y)>(4);
        private readonly List<(int x, int y, TokenColor color)> _activeBoltTriggers = new List<(int x, int y, TokenColor color)>(4);
        private IReadOnlyList<(int x, int y)> _lastClearedCells;
        private bool _extraMoveAnnouncedThisMove;
        private bool _isBoosterSequence;
        private bool _simultaneousClearNext;
        private float _customSweepStaggerOverride;
        private int _chainTriggerCountThisStep;

        public bool IsAnimating => _isAnimating;
        public event Action OnValidMoveStarted;
        public event Action OnExtraMoveTriggered;
        public event Action<int> OnPointsScored;
        public event Action<BoosterChargeChangedEvent> OnBoosterChargeChanged;
        public event Action<TurnChangedEvent> OnTurnChanged;
        public event Action<BonusMoveGrantedEvent> OnBonusMoveGranted;
        public event Action<MatchEndedEvent> OnMatchEnded;

        public void Initialize(BoardView boardView)
        {
            _boardView = boardView;
            // Pre-allocate enough tween slots for 24-tile Bolt+Bolt combos & cascades with zero runtime resize allocs.
            PrimeTweenConfig.SetTweensCapacity(1024);
            PrimeTweenConfig.warnEndValueEqualsCurrent = false;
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
            _extraMoveAnnouncedThisMove = false;
            _isBoosterSequence = false;
            _simultaneousClearNext = false;
            _customSweepStaggerOverride = 0f;
            _chainTriggerCountThisStep = 0;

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
                        OnValidMoveStarted?.Invoke();
                        PlaySwap(swap);
                        break;

                    case SpecialCombineEvent combine:
                        OnValidMoveStarted?.Invoke();
                        PlaySpecialCombine(combine);
                        break;

                    case InvalidSwapEvent invalidSwap:
                        PlayInvalidSwap(invalidSwap);
                        break;

                    case BoosterChargeChangedEvent chargeChanged:
                        OnBoosterChargeChanged?.Invoke(chargeChanged);
                        PlayNextEvent();
                        break;

                    case BoosterFiredEvent boosterFired:
                        _isBoosterSequence = true;
                        PlayBoosterFired(boosterFired);
                        break;

                    case SpecialTriggeredEvent triggered:
                        PlaySpecialTriggered(triggered);
                        break;

                    case ClearEvent clear:
                        PlayClear(clear);
                        break;

                    case SpecialForgedEvent forged:
                        PlaySpecialForged(forged);
                        break;

                    case GravityDropEvent drop:
                        PlayGravityDrop(drop);
                        break;

                    case BoardReshuffledEvent reshuffle:
                        PlayReshuffle(reshuffle);
                        break;

                    case BonusMoveGrantedEvent bonus:
                        OnBonusMoveGranted?.Invoke(bonus);
                        PlayNextEvent();
                        break;

                    case TurnChangedEvent turnChanged:
                        _boardView.AudioView?.PlayTurnSwitchIfChanged(turnChanged.ActivePlayerIndex);
                        OnTurnChanged?.Invoke(turnChanged);
                        PlayNextEvent();
                        break;

                    case MatchEndedEvent matchEnded:
                        _boardView.AudioView?.PlayMatchWin();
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
            _boardView.AudioView?.PlaySwap();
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

        private void PlaySpecialCombine(SpecialCombineEvent e)
        {
            _boardView.AudioView?.PlaySwap();
            TileView swipedTile = _boardView.GetTileViewAt(e.FromX, e.FromY);
            TileView targetTile = _boardView.GetTileViewAt(e.ToX, e.ToY);
            if (swipedTile == null || targetTile == null)
            {
                PlayNextEvent();
                return;
            }

            swipedTile.StopActiveTweens();
            targetTile.StopActiveTweens();
            swipedTile.SetSelected(false);
            targetTile.SetSelected(false);
            swipedTile.SetSortingLifted(true);

            Vector3 targetPos = _boardView.GridToLocalPosition(e.ToX, e.ToY);

            // Only the swiped special moves onto the target special; target stays anchored and swells before detonation.
            _activeSequence = Sequence.Create()
                .Group(Tween.LocalPosition(swipedTile.transform, targetPos, SwapDuration, Ease.InQuad))
                .Group(Tween.Scale(swipedTile.transform, swipedTile.BaseScale * 1.14f, SwapDuration, Ease.OutQuad))
                .Group(Tween.Scale(targetTile.transform, targetTile.BaseScale * 1.12f, SwapDuration, Ease.OutQuad))
                .OnComplete(this, q => q.PlayNextEvent());
        }

        private void PlayInvalidSwap(InvalidSwapEvent e)
        {
            _boardView.AudioView?.PlayInvalidSwap();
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

        private void PlayBoosterFired(BoosterFiredEvent e)
        {
            _chainTriggerCountThisStep++;
            bool hasDownstreamSpecial = HasNextSpecialTrigger();

            if (e.Id == BoosterId.CrossCut)
            {
                _simultaneousClearNext = true;
                TileView centerTile = _boardView.GetTileViewAt(e.Col, e.Row);
                _boardView.AudioView?.PlayBombBlast(isDoubleBomb: false);

                if (centerTile != null)
                {
                    centerTile.StopActiveTweens();
                    // Brief inward pinch on target cell, then expanding ring + domino pause if another special chains.
                    Sequence seq = Sequence.Create()
                        .Chain(Tween.Scale(centerTile.transform, centerTile.BaseScale * 0.80f, 0.06f, Ease.InQuad))
                        .ChainCallback(this, q => q._boardView.EffectsView?.PlayCrossCutRing(e.Col, e.Row, e.PlayerIndex));
                    if (hasDownstreamSpecial)
                    {
                        seq.ChainDelay(GetChainBeatDelay());
                    }

                    _activeSequence = seq.OnComplete(this, q => q.PlayNextEvent());
                    return;
                }

                _boardView.EffectsView?.PlayCrossCutRing(e.Col, e.Row, e.PlayerIndex);
                AdvanceWithOptionalChainDelay(hasDownstreamSpecial);
                return;
            }

            if (e.Id == BoosterId.LineSweeper)
            {
                _activeSweepOrigins.Add((e.Col, e.Row));
                _customSweepStaggerOverride = 0.015f; // 15ms domino pop per cell
                _boardView.AudioView?.PlayLineSweep();
                _boardView.EffectsView?.PlayThinRailFlash(e.Col, e.Row, e.Direction, e.PlayerIndex);
                AdvanceWithOptionalChainDelay(hasDownstreamSpecial);
                return;
            }

            PlayNextEvent();
        }

        private void PlaySpecialTriggered(SpecialTriggeredEvent e)
        {
            // Ensure chain-triggered specials (even when hit by CrossCut booster) always run their full animations & stagger.
            _simultaneousClearNext = false;
            _chainTriggerCountThisStep++;

            if (_boardView.EffectsView != null)
            {
                bool hasHorizontal = e.Primary == SpecialType.LineHorizontal || e.Secondary == SpecialType.LineHorizontal;
                bool hasVertical = e.Primary == SpecialType.LineVertical || e.Secondary == SpecialType.LineVertical;
                bool hasBomb = e.Primary == SpecialType.Bomb || e.Secondary == SpecialType.Bomb;
                bool isDoubleBomb = e.Primary == SpecialType.Bomb && e.Secondary == SpecialType.Bomb;
                bool hasBolt = e.Primary == SpecialType.Bolt || e.Secondary == SpecialType.Bolt;

                if (hasHorizontal || hasVertical)
                {
                    _activeSweepOrigins.Add((e.X, e.Y));
                    _boardView.EffectsView.PlayLineSweep(e.X, e.Y, e.Color, hasHorizontal, hasVertical);
                    _boardView.AudioView?.PlayLineSweep();
                }

                if (hasBomb)
                {
                    _activeSweepOrigins.Add((e.X, e.Y));
                    _boardView.EffectsView.PlayBombExplosion(e.X, e.Y, e.Color, isDoubleBomb);
                    _boardView.AudioView?.PlayBombBlast(isDoubleBomb);
                }

                if (hasBolt)
                {
                    _activeBoltTriggers.Add((e.X, e.Y, e.Color));
                    _boardView.AudioView?.PlayBoltZap();
                }
            }

            // Pause briefly before the next chained special detonates so explosions read like a crisp domino chain.
            AdvanceWithOptionalChainDelay(HasNextSpecialTrigger());
        }

        private bool HasNextSpecialTrigger()
        {
            return _pendingEvents != null
                && _eventIndex < _pendingEvents.Count
                && _pendingEvents[_eventIndex] is SpecialTriggeredEvent;
        }

        private float GetChainBeatDelay()
        {
            // Crisp 0.16s beat for first few chain triggers; gently tightens to 0.11s on huge 4+ chains so it stays snappy.
            return _chainTriggerCountThisStep <= 3 ? 0.16f : 0.11f;
        }

        private void AdvanceWithOptionalChainDelay(bool shouldDelay)
        {
            if (shouldDelay)
            {
                _activeSequence = Sequence.Create()
                    .ChainDelay(GetChainBeatDelay())
                    .OnComplete(this, q => q.PlayNextEvent());
            }
            else
            {
                PlayNextEvent();
            }
        }

        private void PlayClear(ClearEvent e)
        {
            IReadOnlyList<(int x, int y)> cells = e.Cells;
            _lastClearedCells = cells;
            if (cells == null || cells.Count == 0)
            {
                _activeSweepOrigins.Clear();
                _activeBoltTriggers.Clear();
                PlayNextEvent();
                return;
            }

            bool hasSweepOrigin = _activeSweepOrigins.Count > 0;
            bool hasBolt = _activeBoltTriggers.Count > 0;
            bool simultaneous = _simultaneousClearNext;
            float sweepStagger = _customSweepStaggerOverride > 0f ? _customSweepStaggerOverride : 0.022f;
            if (!hasSweepOrigin && !hasBolt && !simultaneous)
            {
                _boardView.AudioView?.PlayMatchClear(e.CascadeStep);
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

                float delay;
                if (hasBolt)
                {
                    // Rapid-fire crackling bolt strikes across all zapped targets (from nearest triggered Bolt).
                    delay = Mathf.Min(i * 0.014f, 0.22f);
                    (int bx, int by, TokenColor bColor) = _activeBoltTriggers[0];
                    int bestBoltDist = Mathf.Abs(cx - bx) + Mathf.Abs(cy - by);
                    for (int b = 1; b < _activeBoltTriggers.Count; b++)
                    {
                        var candidate = _activeBoltTriggers[b];
                        int d = Mathf.Abs(cx - candidate.x) + Mathf.Abs(cy - candidate.y);
                        if (d < bestBoltDist)
                        {
                            bestBoltDist = d;
                            bx = candidate.x;
                            by = candidate.y;
                            bColor = candidate.color;
                        }
                    }

                    if ((cx != bx || cy != by) && _boardView.EffectsView != null)
                    {
                        _boardView.EffectsView.PlayBoltArc(bx, by, cx, cy, bColor, delay);
                    }
                }
                else if (simultaneous)
                {
                    delay = 0f;
                }
                else if (hasSweepOrigin)
                {
                    // Stagger tile pop by Manhattan distance from nearest line-sweep, rail, or bomb origin.
                    int minDist = int.MaxValue;
                    for (int s = 0; s < _activeSweepOrigins.Count; s++)
                    {
                        (int ox, int oy) = _activeSweepOrigins[s];
                        int d = Mathf.Abs(cx - ox) + Mathf.Abs(cy - oy);
                        if (d < minDist) minDist = d;
                    }

                    delay = minDist * sweepStagger;
                }
                else
                {
                    delay = i * ClearStagger;
                }

                Sequence popSeq = Sequence.Create()
                    .Chain(Tween.Scale(tile.transform, tile.BaseScale * 1.12f, ClearSwellDuration, Ease.OutQuad, startDelay: delay))
                    .ChainCallback(this, q => q.EmitSingleTilePoint())
                    .Chain(Tween.Scale(tile.transform, Vector3.zero, ClearPopDuration, Ease.InBack));

                seq.Group(popSeq);
                anyAnimated = true;
            }

            _activeSweepOrigins.Clear();
            _activeBoltTriggers.Clear();
            _simultaneousClearNext = false;
            _customSweepStaggerOverride = 0f;
            _chainTriggerCountThisStep = 0;

            if (!anyAnimated)
            {
                if (e.PointsEarned > 0)
                {
                    OnPointsScored?.Invoke(e.PointsEarned);
                }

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

        private void EmitSingleTilePoint()
        {
            OnPointsScored?.Invoke(BoardConstants.BasePointsPerTile);
        }

        private void ReleaseClearedCells(IReadOnlyList<(int x, int y)> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                (int cx, int cy) = cells[i];
                _boardView.ReleaseTileAt(cx, cy);
            }
        }

        private void PlaySpecialForged(SpecialForgedEvent e)
        {
            _boardView.FlashCellsForSpecialForge(_lastClearedCells, e.Color, e.X, e.Y);

            // Boosters may still forge special pieces in cascades, but never grant an extra move.
            if (!_isBoosterSequence && !_extraMoveAnnouncedThisMove)
            {
                _extraMoveAnnouncedThisMove = true;
                _boardView.AudioView?.PlayExtraMove();
                OnExtraMoveTriggered?.Invoke();
            }

            TileView forgedTile = _boardView.SpawnForgedSpecialView(e.X, e.Y, e.TileId, e.Color, e.Special);
            if (forgedTile == null)
            {
                PlayNextEvent();
                return;
            }

            forgedTile.transform.localScale = Vector3.zero;
            _activeSequence = Sequence.Create()
                .Chain(Tween.Scale(forgedTile.transform, forgedTile.BaseScale, duration: 0.16f, ease: Ease.OutBack))
                .OnComplete(this, q => q.PlayNextEvent());
        }

        private void PlayGravityDrop(GravityDropEvent e)
        {
            IReadOnlyList<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color, SpecialType special)> moves = e.Moves;
            if (moves == null || moves.Count == 0)
            {
                PlayNextEvent();
                return;
            }

            Sequence seq = Sequence.Create();
            bool anyAnimated = false;

            for (int i = 0; i < moves.Count; i++)
            {
                (int fromX, int fromY, int toX, int toY, int tileId, TokenColor color, SpecialType special) = moves[i];
                TileView tile = _boardView.PrepareDropTileView(fromX, fromY, toX, toY, tileId, color, special);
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

            _activeSequence = seq.OnComplete(this, q =>
            {
                q._boardView.AudioView?.PlayTileLand();
                q.PlayNextEvent();
            });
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

        private void CompleteReshuffleFlip(IReadOnlyList<(int x, int y, int tileId, TokenColor color, SpecialType special)> tiles)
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
            _activeSweepOrigins.Clear();
            _activeBoltTriggers.Clear();
            _lastClearedCells = null;
            _extraMoveAnnouncedThisMove = false;
            _simultaneousClearNext = false;
            _customSweepStaggerOverride = 0f;
            _chainTriggerCountThisStep = 0;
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
            _activeSweepOrigins.Clear();
            _activeBoltTriggers.Clear();
            _lastClearedCells = null;
            _extraMoveAnnouncedThisMove = false;
            _simultaneousClearNext = false;
            _customSweepStaggerOverride = 0f;
            _chainTriggerCountThisStep = 0;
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
