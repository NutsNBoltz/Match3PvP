using System.Collections;
using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Drives Player 2 (by default) using the headless Core/ BotEvaluator with human-like pacing.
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

        [Header("Human-Like Timing")]
        [SerializeField] private float _turnStartExtraDelay = 0.45f;
        [SerializeField] private float _minThinkDelay = 0.65f;
        [SerializeField] private float _maxThinkDelay = 1.20f;
        [SerializeField] private float _preSwapTelegraphDelay = 0.20f;

        private System.Random _botRng = new System.Random(1337);
        private Coroutine _thinkCoroutine;
        private TileView _telegraphedTile;
        private int _lastObservedActivePlayer = -1;

        public bool IsBotEnabled => _botEnabled;
        public int BotPlayerIndex => _botPlayerIndex;
        public int TrophyRating => _trophyRating;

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
                CancelPendingThink();
                return;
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
            // Natural human thinking pause (slightly longer on first move of turn so P1 sees the turn banner).
            float delay = LerpFloat(_minThinkDelay, _maxThinkDelay, (float)_botRng.NextDouble());
            if (isFirstMoveOfTurn)
            {
                delay += _turnStartExtraDelay;
            }

            yield return new WaitForSeconds(delay);

            // Re-validate state after waiting (match may have ended, timed out, or returned to menu).
            if (!_botEnabled
                || _boardView == null
                || _boardView.BoardState == null
                || !_boardView.IsMatchActive
                || _boardView.IsAnimating
                || _boardView.BoardState.Turn.IsMatchOver
                || _boardView.BoardState.Turn.ActivePlayerIndex != _botPlayerIndex)
            {
                _thinkCoroutine = null;
                yield break;
            }

            BotSkillProfile profile = BotSkillProfile.FromTrophies(_trophyRating, _adaptiveSkillMatching);
            BotDecision decision = BotEvaluator.ChooseAction(
                _boardView.BoardState,
                _botPlayerIndex,
                profile,
                _botRng);

            if (decision.ActionType == BotActionType.Swap)
            {
                // Brief tactile selection ring telegraph so the player sees the bot pick its tile.
                HighlightTile(decision.X1, decision.Y1);
                yield return new WaitForSeconds(_preSwapTelegraphDelay);
                ClearHighlightedTile();

                if (_boardView != null
                    && _boardView.IsMatchActive
                    && !_boardView.IsAnimating
                    && _boardView.BoardState != null
                    && _boardView.BoardState.Turn.ActivePlayerIndex == _botPlayerIndex)
                {
                    _boardView.TrySubmitSwap(decision.X1, decision.Y1, decision.X2, decision.Y2);
                }
            }
            else if (decision.ActionType == BotActionType.FireBooster)
            {
                // Brief target highlight on the booster center cell before detonating.
                HighlightTile(decision.Booster.Col, decision.Booster.Row);
                yield return new WaitForSeconds(_preSwapTelegraphDelay);
                ClearHighlightedTile();

                if (_boardView != null
                    && _boardView.IsMatchActive
                    && !_boardView.IsAnimating
                    && _boardView.BoardState != null
                    && _boardView.BoardState.Turn.ActivePlayerIndex == _botPlayerIndex)
                {
                    _boardView.TrySubmitBooster(decision.Booster);
                }
            }

            _thinkCoroutine = null;
        }

        private void HandleBoardInitialized(BoardState boardState)
        {
            CancelPendingThink();
            _lastObservedActivePlayer = -1;
            int seed = boardState != null ? (boardState.Seed ^ 0x5B07A1) : 1337;
            _botRng = new System.Random(seed);
        }

        private void HandleReturnToMenu()
        {
            CancelPendingThink();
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

        private static float LerpFloat(float min, float max, float t)
        {
            return min + ((max - min) * Mathf.Clamp01(t));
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
