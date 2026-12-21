using System;
using System.Collections;
using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Configurable human tempo and attention pacing parameters for BotController.
    /// All random rolls consume the bot's deterministic System.Random (zero UnityEngine.Random).
    /// </summary>
    [Serializable]
    public struct BotPacingConfig
    {
        [Header("Routine Swap Tempo")]
        public float RoutineMinDelay;
        public float RoutineMaxDelay;

        [Header("Post-Cascade / Big Combo Re-Read")]
        public float PostCascadeExtraMin;
        public float PostCascadeExtraMax;

        [Header("Booster Charged / Targeting Hesitation")]
        public float BoosterHesitationMin;
        public float BoosterHesitationMax;

        [Header("Occasional Distracted Stall")]
        [Range(0f, 0.25f)] public float DistractedChance;
        public float DistractedMinDelay;
        public float DistractedMaxDelay;

        [Header("Turn Start Banner Buffer")]
        public float TurnStartExtraMin;
        public float TurnStartExtraMax;

        [Header("Low-Timer Urgency")]
        public float LowTimerThresholdSeconds;
        public float UrgentMinDelay;
        public float UrgentMaxDelay;

        [Header("Scan & Pre-Move Telegraph")]
        [Range(0f, 1f)] public float ScanTelegraphChance;
        public float ScanGlanceDuration;
        public float PreSwapTelegraphDelay;

        public static BotPacingConfig Default => new BotPacingConfig
        {
            RoutineMinDelay = 0.90f,
            RoutineMaxDelay = 2.20f,
            PostCascadeExtraMin = 1.00f,
            PostCascadeExtraMax = 1.80f,
            BoosterHesitationMin = 0.80f,
            BoosterHesitationMax = 1.40f,
            DistractedChance = 0.09f,
            DistractedMinDelay = 3.20f,
            DistractedMaxDelay = 5.20f,
            TurnStartExtraMin = 0.45f,
            TurnStartExtraMax = 0.80f,
            LowTimerThresholdSeconds = 8.0f,
            UrgentMinDelay = 0.40f,
            UrgentMaxDelay = 0.90f,
            ScanTelegraphChance = 0.08f,
            ScanGlanceDuration = 0.28f,
            PreSwapTelegraphDelay = 0.20f
        };
    }

    /// <summary>
    /// Drives Player 2 (by default) using the headless Core/ BotEvaluator with realistic human pacing:
    /// context-scaled think time, post-cascade re-reads, booster hesitation, occasional distracted stalls,
    /// low-timer urgency, and subtle runner-up scan telegraphs.
    /// Zero gameplay authority: submits moves strictly through BoardView.TrySubmitSwap / TrySubmitBooster.
    /// </summary>
    public sealed class BotController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BoardView _boardView;

        [Header("Bot Assignment")]
        [SerializeField] private bool _botEnabled = true;
        [SerializeField] private int _botPlayerIndex = 1;

        [Header("Difficulty & ELO (Trophy-Ready)")]
        [Tooltip("Future ELO / trophy count mapped to bot skill (0 = beginner, 650 = balanced competitive, 2200+ = sharp).")]
        [SerializeField] private int _trophyRating = 650;
        [SerializeField] private bool _adaptiveSkillMatching = true;

        [Header("Human Tempo & Attention")]
        [SerializeField] private BotPacingConfig _pacing = BotPacingConfig.Default;

        private System.Random _botRng = new System.Random(1337);
        private Coroutine _thinkCoroutine;
        private TileView _telegraphedTile;
        private int _lastObservedActivePlayer = -1;

        // Per-turn memory passed into BotEvaluator for turn drift, tunnel vision, and booster holding.
        private int _movesTakenThisTurn;
        private int _boosterHeldMoves;
        private bool _hasLastAction;
        private int _lastActionX;
        private int _lastActionY;
        private bool _usedScanTelegraphThisTurn;

        public bool IsBotEnabled => _botEnabled;
        public int BotPlayerIndex => _botPlayerIndex;
        public int TrophyRating => _trophyRating;
        public BotPacingConfig Pacing => _pacing;

        public bool IsControllingPlayer(int playerIndex)
        {
            return _botEnabled && playerIndex == _botPlayerIndex;
        }

        public void SetTrophyRating(int trophies)
        {
            _trophyRating = Mathf.Max(0, trophies);
        }

        public void SetBotEnabled(bool enabled)
        {
            _botEnabled = enabled;
            if (!_botEnabled)
            {
                CancelPendingThink();
            }
        }

        private void Awake()
        {
            if (_boardView == null)
            {
                _boardView = GetComponent<BoardView>();
                if (_boardView == null)
                {
                    _boardView = FindAnyObjectByType<BoardView>();
                }
            }

            // Guard against zero-initialized struct values if an older scene serialized BotController before BotPacingConfig existed.
            if (_pacing.RoutineMaxDelay <= 0.01f)
            {
                _pacing = BotPacingConfig.Default;
            }
        }

        private void OnEnable()
        {
            if (_boardView != null)
            {
                _boardView.OnBoardInitialized += HandleBoardInitialized;
                _boardView.OnReturnToMenuRequested += HandleReturnToMenu;
            }
        }

        private void Update()
        {
            if (!_botEnabled
                || _boardView == null
                || _boardView.BoardState == null
                || !_boardView.IsMatchActive
                || _boardView.BoardState.Turn.IsMatchOver)
            {
                CancelPendingThink();
                return;
            }

            int activePlayer = _boardView.BoardState.Turn.ActivePlayerIndex;
            bool justSwitchedToBot = activePlayer == _botPlayerIndex && _lastObservedActivePlayer != _botPlayerIndex;
            _lastObservedActivePlayer = activePlayer;

            if (activePlayer != _botPlayerIndex)
            {
                ResetTurnMemory();
                CancelPendingThink();
                return;
            }

            if (justSwitchedToBot)
            {
                ResetTurnMemory();
            }

            // Wait for any ongoing swap/cascade/booster animations to finish before thinking.
            if (_boardView.IsAnimating)
            {
                return;
            }

            if (_thinkCoroutine == null)
            {
                _thinkCoroutine = StartCoroutine(ThinkAndAct(justSwitchedToBot));
            }
        }

        private IEnumerator ThinkAndAct(bool isFirstMoveOfTurn)
        {
            if (!IsStillBotTurnReady())
            {
                _thinkCoroutine = null;
                yield break;
            }

            // Compute decision up front (deterministically via _botRng) so pacing & scan telegraph reflect context.
            BotSkillProfile profile = BotSkillProfile.FromTrophies(_trophyRating, _adaptiveSkillMatching);
            var turnContext = new BotTurnContext(
                _movesTakenThisTurn,
                _boosterHeldMoves,
                _hasLastAction,
                _lastActionX,
                _lastActionY);

            BotDecision decision = BotEvaluator.ChooseAction(
                _boardView.BoardState,
                _botPlayerIndex,
                profile,
                turnContext,
                _botRng);

            if (decision.ActionType == BotActionType.None)
            {
                _thinkCoroutine = null;
                yield break;
            }

            bool isLowTimer = _boardView.TurnTimeRemaining <= _pacing.LowTimerThresholdSeconds;
            float thinkDelay = ComputeContextThinkDelay(decision, isFirstMoveOfTurn, isLowTimer);

            // Split think pause: rare scan telegraph across the real #2 close-scoring candidate (within ~15%).
            // Skipped on low-timer urgency (<= 8s), obvious snaps / massive special combos, or if already used this turn.
            bool doScanGlance = !isLowTimer
                && !decision.IsObviousSnap
                && !_usedScanTelegraphThisTurn
                && decision.HasScanCandidate
                && thinkDelay >= (_pacing.ScanGlanceDuration + 0.35f)
                && _botRng.NextDouble() < _pacing.ScanTelegraphChance;

            if (doScanGlance)
            {
                _usedScanTelegraphThisTurn = true;
                float firstHalf = thinkDelay * 0.55f;
                float remaining = Mathf.Max(0.12f, thinkDelay - firstHalf - _pacing.ScanGlanceDuration);

                yield return new WaitForSeconds(firstHalf);
                if (!IsStillBotTurnReady())
                {
                    _thinkCoroutine = null;
                    yield break;
                }

                HighlightTile(decision.ScanX, decision.ScanY);
                yield return new WaitForSeconds(_pacing.ScanGlanceDuration);
                ClearHighlightedTile();

                yield return new WaitForSeconds(remaining);
            }
            else
            {
                yield return new WaitForSeconds(thinkDelay);
            }

            if (!IsStillBotTurnReady())
            {
                _thinkCoroutine = null;
                yield break;
            }

            if (decision.ActionType == BotActionType.Swap)
            {
                HighlightTile(decision.X1, decision.Y1);
                yield return new WaitForSeconds(_pacing.PreSwapTelegraphDelay);
                ClearHighlightedTile();

                if (IsStillBotTurnReady())
                {
                    _movesTakenThisTurn++;
                    _boosterHeldMoves = decision.HeldReadyBooster ? _boosterHeldMoves + 1 : 0;
                    _hasLastAction = true;
                    _lastActionX = decision.X2;
                    _lastActionY = decision.Y2;

                    _boardView.TrySubmitSwap(decision.X1, decision.Y1, decision.X2, decision.Y2);
                }
            }
            else if (decision.ActionType == BotActionType.FireBooster)
            {
                HighlightTile(decision.Booster.Col, decision.Booster.Row);
                yield return new WaitForSeconds(_pacing.PreSwapTelegraphDelay);
                ClearHighlightedTile();

                if (IsStillBotTurnReady())
                {
                    _movesTakenThisTurn++;
                    _boosterHeldMoves = 0;
                    _hasLastAction = true;
                    _lastActionX = decision.Booster.Col;
                    _lastActionY = decision.Booster.Row;

                    _boardView.TrySubmitBooster(decision.Booster);
                }
            }

            _thinkCoroutine = null;
        }

        private float ComputeContextThinkDelay(BotDecision decision, bool isFirstMoveOfTurn, bool isLowTimer)
        {
            // Low-timer urgency overrides normal delays for fast instinctive swaps.
            if (isLowTimer)
            {
                return RollRange(_pacing.UrgentMinDelay, _pacing.UrgentMaxDelay);
            }

            float delay;
            bool isDistracted = _botRng.NextDouble() < _pacing.DistractedChance;
            if (isDistracted)
            {
                delay = RollRange(_pacing.DistractedMinDelay, _pacing.DistractedMaxDelay);
            }
            else
            {
                delay = RollRange(_pacing.RoutineMinDelay, _pacing.RoutineMaxDelay);

                // Post-cascade / big special combo re-read pause.
                if (_boardView.LastMoveCascadeDepth >= 2 || _boardView.LastMoveHadSpecialCombo)
                {
                    delay += RollRange(_pacing.PostCascadeExtraMin, _pacing.PostCascadeExtraMax);
                }

                // Booster charged / targeting hesitation (firing OR actively debating holding a ready booster).
                if (decision.ActionType == BotActionType.FireBooster || decision.HeldReadyBooster)
                {
                    delay += RollRange(_pacing.BoosterHesitationMin, _pacing.BoosterHesitationMax);
                }
            }

            if (isFirstMoveOfTurn)
            {
                delay += RollRange(_pacing.TurnStartExtraMin, _pacing.TurnStartExtraMax);
            }

            // Hard safety cap so even stacked pauses + distracted stalls never feel frozen or cause accidental timeouts.
            float maxSafeDelay = Mathf.Min(_pacing.DistractedMaxDelay + 0.6f, Mathf.Max(0.6f, _boardView.TurnTimeRemaining - 1.5f));
            return Mathf.Clamp(delay, 0.35f, maxSafeDelay);
        }

        private bool IsStillBotTurnReady()
        {
            return _botEnabled
                && _boardView != null
                && _boardView.BoardState != null
                && _boardView.IsMatchActive
                && !_boardView.IsAnimating
                && !_boardView.BoardState.Turn.IsMatchOver
                && _boardView.BoardState.Turn.ActivePlayerIndex == _botPlayerIndex;
        }

        private void ResetTurnMemory()
        {
            _movesTakenThisTurn = 0;
            _boosterHeldMoves = 0;
            _hasLastAction = false;
            _usedScanTelegraphThisTurn = false;
        }

        private void HandleBoardInitialized(BoardState boardState)
        {
            CancelPendingThink();
            ResetTurnMemory();
            _lastObservedActivePlayer = -1;
            int seed = boardState != null ? (boardState.Seed ^ 0x5B07A1) : 1337;
            _botRng = new System.Random(seed);
        }

        private void HandleReturnToMenu()
        {
            CancelPendingThink();
            ResetTurnMemory();
            _lastObservedActivePlayer = -1;
        }

        private void HighlightTile(int x, int y)
        {
            ClearHighlightedTile();
            if (_boardView == null)
            {
                return;
            }

            _telegraphedTile = _boardView.GetTileViewAt(x, y);
            if (_telegraphedTile != null)
            {
                _telegraphedTile.SetSelected(true);
            }
        }

        private void ClearHighlightedTile()
        {
            if (_telegraphedTile != null)
            {
                _telegraphedTile.SetSelected(false);
                _telegraphedTile = null;
            }
        }

        private void CancelPendingThink()
        {
            if (_thinkCoroutine != null)
            {
                StopCoroutine(_thinkCoroutine);
                _thinkCoroutine = null;
            }

            ClearHighlightedTile();
        }

        private float RollRange(float min, float max)
        {
            if (max <= min) return min;
            return min + ((max - min) * (float)_botRng.NextDouble());
        }

        private void OnDisable()
        {
            if (_boardView != null)
            {
                _boardView.OnBoardInitialized -= HandleBoardInitialized;
                _boardView.OnReturnToMenuRequested -= HandleReturnToMenu;
            }

            CancelPendingThink();
        }

        private void OnDestroy()
        {
            CancelPendingThink();
        }
    }
}
