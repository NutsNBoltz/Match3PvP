using System;
using Match3PvP.Core;
using Match3PvP.View;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Match3PvP.UI
{
    /// <summary>
    /// Read-only upper-area Timber Camp HUD displaying Player 1 / Player 2 silhouette cards,
    /// scores (1 token = 1 pt), active turn indicator, and 5 brass move pips.
    /// Zero gameplay authority; projects state strictly from Core/ snapshots and TurnChangedEvent.
    /// </summary>
    public sealed class MatchHudView : MonoBehaviour
    {
        private static readonly Color InactiveBorderColor = new Color32(0x36, 0x42, 0x47, 0xFF);
        private static readonly Color P1Color = new Color32(0x4E, 0xA3, 0xE8, 0xFF); // River Blue
        private static readonly Color P2Color = new Color32(0xD9, 0x4B, 0x4B, 0xFF); // Signal Red
        private static readonly Color InkDarkColor = new Color32(0x1F, 0x28, 0x2B, 0xFF);
        private static readonly Color SubtleInkColor = new Color32(0x4A, 0x42, 0x3A, 0xFF);
        private static readonly Color SpentPipColor = new Color32(0x23, 0x1B, 0x16, 0xFF);
        private static readonly Color PipSocketRimColor = new Color32(0x8C, 0x6A, 0x38, 0xFF);
        private static readonly Color WarmFlashColor = new Color32(0xFF, 0xF7, 0xE6, 0xFF);
        private static readonly Color BannerBgColor = new Color32(0x1A, 0x14, 0x10, 0xD8);
        private static readonly Color TimerWarningColor = new Color32(0xD9, 0x4B, 0x4B, 0xFF);
        private static readonly Color TimerTrackColor = new Color32(0x2D, 0x24, 0x1E, 0xFF);
        private static readonly Color OverlayScrimColor = new Color32(0x11, 0x16, 0x18, 0xCC);

        [Header("References")]
        [SerializeField] private BoardView _boardView;
        [SerializeField] private GeometricBackgroundView _geometricBackground;
        [SerializeField] private Sprite _cardSprite;
        [SerializeField] private Sprite _silhouetteSprite;
        [SerializeField] private Sprite _pipSprite;
        [SerializeField] private Sprite _extraMoveStickerP1;
        [SerializeField] private Sprite _extraMoveStickerP2;
        [SerializeField] private Sprite _turnStickerP1;
        [SerializeField] private Sprite _turnStickerP2;

        [Header("Player Labels")]
        [SerializeField] private string _player1Name = "Player 1";
        [SerializeField] private string _player2Name = "Player 2";

        [Header("Layout")]
        [SerializeField] private float _portraitTargetAspect = 9f / 16.5f;

        private RectTransform _safePortraitRoot;
        private CanvasGroup _p1Group;
        private CanvasGroup _p2Group;
        private Image _p1Border;
        private Image _p2Border;
        private Text _p1ScoreText;
        private Text _p2ScoreText;
        private Text _turnLabelText;
        private Image[] _movePips;
        private Image[] _movePipRings;
        private RectTransform _timerFillRect;
        private Image _timerFillImage;
        private Text _timerValueText;

        private RectTransform _stickerRect;
        private CanvasGroup _stickerGroup;
        private Image _stickerImage;
        private Sequence _stickerSequence;

        private GameObject _winnerOverlayRoot;
        private CanvasGroup _winnerOverlayGroup;
        private RectTransform _winnerBannerRect;
        private Image _winnerBannerFill;
        private Text _winnerHeadlineText;
        private Text _winnerSublineText;
        private RectTransform _endP1CardRect;
        private RectTransform _endP2CardRect;
        private Image _endP1Border;
        private Image _endP2Border;
        private GameObject _endP1WinnerTag;
        private GameObject _endP2WinnerTag;
        private Text _endP1ScoreText;
        private Text _endP2ScoreText;
        private RectTransform _scoreBarP1FillRect;
        private Text _scoreMarginText;
        private RectTransform _endButtonsRect;

        private AnimationQueue _animationQueue;
        private int _lastP1Score = -1;
        private int _lastP2Score = -1;
        private int _activePlayerIndex = -1;
        private int _displayedMovesRemaining = BoardConstants.MovesPerTurn;
        private float _turnTimeRemaining = BoardConstants.TurnDurationSeconds;
        private bool _isMatchOver;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;

        private Tween _p1ScoreTween;
        private Tween _p2ScoreTween;
        private Sequence _endScreenSequence;
        private Sequence _pipFlickerSequence;
        private bool _showBonusMoveTagNextUpdate;

        private void Awake()
        {
            if (_boardView == null)
            {
                _boardView = FindAnyObjectByType<BoardView>();
            }

            if (_geometricBackground == null)
            {
                _geometricBackground = FindAnyObjectByType<GeometricBackgroundView>();
            }

            BuildHudCanvas();
            ApplySafePortraitBounds();
        }

        private void OnEnable()
        {
            if (_boardView != null)
            {
                _boardView.OnBoardInitialized += HandleBoardInitialized;
                _animationQueue = _boardView.AnimationQueue;
                if (_animationQueue != null)
                {
                    _animationQueue.OnValidMoveStarted += HandleValidMoveStarted;
                    _animationQueue.OnExtraMoveTriggered += HandleExtraMoveTriggered;
                    _animationQueue.OnPointsScored += HandlePointsScored;
                    _animationQueue.OnTurnChanged += HandleTurnChanged;
                    _animationQueue.OnBonusMoveGranted += HandleBonusMoveGranted;
                    _animationQueue.OnMatchEnded += HandleMatchEnded;
                }
            }
        }

        private void Start()
        {
            EnsureEventSystem();

            if (_boardView != null)
            {
                if (_animationQueue == null)
                {
                    _animationQueue = _boardView.AnimationQueue;
                    if (_animationQueue != null)
                    {
                        _animationQueue.OnValidMoveStarted += HandleValidMoveStarted;
                        _animationQueue.OnExtraMoveTriggered += HandleExtraMoveTriggered;
                        _animationQueue.OnPointsScored += HandlePointsScored;
                        _animationQueue.OnTurnChanged += HandleTurnChanged;
                        _animationQueue.OnBonusMoveGranted += HandleBonusMoveGranted;
                        _animationQueue.OnMatchEnded += HandleMatchEnded;
                    }
                }

                if (_boardView.BoardState != null)
                {
                    SyncFromTurnState(_boardView.BoardState.Turn, animate: false);
                }
            }
        }

        private void Update()
        {
            if (_isMatchOver || _boardView == null || _boardView.BoardState == null || !_boardView.IsMatchActive)
            {
                return;
            }

            // Only tick when the player is ready to move; pause while pieces swap, clear, fall, or cascade.
            if (_boardView.IsAnimating)
            {
                return;
            }

            _turnTimeRemaining = Mathf.Max(0f, _turnTimeRemaining - Time.deltaTime);
            _boardView.SetTurnTimeRemaining(_turnTimeRemaining);
            UpdateTimerBarVisuals();

            if (_turnTimeRemaining <= 0f)
            {
                _boardView.TriggerTurnTimeout();
            }
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastScreenW
                || Screen.height != _lastScreenH
                || Screen.safeArea != _lastSafeArea)
            {
                ApplySafePortraitBounds();
            }
        }

        private void HandleBoardInitialized(BoardState boardState)
        {
            HideWinnerOverlay();
            HideSticker();
            _lastP1Score = -1;
            _lastP2Score = -1;
            _activePlayerIndex = -1;
            _isMatchOver = false;
            _turnTimeRemaining = BoardConstants.TurnDurationSeconds;

            if (boardState != null)
            {
                SyncFromTurnState(boardState.Turn, animate: false);
            }

            UpdateTimerBarVisuals();
        }

        private void HandleValidMoveStarted()
        {
            if (_displayedMovesRemaining <= 0 || _movePips == null)
            {
                return;
            }

            _displayedMovesRemaining--;
            int spentIndex = Mathf.Clamp(_displayedMovesRemaining, 0, _movePips.Length - 1);
            Image spentPip = _movePips[spentIndex];
            if (spentPip != null)
            {
                spentPip.color = SpentPipColor;
                Tween.Scale(spentPip.rectTransform, new Vector3(0.45f, 0.45f, 1f), duration: 0.11f, ease: Ease.InBack);
            }
        }

        private void HandleExtraMoveTriggered()
        {
            // Fires IMMEDIATELY on the first SpecialForgedEvent of the move (zero waiting for cascades to finish!).
            _showBonusMoveTagNextUpdate = true;

            if (_displayedMovesRemaining < BoardConstants.MovesPerTurn)
            {
                _displayedMovesRemaining++;
                int pipIndex = Mathf.Clamp(_displayedMovesRemaining - 1, 0, (_movePips != null ? _movePips.Length - 1 : 0));
                if (_movePips != null && pipIndex < _movePips.Length && _movePips[pipIndex] != null)
                {
                    Image pulseRing = (_movePipRings != null && pipIndex < _movePipRings.Length) ? _movePipRings[pipIndex] : null;
                    FlickerPipBackIn(_movePips[pipIndex], pulseRing);
                }
            }

            PlayExtraMoveSticker();
        }

        private void HandlePointsScored(int pointsDelta)
        {
            if (pointsDelta <= 0 || _isMatchOver)
            {
                return;
            }

            if (_activePlayerIndex == 1)
            {
                _lastP2Score = Mathf.Max(0, _lastP2Score) + pointsDelta;
                if (_p2ScoreText != null)
                {
                    _p2ScoreText.text = _lastP2Score.ToString();
                    PunchTransform(_p2ScoreText.rectTransform, ref _p2ScoreTween);
                }
            }
            else
            {
                _lastP1Score = Mathf.Max(0, _lastP1Score) + pointsDelta;
                if (_p1ScoreText != null)
                {
                    _p1ScoreText.text = _lastP1Score.ToString();
                    PunchTransform(_p1ScoreText.rectTransform, ref _p1ScoreTween);
                }
            }
        }

        private void HandleTurnChanged(TurnChangedEvent e)
        {
            UpdateHud(e.ActivePlayerIndex, e.MovesRemaining, e.P1Score, e.P2Score, e.CurrentRound, e.TotalRounds, animate: true);
        }

        private void HandleBonusMoveGranted(BonusMoveGrantedEvent e)
        {
            _showBonusMoveTagNextUpdate = true;
        }

        private void HandleMatchEnded(MatchEndedEvent e)
        {
            _isMatchOver = true;
            TrophyChangeResult trophyResult = PlayerProfileStore.RecordMatchOutcome(e.WinnerPlayerIndex, humanPlayerIndex: 0);
            ShowWinnerOverlay(e.WinnerPlayerIndex, e.P1Score, e.P2Score, trophyResult);
        }

        private void SyncFromTurnState(TurnState turn, bool animate)
        {
            UpdateHud(
                turn.ActivePlayerIndex,
                turn.MovesRemaining,
                turn.P1Score,
                turn.P2Score,
                turn.CurrentRound,
                turn.TotalRounds,
                animate);
        }

        private void UpdateHud(
            int activePlayerIndex,
            int movesRemaining,
            int p1Score,
            int p2Score,
            int currentRound,
            int totalRounds,
            bool animate)
        {
            bool playerSwitched = _activePlayerIndex >= 0 && _activePlayerIndex != activePlayerIndex;
            _activePlayerIndex = activePlayerIndex;
            _displayedMovesRemaining = movesRemaining;

            bool p1Active = activePlayerIndex == 0;
            Color activePlayerColor = GetActivePlayerColor();

            if (playerSwitched || !animate)
            {
                _turnTimeRemaining = BoardConstants.TurnDurationSeconds;
                if (_boardView != null) _boardView.SetTurnTimeRemaining(_turnTimeRemaining);
                UpdateTimerBarVisuals();
            }

            if (playerSwitched && animate && !_isMatchOver)
            {
                Sprite turnSprite = p1Active ? _turnStickerP1 : _turnStickerP2;
                PlaySticker(turnSprite, width: 640f, height: 200f, holdDuration: 0.44f);
            }

            if (_p1Border != null)
            {
                _p1Border.color = p1Active ? P1Color : InactiveBorderColor;
            }

            if (_p2Border != null)
            {
                _p2Border.color = !p1Active ? P2Color : InactiveBorderColor;
            }

            if (_p1Group != null) _p1Group.alpha = p1Active ? 1f : 0.78f;
            if (_p2Group != null) _p2Group.alpha = !p1Active ? 1f : 0.78f;

            if (_p1ScoreText != null)
            {
                _p1ScoreText.text = p1Score.ToString();
                if (animate && _lastP1Score >= 0 && p1Score != _lastP1Score)
                {
                    PunchTransform(_p1ScoreText.rectTransform, ref _p1ScoreTween);
                }
            }

            if (_p2ScoreText != null)
            {
                _p2ScoreText.text = p2Score.ToString();
                if (animate && _lastP2Score >= 0 && p2Score != _lastP2Score)
                {
                    PunchTransform(_p2ScoreText.rectTransform, ref _p2ScoreTween);
                }
            }

            _lastP1Score = p1Score;
            _lastP2Score = p2Score;

            if (_turnLabelText != null)
            {
                string activeName = p1Active ? _player1Name : _player2Name;
                string suffix = _showBonusMoveTagNextUpdate ? "  •  +1 MOVE!" : string.Empty;
                _turnLabelText.color = _showBonusMoveTagNextUpdate
                    ? TimberCampPalette.AmberGold
                    : TimberCampPalette.ParchmentCard;
                _turnLabelText.text = $"ROUND {currentRound} / {totalRounds}  •  {activeName.ToUpperInvariant()}{suffix}";
                _showBonusMoveTagNextUpdate = false;
            }

            if (_movePips != null)
            {
                for (int i = 0; i < _movePips.Length; i++)
                {
                    if (_movePips[i] == null) continue;
                    bool lit = i < movesRemaining;
                    if (_pipFlickerSequence.isAlive && i == movesRemaining - 1 && lit)
                    {
                        continue;
                    }

                    _movePips[i].color = lit ? activePlayerColor : SpentPipColor;
                    if (playerSwitched && lit && animate)
                    {
                        _movePips[i].rectTransform.localScale = new Vector3(0.45f, 0.45f, 1f);
                        Tween.Scale(_movePips[i].rectTransform, Vector3.one, duration: 0.16f, ease: Ease.OutBack, startDelay: i * 0.03f);
                    }
                    else
                    {
                        _movePips[i].rectTransform.localScale = lit ? Vector3.one : new Vector3(0.45f, 0.45f, 1f);
                    }
                }
            }
        }

        private Color GetActivePlayerColor()
        {
            return _activePlayerIndex == 1 ? P2Color : P1Color;
        }

        private void FlickerPipBackIn(Image pip, Image pulseRing)
        {
            if (pip == null)
            {
                return;
            }

            if (_pipFlickerSequence.isAlive)
            {
                _pipFlickerSequence.Stop();
            }

            Color playerColor = GetActivePlayerColor();
            pip.rectTransform.localScale = new Vector3(0.45f, 0.45f, 1f);
            Sequence seq = Sequence.Create()
                .Chain(Tween.Color(pip, WarmFlashColor, 0.055f))
                .Group(Tween.Scale(pip.rectTransform, new Vector3(1.55f, 1.55f, 1f), 0.11f, Ease.OutQuad))
                .Chain(Tween.Color(pip, SpentPipColor, 0.045f))
                .Chain(Tween.Color(pip, WarmFlashColor, 0.055f))
                .Chain(Tween.Color(pip, playerColor, 0.09f))
                .Group(Tween.Scale(pip.rectTransform, Vector3.one, 0.16f, Ease.OutBack));

            if (pulseRing != null)
            {
                pulseRing.gameObject.SetActive(true);
                pulseRing.rectTransform.localScale = new Vector3(0.8f, 0.8f, 1f);
                pulseRing.color = new Color(WarmFlashColor.r, WarmFlashColor.g, WarmFlashColor.b, 0.95f);

                seq.Group(Tween.Scale(pulseRing.rectTransform, new Vector3(2.35f, 2.35f, 1f), 0.34f, Ease.OutQuad))
                    .Group(Tween.Color(pulseRing, new Color(playerColor.r, playerColor.g, playerColor.b, 0f), 0.34f, Ease.InQuad));
            }

            _pipFlickerSequence = seq;
        }

        private void PlayExtraMoveSticker()
        {
            Sprite extraSprite = _activePlayerIndex == 1 ? _extraMoveStickerP2 : _extraMoveStickerP1;
            PlaySticker(extraSprite, width: 600f, height: 188f, holdDuration: 0.36f);
        }

        private void PlaySticker(Sprite stickerSprite, float width, float height, float holdDuration)
        {
            if (_stickerRect == null || _stickerGroup == null || _stickerImage == null || stickerSprite == null)
            {
                return;
            }

            if (_stickerSequence.isAlive)
            {
                _stickerSequence.Stop();
            }

            _stickerImage.sprite = stickerSprite;
            _stickerRect.sizeDelta = new Vector2(width, height);
            _stickerRect.gameObject.SetActive(true);
            _stickerRect.anchoredPosition = new Vector2(0f, -20f);
            _stickerRect.localScale = new Vector3(0.24f, 0.24f, 1f);
            _stickerRect.localRotation = Quaternion.Euler(0f, 0f, -7f);
            _stickerGroup.alpha = 0f;

            // Compact, snappy arcade sticker slap with squash/stretch settle
            _stickerSequence = Sequence.Create()
                .Group(Tween.Alpha(_stickerGroup, 1f, 0.09f, Ease.OutQuad))
                .Group(Tween.UIAnchoredPositionY(_stickerRect, 10f, 0.16f, Ease.OutBack))
                .Group(Tween.Scale(_stickerRect, new Vector3(1.18f, 1.12f, 1f), 0.15f, Ease.OutBack))
                .Group(Tween.LocalRotation(_stickerRect, Quaternion.Euler(0f, 0f, 3f), 0.15f, Ease.OutQuad))
                .Chain(Tween.Scale(_stickerRect, new Vector3(0.96f, 1.03f, 1f), 0.07f, Ease.InOutQuad))
                .Group(Tween.LocalRotation(_stickerRect, Quaternion.Euler(0f, 0f, -1f), 0.07f, Ease.InOutQuad))
                .Chain(Tween.Scale(_stickerRect, Vector3.one, 0.08f, Ease.OutQuad))
                .Group(Tween.LocalRotation(_stickerRect, Quaternion.identity, 0.08f, Ease.OutQuad))
                .ChainDelay(holdDuration)
                .Chain(Tween.UIAnchoredPositionY(_stickerRect, 48f, 0.22f, Ease.InQuad))
                .Group(Tween.Scale(_stickerRect, new Vector3(1.08f, 0.94f, 1f), 0.22f, Ease.InQuad))
                .Group(Tween.Alpha(_stickerGroup, 0f, 0.20f, Ease.InQuad))
                .OnComplete(this, hud => hud.HideSticker());
        }

        private void HideSticker()
        {
            if (_stickerRect != null)
            {
                _stickerRect.gameObject.SetActive(false);
            }
        }

        private void UpdateTimerBarVisuals()
        {
            float ratio = Mathf.Clamp01(_turnTimeRemaining / BoardConstants.TurnDurationSeconds);
            bool isLow = _turnTimeRemaining <= 5f && _turnTimeRemaining > 0f;
            Color playerColor = GetActivePlayerColor();

            if (_timerFillRect != null)
            {
                _timerFillRect.anchorMax = new Vector2(ratio, 1f);
            }

            if (_timerFillImage != null)
            {
                if (isLow)
                {
                    // Distinct crisp flicker between active player's color and bright warm ivory when <= 5s remain.
                    float flicker = Mathf.PingPong(Time.unscaledTime * 8f, 1f);
                    _timerFillImage.color = Color.Lerp(playerColor, WarmFlashColor, flicker * 0.85f);
                }
                else
                {
                    _timerFillImage.color = playerColor;
                }
            }

            if (_timerValueText != null)
            {
                int seconds = Mathf.CeilToInt(_turnTimeRemaining);
                _timerValueText.text = $"{seconds}s";
                if (isLow)
                {
                    float flicker = Mathf.PingPong(Time.unscaledTime * 8f, 1f);
                    _timerValueText.color = Color.Lerp(TimerWarningColor, WarmFlashColor, flicker * 0.75f);
                }
                else
                {
                    _timerValueText.color = TimberCampPalette.ParchmentCard;
                }
            }
        }

        private void ShowWinnerOverlay(int winnerPlayerIndex, int p1Score, int p2Score, TrophyChangeResult trophyResult)
        {
            if (_winnerOverlayRoot == null)
            {
                return;
            }

            bool p1Won = winnerPlayerIndex == 0;
            bool p2Won = winnerPlayerIndex == 1;

            if (_winnerHeadlineText != null)
            {
                if (p1Won)
                {
                    _winnerHeadlineText.text = $"{_player1Name.ToUpperInvariant()} WINS!";
                }
                else if (p2Won)
                {
                    _winnerHeadlineText.text = $"{_player2Name.ToUpperInvariant()} WINS!";
                }
                else
                {
                    _winnerHeadlineText.text = "DRAW!";
                }
            }

            if (_winnerBannerFill != null)
            {
                _winnerBannerFill.color = p1Won ? P1Color : (p2Won ? P2Color : TimberCampPalette.MutedBrass);
            }

            if (_winnerSublineText != null)
            {
                string sign = trophyResult.Delta >= 0 ? "+" : "";
                _winnerSublineText.color = trophyResult.Delta > 0
                    ? TimberCampPalette.AmberGold
                    : (trophyResult.Delta < 0 ? P2Color : TimberCampPalette.ParchmentCard);
                _winnerSublineText.text = $"{sign}{trophyResult.Delta} TROPHIES   •   TOTAL: {trophyResult.NewTrophies}";
            }

            if (_endP1ScoreText != null) _endP1ScoreText.text = p1Score.ToString();
            if (_endP2ScoreText != null) _endP2ScoreText.text = p2Score.ToString();

            if (_endP1Border != null) _endP1Border.color = p1Won ? TimberCampPalette.AmberGold : InactiveBorderColor;
            if (_endP2Border != null) _endP2Border.color = p2Won ? TimberCampPalette.AmberGold : InactiveBorderColor;

            if (_endP1WinnerTag != null) _endP1WinnerTag.SetActive(p1Won);
            if (_endP2WinnerTag != null) _endP2WinnerTag.SetActive(p2Won);

            int totalPts = Mathf.Max(1, p1Score + p2Score);
            float p1Ratio = p1Score == p2Score ? 0.5f : Mathf.Clamp((float)p1Score / totalPts, 0.12f, 0.88f);
            if (_scoreBarP1FillRect != null)
            {
                _scoreBarP1FillRect.anchorMax = new Vector2(p1Ratio, 1f);
            }

            if (_scoreMarginText != null)
            {
                int diff = Mathf.Abs(p1Score - p2Score);
                _scoreMarginText.text = diff == 0
                    ? "DEAD EVEN SCORE"
                    : $"+{diff} PTS VICTORY MARGIN";
            }

            _winnerOverlayRoot.SetActive(true);
            _geometricBackground?.SetDimmed(true);

            if (_endScreenSequence.isAlive) _endScreenSequence.Stop();

            if (_winnerOverlayGroup != null) _winnerOverlayGroup.alpha = 0f;
            if (_winnerBannerRect != null) _winnerBannerRect.localScale = new Vector3(0.65f, 0.65f, 1f);
            if (_endP1CardRect != null) _endP1CardRect.localScale = new Vector3(0.78f, 0.78f, 1f);
            if (_endP2CardRect != null) _endP2CardRect.localScale = new Vector3(0.78f, 0.78f, 1f);
            if (_endButtonsRect != null) _endButtonsRect.localScale = new Vector3(0.84f, 0.84f, 1f);

            Vector3 p1TargetScale = p1Won ? new Vector3(1.04f, 1.04f, 1f) : new Vector3(0.96f, 0.96f, 1f);
            Vector3 p2TargetScale = p2Won ? new Vector3(1.04f, 1.04f, 1f) : new Vector3(0.96f, 0.96f, 1f);

            var seq = Sequence.Create();
            if (_winnerOverlayGroup != null)
            {
                seq.Group(Tween.Alpha(_winnerOverlayGroup, 1f, 0.18f, Ease.OutQuad));
            }
            if (_winnerBannerRect != null)
            {
                seq.Chain(Tween.Scale(_winnerBannerRect, Vector3.one, 0.24f, Ease.OutBack));
            }
            if (_endP1CardRect != null && _endP2CardRect != null)
            {
                seq.Chain(Tween.Scale(_endP1CardRect, p1TargetScale, 0.22f, Ease.OutBack))
                   .Group(Tween.Scale(_endP2CardRect, p2TargetScale, 0.22f, Ease.OutBack));
            }
            if (_endButtonsRect != null)
            {
                seq.Chain(Tween.Scale(_endButtonsRect, Vector3.one, 0.18f, Ease.OutBack));
            }

            _endScreenSequence = seq;
        }

        private void HideWinnerOverlay()
        {
            if (_winnerOverlayRoot != null)
            {
                _winnerOverlayRoot.SetActive(false);
            }

            _geometricBackground?.SetDimmed(false);
        }

        private void HandlePlayAgainClicked()
        {
            HideWinnerOverlay();

            BotController bot = FindAnyObjectByType<BotController>();
            if (bot != null)
            {
                int matchedBotTrophies = PlayerProfileRules.RollMatchedBotTrophies(
                    PlayerProfileStore.Current.Trophies,
                    new System.Random(System.Guid.NewGuid().GetHashCode()));
                bot.SetTrophyRating(matchedBotTrophies);
            }

            if (_boardView != null)
            {
                _boardView.RestartMatch();
            }
        }

        private void HandleMainMenuClicked()
        {
            HideWinnerOverlay();
            if (_boardView != null)
            {
                _boardView.ReturnToStartMenu();
            }
        }

        private static void PunchTransform(RectTransform target, ref Tween handle)
        {
            if (target == null)
            {
                return;
            }

            if (handle.isAlive)
            {
                handle.Stop();
            }

            target.localScale = Vector3.one;
            handle = Tween.PunchScale(target, new Vector3(0.22f, 0.22f, 0f), duration: 0.22f, frequency: 6f);
        }

        private void BuildHudCanvas()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("MatchHudCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Portrait + SafeArea root container
            var safeGo = new GameObject("SafePortraitHudRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            _safePortraitRoot = safeGo.AddComponent<RectTransform>();

            // Upper HUD strip pinned to top of safe area
            var topStripGo = new GameObject("UpperHudArea");
            topStripGo.transform.SetParent(_safePortraitRoot, false);
            var topRect = topStripGo.AddComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -20f);
            topRect.sizeDelta = new Vector2(-48f, 304f);

            // Row 1: Player 1 & Player 2 Cards
            var cardsRowGo = new GameObject("PlayerCardsRow");
            cardsRowGo.transform.SetParent(topRect, false);
            var cardsRect = cardsRowGo.AddComponent<RectTransform>();
            cardsRect.anchorMin = new Vector2(0f, 1f);
            cardsRect.anchorMax = new Vector2(1f, 1f);
            cardsRect.pivot = new Vector2(0.5f, 1f);
            cardsRect.anchoredPosition = Vector2.zero;
            cardsRect.sizeDelta = new Vector2(0f, 152f);

            var hLayout = cardsRowGo.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 24f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            BuildPlayerCard(
                cardsRect,
                "Player1Card",
                _player1Name,
                P1Color,
                font,
                out _p1Group,
                out _p1Border,
                out _p1ScoreText);

            BuildPlayerCard(
                cardsRect,
                "Player2Card",
                _player2Name,
                P2Color,
                font,
                out _p2Group,
                out _p2Border,
                out _p2ScoreText);

            // Row 2: Turn Label + 5 Brass Move Pips
            var turnRowGo = new GameObject("TurnAndPipsRow");
            turnRowGo.transform.SetParent(topRect, false);
            var turnRect = turnRowGo.AddComponent<RectTransform>();
            turnRect.anchorMin = new Vector2(0f, 1f);
            turnRect.anchorMax = new Vector2(1f, 1f);
            turnRect.pivot = new Vector2(0.5f, 1f);
            turnRect.anchoredPosition = new Vector2(0f, -168f);
            turnRect.sizeDelta = new Vector2(0f, 76f);

            var turnLabelGo = new GameObject("TurnLabel");
            turnLabelGo.transform.SetParent(turnRect, false);
            var labelRect = turnLabelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.55f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            _turnLabelText = turnLabelGo.AddComponent<Text>();
            _turnLabelText.font = font;
            _turnLabelText.fontSize = 26;
            _turnLabelText.fontStyle = FontStyle.Bold;
            _turnLabelText.alignment = TextAnchor.MiddleCenter;
            _turnLabelText.color = TimberCampPalette.ParchmentCard;
            _turnLabelText.text = $"{_player1Name.ToUpperInvariant()}  •  {BoardConstants.MovesPerTurn} LEFT";

            var pipsContainerGo = new GameObject("MovePips");
            pipsContainerGo.transform.SetParent(turnRect, false);
            var pipsRect = pipsContainerGo.AddComponent<RectTransform>();
            pipsRect.anchorMin = new Vector2(0.5f, 0f);
            pipsRect.anchorMax = new Vector2(0.5f, 0.52f);
            pipsRect.pivot = new Vector2(0.5f, 0.5f);
            pipsRect.anchoredPosition = Vector2.zero;
            pipsRect.sizeDelta = new Vector2(220f, 34f);

            var pipsLayout = pipsContainerGo.AddComponent<HorizontalLayoutGroup>();
            pipsLayout.spacing = 18f;
            pipsLayout.childAlignment = TextAnchor.MiddleCenter;
            pipsLayout.childControlWidth = false;
            pipsLayout.childControlHeight = false;
            pipsLayout.childForceExpandWidth = false;
            pipsLayout.childForceExpandHeight = false;

            _movePips = new Image[BoardConstants.MovesPerTurn];
            _movePipRings = new Image[BoardConstants.MovesPerTurn];
            for (int i = 0; i < BoardConstants.MovesPerTurn; i++)
            {
                // Recessed brass-rimmed socket for each tactile move pip
                var socketGo = new GameObject($"MovePipSocket_{i}");
                socketGo.transform.SetParent(pipsRect, false);
                var socketRect = socketGo.AddComponent<RectTransform>();
                socketRect.sizeDelta = new Vector2(36f, 36f);

                var rimImg = socketGo.AddComponent<Image>();
                rimImg.sprite = _pipSprite;
                rimImg.color = PipSocketRimColor;
                rimImg.preserveAspect = true;

                var wellGo = new GameObject("Well");
                wellGo.transform.SetParent(socketRect, false);
                var wellRect = wellGo.AddComponent<RectTransform>();
                wellRect.anchorMin = Vector2.zero;
                wellRect.anchorMax = Vector2.one;
                wellRect.offsetMin = new Vector2(3f, 3f);
                wellRect.offsetMax = new Vector2(-3f, -3f);

                var wellImg = wellGo.AddComponent<Image>();
                wellImg.sprite = _pipSprite;
                wellImg.color = SpentPipColor;
                wellImg.preserveAspect = true;

                var pipGo = new GameObject($"MovePip_{i}");
                pipGo.transform.SetParent(wellRect, false);
                var pr = pipGo.AddComponent<RectTransform>();
                pr.anchorMin = Vector2.zero;
                pr.anchorMax = Vector2.one;
                pr.offsetMin = new Vector2(3f, 3f);
                pr.offsetMax = new Vector2(-3f, -3f);

                var pipImg = pipGo.AddComponent<Image>();
                pipImg.sprite = _pipSprite;
                pipImg.color = TimberCampPalette.AmberGold;
                pipImg.preserveAspect = true;
                _movePips[i] = pipImg;

                // Expanding flash ring used when an Extra Move refunds this pip
                var pulseGo = new GameObject($"PipPulse_{i}");
                pulseGo.transform.SetParent(socketRect, false);
                var pulseRect = pulseGo.AddComponent<RectTransform>();
                pulseRect.anchorMin = Vector2.zero;
                pulseRect.anchorMax = Vector2.one;
                pulseRect.offsetMin = Vector2.zero;
                pulseRect.offsetMax = Vector2.zero;

                var pulseImg = pulseGo.AddComponent<Image>();
                pulseImg.sprite = _pipSprite;
                pulseImg.color = new Color(WarmFlashColor.r, WarmFlashColor.g, WarmFlashColor.b, 0f);
                pulseImg.preserveAspect = true;
                pulseImg.raycastTarget = false;
                pulseGo.SetActive(false);
                _movePipRings[i] = pulseImg;
            }

            // Row 3: 20s Turn Timer Bar (between Move Pips and the 8x8 Grid)
            var timerRowGo = new GameObject("TurnTimerBarRow");
            timerRowGo.transform.SetParent(topRect, false);
            var timerRowRect = timerRowGo.AddComponent<RectTransform>();
            timerRowRect.anchorMin = new Vector2(0f, 1f);
            timerRowRect.anchorMax = new Vector2(1f, 1f);
            timerRowRect.pivot = new Vector2(0.5f, 1f);
            timerRowRect.anchoredPosition = new Vector2(0f, -252f);
            timerRowRect.sizeDelta = new Vector2(0f, 38f);

            var trackGo = new GameObject("TimerTrack");
            trackGo.transform.SetParent(timerRowRect, false);
            var trackRect = trackGo.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0.5f);
            trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.pivot = new Vector2(0.5f, 0.5f);
            trackRect.anchoredPosition = new Vector2(-36f, 0f);
            trackRect.sizeDelta = new Vector2(-84f, 18f);

            var trackImg = trackGo.AddComponent<Image>();
            trackImg.sprite = _cardSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = TimerTrackColor;

            var fillGo = new GameObject("TimerFill");
            fillGo.transform.SetParent(trackRect, false);
            _timerFillRect = fillGo.AddComponent<RectTransform>();
            _timerFillRect.anchorMin = new Vector2(0f, 0f);
            _timerFillRect.anchorMax = new Vector2(1f, 1f);
            _timerFillRect.offsetMin = new Vector2(2f, 2f);
            _timerFillRect.offsetMax = new Vector2(-2f, -2f);

            _timerFillImage = fillGo.AddComponent<Image>();
            _timerFillImage.sprite = _cardSprite;
            _timerFillImage.type = Image.Type.Sliced;
            _timerFillImage.color = TimberCampPalette.AmberGold;

            var timerTextGo = new GameObject("TimerSeconds");
            timerTextGo.transform.SetParent(timerRowRect, false);
            var timerTextRect = timerTextGo.AddComponent<RectTransform>();
            timerTextRect.anchorMin = new Vector2(1f, 0f);
            timerTextRect.anchorMax = new Vector2(1f, 1f);
            timerTextRect.pivot = new Vector2(1f, 0.5f);
            timerTextRect.anchoredPosition = Vector2.zero;
            timerTextRect.sizeDelta = new Vector2(72f, 0f);

            _timerValueText = timerTextGo.AddComponent<Text>();
            _timerValueText.font = font;
            _timerValueText.fontSize = 24;
            _timerValueText.fontStyle = FontStyle.Bold;
            _timerValueText.alignment = TextAnchor.MiddleRight;
            _timerValueText.color = TimberCampPalette.ParchmentCard;
            _timerValueText.text = $"{BoardConstants.TurnDurationSeconds}s";

            BuildStickerOverlay();
            BuildWinnerOverlay(font);
        }

        private void BuildStickerOverlay()
        {
            var anchorGo = new GameObject("GameStickerAnchor");
            anchorGo.transform.SetParent(_safePortraitRoot, false);
            var anchorRect = anchorGo.AddComponent<RectTransform>();
            anchorRect.anchorMin = new Vector2(0.5f, 0.61f);
            anchorRect.anchorMax = new Vector2(0.5f, 0.61f);
            anchorRect.pivot = new Vector2(0.5f, 0.5f);
            anchorRect.anchoredPosition = Vector2.zero;
            anchorRect.sizeDelta = new Vector2(540f, 180f);

            var stickerGo = new GameObject("GameSticker");
            stickerGo.transform.SetParent(anchorRect, false);
            _stickerRect = stickerGo.AddComponent<RectTransform>();
            _stickerRect.anchorMin = new Vector2(0.5f, 0.5f);
            _stickerRect.anchorMax = new Vector2(0.5f, 0.5f);
            _stickerRect.pivot = new Vector2(0.5f, 0.5f);
            _stickerRect.anchoredPosition = Vector2.zero;
            _stickerRect.sizeDelta = new Vector2(460f, 144f);

            _stickerGroup = stickerGo.AddComponent<CanvasGroup>();
            _stickerGroup.blocksRaycasts = false;
            _stickerGroup.interactable = false;

            _stickerImage = stickerGo.AddComponent<Image>();
            _stickerImage.preserveAspect = true;
            _stickerImage.raycastTarget = false;

            stickerGo.SetActive(false);
        }

        private void BuildWinnerOverlay(Font font)
        {
            Color endBgColor = new Color32(0x13, 0x1A, 0x1E, 0xF5);
            Color outlineBlack = new Color32(0x0E, 0x12, 0x14, 0xFF);
            Color goldShadow = new Color32(0x9E, 0x6A, 0x1C, 0xFF);
            Color blueShadow = new Color32(0x28, 0x5E, 0x8C, 0xFF);

            _winnerOverlayRoot = new GameObject("WinnerOverlay");
            _winnerOverlayRoot.transform.SetParent(_safePortraitRoot, false);
            var overlayRect = _winnerOverlayRoot.AddComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            _winnerOverlayGroup = _winnerOverlayRoot.AddComponent<CanvasGroup>();

            var scrimImg = _winnerOverlayRoot.AddComponent<Image>();
            scrimImg.color = endBgColor;

            // 1. Top Clash Royale-style Winner Ribbon Banner (proportionally anchored to fit portrait width)
            var bannerGo = new GameObject("WinnerBanner");
            bannerGo.transform.SetParent(overlayRect, false);
            _winnerBannerRect = bannerGo.AddComponent<RectTransform>();
            _winnerBannerRect.anchorMin = new Vector2(0.06f, 0.76f);
            _winnerBannerRect.anchorMax = new Vector2(0.94f, 0.855f);
            _winnerBannerRect.offsetMin = Vector2.zero;
            _winnerBannerRect.offsetMax = Vector2.zero;

            var bannerBorder = bannerGo.AddComponent<Image>();
            bannerBorder.sprite = _cardSprite;
            bannerBorder.type = Image.Type.Sliced;
            bannerBorder.color = TimberCampPalette.AmberGold;

            var bannerFillGo = new GameObject("BannerFill");
            bannerFillGo.transform.SetParent(_winnerBannerRect, false);
            var bannerFillRect = bannerFillGo.AddComponent<RectTransform>();
            bannerFillRect.anchorMin = Vector2.zero;
            bannerFillRect.anchorMax = Vector2.one;
            bannerFillRect.offsetMin = new Vector2(8f, 8f);
            bannerFillRect.offsetMax = new Vector2(-8f, -8f);
            _winnerBannerFill = bannerFillGo.AddComponent<Image>();
            _winnerBannerFill.sprite = _cardSprite;
            _winnerBannerFill.type = Image.Type.Sliced;
            _winnerBannerFill.color = P1Color;

            var headlineGo = new GameObject("WinnerHeadline");
            headlineGo.transform.SetParent(bannerFillRect, false);
            var headRect = headlineGo.AddComponent<RectTransform>();
            headRect.anchorMin = Vector2.zero;
            headRect.anchorMax = Vector2.one;
            headRect.offsetMin = new Vector2(20f, 0f);
            headRect.offsetMax = new Vector2(-20f, 0f);

            _winnerHeadlineText = headlineGo.AddComponent<Text>();
            _winnerHeadlineText.font = font;
            _winnerHeadlineText.fontSize = 46;
            _winnerHeadlineText.fontStyle = FontStyle.Bold;
            _winnerHeadlineText.alignment = TextAnchor.MiddleCenter;
            _winnerHeadlineText.color = Color.white;
            _winnerHeadlineText.text = "MATCH COMPLETE";

            var headOutline = headlineGo.AddComponent<Outline>();
            headOutline.effectColor = outlineBlack;
            headOutline.effectDistance = new Vector2(3f, -3f);

            // Subtitle under banner
            var subGo = new GameObject("WinnerSubline");
            subGo.transform.SetParent(overlayRect, false);
            var subRect = subGo.AddComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0.06f, 0.705f);
            subRect.anchorMax = new Vector2(0.94f, 0.745f);
            subRect.offsetMin = Vector2.zero;
            subRect.offsetMax = Vector2.zero;

            _winnerSublineText = subGo.AddComponent<Text>();
            _winnerSublineText.font = font;
            _winnerSublineText.fontSize = 22;
            _winnerSublineText.fontStyle = FontStyle.Bold;
            _winnerSublineText.alignment = TextAnchor.MiddleCenter;
            _winnerSublineText.color = TimberCampPalette.ParchmentCard;
            _winnerSublineText.text = "TIMBER CAMP  •  3 ROUNDS COMPLETE";

            // 2. Head-to-Head Player 1 (Blue) vs Player 2 (Red) Result Cards
            var vsRowGo = new GameObject("ResultCardsRow");
            vsRowGo.transform.SetParent(overlayRect, false);
            var vsRowRect = vsRowGo.AddComponent<RectTransform>();
            vsRowRect.anchorMin = new Vector2(0.06f, 0.39f);
            vsRowRect.anchorMax = new Vector2(0.94f, 0.675f);
            vsRowRect.offsetMin = Vector2.zero;
            vsRowRect.offsetMax = Vector2.zero;

            var vsLayout = vsRowGo.AddComponent<HorizontalLayoutGroup>();
            vsLayout.spacing = 20f;
            vsLayout.childControlWidth = true;
            vsLayout.childControlHeight = true;
            vsLayout.childForceExpandWidth = true;
            vsLayout.childForceExpandHeight = true;

            BuildEndResultCard(
                vsRowRect,
                "EndP1Card",
                _player1Name.ToUpperInvariant(),
                P1Color,
                font,
                out _endP1CardRect,
                out _endP1Border,
                out _endP1WinnerTag,
                out _endP1ScoreText);

            BuildEndResultCard(
                vsRowRect,
                "EndP2Card",
                _player2Name.ToUpperInvariant(),
                P2Color,
                font,
                out _endP2CardRect,
                out _endP2Border,
                out _endP2WinnerTag,
                out _endP2ScoreText);

            // 3. Proportional Blue vs Red Score Comparison Bar
            var barWrapGo = new GameObject("ScoreMarginWrap");
            barWrapGo.transform.SetParent(overlayRect, false);
            var barWrapRect = barWrapGo.AddComponent<RectTransform>();
            barWrapRect.anchorMin = new Vector2(0.08f, 0.285f);
            barWrapRect.anchorMax = new Vector2(0.92f, 0.355f);
            barWrapRect.offsetMin = Vector2.zero;
            barWrapRect.offsetMax = Vector2.zero;

            var trackGo = new GameObject("ScoreBarTrack");
            trackGo.transform.SetParent(barWrapRect, false);
            var trackRect = trackGo.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0.54f);
            trackRect.anchorMax = new Vector2(1f, 0.94f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;

            var trackImg = trackGo.AddComponent<Image>();
            trackImg.sprite = _cardSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = P2Color;

            var p1FillGo = new GameObject("ScoreBarP1Fill");
            p1FillGo.transform.SetParent(trackRect, false);
            _scoreBarP1FillRect = p1FillGo.AddComponent<RectTransform>();
            _scoreBarP1FillRect.anchorMin = Vector2.zero;
            _scoreBarP1FillRect.anchorMax = new Vector2(0.5f, 1f);
            _scoreBarP1FillRect.offsetMin = Vector2.zero;
            _scoreBarP1FillRect.offsetMax = Vector2.zero;
            var p1FillImg = p1FillGo.AddComponent<Image>();
            p1FillImg.sprite = _cardSprite;
            p1FillImg.type = Image.Type.Sliced;
            p1FillImg.color = P1Color;

            var marginGo = new GameObject("ScoreMarginLabel");
            marginGo.transform.SetParent(barWrapRect, false);
            var marginRect = marginGo.AddComponent<RectTransform>();
            marginRect.anchorMin = new Vector2(0f, 0f);
            marginRect.anchorMax = new Vector2(1f, 0.46f);
            marginRect.offsetMin = Vector2.zero;
            marginRect.offsetMax = Vector2.zero;

            _scoreMarginText = marginGo.AddComponent<Text>();
            _scoreMarginText.font = font;
            _scoreMarginText.fontSize = 26;
            _scoreMarginText.fontStyle = FontStyle.Bold;
            _scoreMarginText.alignment = TextAnchor.MiddleCenter;
            _scoreMarginText.color = TimberCampPalette.AmberGold;
            _scoreMarginText.text = "+0 PTS VICTORY MARGIN";

            // 4. Chunky Clash Royale-style Bottom Buttons (REMATCH + OK)
            var btnRowGo = new GameObject("WinnerButtonsRow");
            btnRowGo.transform.SetParent(overlayRect, false);
            _endButtonsRect = btnRowGo.AddComponent<RectTransform>();
            _endButtonsRect.anchorMin = new Vector2(0.08f, 0.115f);
            _endButtonsRect.anchorMax = new Vector2(0.92f, 0.198f);
            _endButtonsRect.offsetMin = Vector2.zero;
            _endButtonsRect.offsetMax = Vector2.zero;

            var rowLayout = btnRowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 20f;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;

            BuildChunkyEndButton(
                _endButtonsRect,
                "RematchButton",
                "REMATCH",
                TimberCampPalette.AmberGold,
                goldShadow,
                outlineBlack,
                font,
                HandlePlayAgainClicked);

            BuildChunkyEndButton(
                _endButtonsRect,
                "OkHomeButton",
                "OK",
                P1Color,
                blueShadow,
                outlineBlack,
                font,
                HandleMainMenuClicked);

            _winnerOverlayRoot.SetActive(false);
        }

        private void BuildEndResultCard(
            RectTransform parent,
            string objectName,
            string playerName,
            Color teamColor,
            Font font,
            out RectTransform cardRect,
            out Image borderImage,
            out GameObject winnerTagObj,
            out Text scoreText)
        {
            var cardGo = new GameObject(objectName);
            cardGo.transform.SetParent(parent, false);
            cardRect = cardGo.AddComponent<RectTransform>();

            borderImage = cardGo.AddComponent<Image>();
            borderImage.sprite = _cardSprite;
            borderImage.type = Image.Type.Sliced;
            borderImage.color = InactiveBorderColor;

            var innerGo = new GameObject("CardSurface");
            innerGo.transform.SetParent(cardRect, false);
            var innerRect = innerGo.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(8f, 8f);
            innerRect.offsetMax = new Vector2(-8f, -8f);
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = _cardSprite;
            innerImg.type = Image.Type.Sliced;
            innerImg.color = TimberCampPalette.ParchmentCard;

            // Team Header Band at top of card
            var headerGo = new GameObject("TeamHeaderBand");
            headerGo.transform.SetParent(innerRect, false);
            var headerRect = headerGo.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 0.80f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.offsetMin = new Vector2(6f, 0f);
            headerRect.offsetMax = new Vector2(-6f, -6f);
            var headerImg = headerGo.AddComponent<Image>();
            headerImg.sprite = _cardSprite;
            headerImg.type = Image.Type.Sliced;
            headerImg.color = teamColor;

            var nameGo = new GameObject("NameText");
            nameGo.transform.SetParent(headerRect, false);
            var nameRect = nameGo.AddComponent<RectTransform>();
            nameRect.anchorMin = Vector2.zero;
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;
            var nameText = nameGo.AddComponent<Text>();
            nameText.font = font;
            nameText.fontSize = 26;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.MiddleCenter;
            nameText.color = Color.white;
            nameText.text = playerName;

            // Avatar Badge
            var badgeGo = new GameObject("AvatarBadge");
            badgeGo.transform.SetParent(innerRect, false);
            var badgeRect = badgeGo.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.5f, 0.60f);
            badgeRect.anchorMax = new Vector2(0.5f, 0.60f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.sizeDelta = new Vector2(96f, 96f);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = _pipSprite;
            badgeImg.color = teamColor;
            badgeImg.preserveAspect = true;

            var silGo = new GameObject("Silhouette");
            silGo.transform.SetParent(badgeRect, false);
            var silRect = silGo.AddComponent<RectTransform>();
            silRect.anchorMin = new Vector2(0.15f, 0.15f);
            silRect.anchorMax = new Vector2(0.85f, 0.85f);
            silRect.offsetMin = Vector2.zero;
            silRect.offsetMax = Vector2.zero;
            var silImg = silGo.AddComponent<Image>();
            silImg.sprite = _silhouetteSprite;
            silImg.color = InkDarkColor;
            silImg.preserveAspect = true;

            // Big Score Number
            var scoreGo = new GameObject("FinalScoreValue");
            scoreGo.transform.SetParent(innerRect, false);
            var scoreRect = scoreGo.AddComponent<RectTransform>();
            scoreRect.anchorMin = new Vector2(0f, 0.21f);
            scoreRect.anchorMax = new Vector2(1f, 0.44f);
            scoreRect.offsetMin = Vector2.zero;
            scoreRect.offsetMax = Vector2.zero;
            scoreText = scoreGo.AddComponent<Text>();
            scoreText.font = font;
            scoreText.fontSize = 54;
            scoreText.fontStyle = FontStyle.Bold;
            scoreText.alignment = TextAnchor.MiddleCenter;
            scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
            scoreText.verticalOverflow = VerticalWrapMode.Overflow;
            scoreText.color = InkDarkColor;
            scoreText.text = "0";

            var ptsGo = new GameObject("PtsLabel");
            ptsGo.transform.SetParent(innerRect, false);
            var ptsRect = ptsGo.AddComponent<RectTransform>();
            ptsRect.anchorMin = new Vector2(0f, 0.13f);
            ptsRect.anchorMax = new Vector2(1f, 0.23f);
            ptsRect.offsetMin = Vector2.zero;
            ptsRect.offsetMax = Vector2.zero;
            var ptsText = ptsGo.AddComponent<Text>();
            ptsText.font = font;
            ptsText.fontSize = 20;
            ptsText.fontStyle = FontStyle.Bold;
            ptsText.alignment = TextAnchor.MiddleCenter;
            ptsText.color = SubtleInkColor;
            ptsText.text = "POINTS";

            // Golden WINNER pill tag at bottom of card (shown only for winner)
            winnerTagObj = new GameObject("WinnerBadgeTag");
            winnerTagObj.transform.SetParent(innerRect, false);
            var tagRect = winnerTagObj.AddComponent<RectTransform>();
            tagRect.anchorMin = new Vector2(0.16f, 0.03f);
            tagRect.anchorMax = new Vector2(0.84f, 0.125f);
            tagRect.offsetMin = Vector2.zero;
            tagRect.offsetMax = Vector2.zero;
            var tagImg = winnerTagObj.AddComponent<Image>();
            tagImg.sprite = _cardSprite;
            tagImg.type = Image.Type.Sliced;
            tagImg.color = TimberCampPalette.AmberGold;

            var tagTxtGo = new GameObject("WinnerTagText");
            tagTxtGo.transform.SetParent(tagRect, false);
            var tagTxtRect = tagTxtGo.AddComponent<RectTransform>();
            tagTxtRect.anchorMin = Vector2.zero;
            tagTxtRect.anchorMax = Vector2.one;
            tagTxtRect.offsetMin = Vector2.zero;
            tagTxtRect.offsetMax = Vector2.zero;
            var tagTxt = tagTxtGo.AddComponent<Text>();
            tagTxt.font = font;
            tagTxt.fontSize = 21;
            tagTxt.fontStyle = FontStyle.Bold;
            tagTxt.alignment = TextAnchor.MiddleCenter;
            tagTxt.color = InkDarkColor;
            tagTxt.text = "WINNER";

            winnerTagObj.SetActive(false);
        }

        private void BuildChunkyEndButton(
            RectTransform parent,
            string objectName,
            string label,
            Color faceColor,
            Color shadowColor,
            Color outlineColor,
            Font font,
            UnityEngine.Events.UnityAction onClick)
        {
            var btnGo = new GameObject(objectName);
            btnGo.transform.SetParent(parent, false);
            var btnRect = btnGo.AddComponent<RectTransform>();

            var shadowImg = btnGo.AddComponent<Image>();
            shadowImg.sprite = _cardSprite;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = shadowColor;

            var faceGo = new GameObject("Face");
            faceGo.transform.SetParent(btnRect, false);
            var faceRect = faceGo.AddComponent<RectTransform>();
            faceRect.anchorMin = Vector2.zero;
            faceRect.anchorMax = Vector2.one;
            faceRect.offsetMin = new Vector2(5f, 14f);
            faceRect.offsetMax = new Vector2(-5f, -5f);

            var faceImg = faceGo.AddComponent<Image>();
            faceImg.sprite = _cardSprite;
            faceImg.type = Image.Type.Sliced;
            faceImg.color = faceColor;

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = faceImg;
            btn.onClick.AddListener(onClick);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(faceRect, false);
            var labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var txt = labelGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 36;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;

            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(3f, -3f);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildPlayerCard(
            RectTransform parent,
            string objectName,
            string playerName,
            Color avatarColor,
            Font font,
            out CanvasGroup group,
            out Image borderImage,
            out Text scoreText)
        {
            var cardRoot = new GameObject(objectName);
            cardRoot.transform.SetParent(parent, false);
            cardRoot.AddComponent<RectTransform>();
            group = cardRoot.AddComponent<CanvasGroup>();

            // Outer highlight border
            borderImage = cardRoot.AddComponent<Image>();
            borderImage.sprite = _cardSprite;
            borderImage.type = Image.Type.Sliced;
            borderImage.color = InactiveBorderColor;

            // Inner parchment card surface
            var innerGo = new GameObject("ParchmentSurface");
            innerGo.transform.SetParent(cardRoot.transform, false);
            var innerRect = innerGo.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(6f, 6f);
            innerRect.offsetMax = new Vector2(-6f, -6f);

            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = _cardSprite;
            innerImg.type = Image.Type.Sliced;
            innerImg.color = TimberCampPalette.ParchmentCard;

            // Left circular avatar badge with silhouette
            var badgeGo = new GameObject("AvatarBadge");
            badgeGo.transform.SetParent(innerRect, false);
            var badgeRect = badgeGo.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 0.5f);
            badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(18f, 0f);
            badgeRect.sizeDelta = new Vector2(92f, 92f);

            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = _pipSprite;
            badgeImg.color = avatarColor;
            badgeImg.preserveAspect = true;

            var silGo = new GameObject("PlayerSilhouette");
            silGo.transform.SetParent(badgeRect, false);
            var silRect = silGo.AddComponent<RectTransform>();
            silRect.anchorMin = new Vector2(0.14f, 0.14f);
            silRect.anchorMax = new Vector2(0.86f, 0.86f);
            silRect.offsetMin = Vector2.zero;
            silRect.offsetMax = Vector2.zero;

            var silImg = silGo.AddComponent<Image>();
            silImg.sprite = _silhouetteSprite;
            silImg.color = InkDarkColor;
            silImg.preserveAspect = true;

            // Right side: Player Name (top) + Points (bottom)
            var textBlockGo = new GameObject("NameAndScore");
            textBlockGo.transform.SetParent(innerRect, false);
            var textBlockRect = textBlockGo.AddComponent<RectTransform>();
            textBlockRect.anchorMin = new Vector2(0f, 0f);
            textBlockRect.anchorMax = new Vector2(1f, 1f);
            textBlockRect.offsetMin = new Vector2(126f, 12f);
            textBlockRect.offsetMax = new Vector2(-16f, -12f);

            var nameGo = new GameObject("PlayerName");
            nameGo.transform.SetParent(textBlockRect, false);
            var nameRect = nameGo.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0.56f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;

            var nameText = nameGo.AddComponent<Text>();
            nameText.font = font;
            nameText.fontSize = 26;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.LowerLeft;
            nameText.color = SubtleInkColor;
            nameText.text = playerName;

            var scoreGo = new GameObject("ScoreValue");
            scoreGo.transform.SetParent(textBlockRect, false);
            var scoreRect = scoreGo.AddComponent<RectTransform>();
            scoreRect.anchorMin = new Vector2(0f, 0f);
            scoreRect.anchorMax = new Vector2(1f, 0.58f);
            scoreRect.offsetMin = Vector2.zero;
            scoreRect.offsetMax = Vector2.zero;

            scoreText = scoreGo.AddComponent<Text>();
            scoreText.font = font;
            scoreText.fontSize = 48;
            scoreText.fontStyle = FontStyle.Bold;
            scoreText.alignment = TextAnchor.UpperLeft;
            scoreText.color = InkDarkColor;
            scoreText.text = "0";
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
            float minX = _lastSafeArea.xMin / Screen.width;
            float maxX = _lastSafeArea.xMax / Screen.width;
            float minY = _lastSafeArea.yMin / Screen.height;
            float maxY = _lastSafeArea.yMax / Screen.height;

            // Clamp HUD horizontally to the centered portrait phone container on widescreen desktop/WebGL.
            if (screenAspect > _portraitTargetAspect + 0.04f)
            {
                float normalizedPortraitWidth = _portraitTargetAspect / screenAspect;
                float margin = (1f - normalizedPortraitWidth) * 0.5f;
                minX = Mathf.Max(minX, margin);
                maxX = Mathf.Min(maxX, 1f - margin);
            }

            _safePortraitRoot.anchorMin = new Vector2(minX, minY);
            _safePortraitRoot.anchorMax = new Vector2(maxX, maxY);
            _safePortraitRoot.offsetMin = Vector2.zero;
            _safePortraitRoot.offsetMax = Vector2.zero;
        }

        private void OnDisable()
        {
            if (_boardView != null)
            {
                _boardView.OnBoardInitialized -= HandleBoardInitialized;
            }

            if (_animationQueue != null)
            {
                _animationQueue.OnValidMoveStarted -= HandleValidMoveStarted;
                _animationQueue.OnExtraMoveTriggered -= HandleExtraMoveTriggered;
                _animationQueue.OnPointsScored -= HandlePointsScored;
                _animationQueue.OnTurnChanged -= HandleTurnChanged;
                _animationQueue.OnBonusMoveGranted -= HandleBonusMoveGranted;
                _animationQueue.OnMatchEnded -= HandleMatchEnded;
            }

            StopTweens();
        }

        private void OnDestroy()
        {
            StopTweens();
        }

        private void StopTweens()
        {
            if (_p1ScoreTween.isAlive) _p1ScoreTween.Stop();
            if (_p2ScoreTween.isAlive) _p2ScoreTween.Stop();
            if (_endScreenSequence.isAlive) _endScreenSequence.Stop();
            if (_pipFlickerSequence.isAlive) _pipFlickerSequence.Stop();
            if (_stickerSequence.isAlive) _stickerSequence.Stop();
        }
    }
}
