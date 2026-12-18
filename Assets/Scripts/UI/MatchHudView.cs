using System;
using Match3PvP.Core;
using Match3PvP.View;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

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
        private static readonly Color P1AvatarColor = new Color32(0x4E, 0xA3, 0xE8, 0xFF);
        private static readonly Color P2AvatarColor = new Color32(0xE6, 0x7E, 0x3A, 0xFF);
        private static readonly Color InkDarkColor = new Color32(0x1F, 0x28, 0x2B, 0xFF);
        private static readonly Color SubtleInkColor = new Color32(0x4A, 0x42, 0x3A, 0xFF);
        private static readonly Color SpentPipColor = new Color32(0x2D, 0x24, 0x1E, 0xFF);

        [Header("References")]
        [SerializeField] private BoardView _boardView;
        [SerializeField] private Sprite _cardSprite;
        [SerializeField] private Sprite _silhouetteSprite;
        [SerializeField] private Sprite _pipSprite;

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

        private AnimationQueue _animationQueue;
        private int _lastP1Score = -1;
        private int _lastP2Score = -1;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;

        private Tween _p1ScoreTween;
        private Tween _p2ScoreTween;

        private void Awake()
        {
            if (_boardView == null)
            {
                _boardView = FindAnyObjectByType<BoardView>();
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
                    _animationQueue.OnTurnChanged += HandleTurnChanged;
                }
            }
        }

        private void Start()
        {
            if (_boardView != null)
            {
                if (_animationQueue == null)
                {
                    _animationQueue = _boardView.AnimationQueue;
                    if (_animationQueue != null)
                    {
                        _animationQueue.OnTurnChanged += HandleTurnChanged;
                    }
                }

                if (_boardView.BoardState != null)
                {
                    SyncFromTurnState(_boardView.BoardState.Turn, animate: false);
                }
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
            if (boardState != null)
            {
                SyncFromTurnState(boardState.Turn, animate: false);
            }
        }

        private void HandleTurnChanged(TurnChangedEvent e)
        {
            UpdateHud(e.ActivePlayerIndex, e.MovesRemaining, e.P1Score, e.P2Score, animate: true);
        }

        private void SyncFromTurnState(TurnState turn, bool animate)
        {
            UpdateHud(turn.ActivePlayerIndex, turn.MovesRemaining, turn.P1Score, turn.P2Score, animate);
        }

        private void UpdateHud(int activePlayerIndex, int movesRemaining, int p1Score, int p2Score, bool animate)
        {
            bool p1Active = activePlayerIndex == 0;

            if (_p1Border != null)
            {
                _p1Border.color = p1Active ? TimberCampPalette.AmberGold : InactiveBorderColor;
            }

            if (_p2Border != null)
            {
                _p2Border.color = !p1Active ? TimberCampPalette.AmberGold : InactiveBorderColor;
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
                _turnLabelText.text = $"{activeName.ToUpperInvariant()}  •  {movesRemaining} LEFT";
            }

            if (_movePips != null)
            {
                for (int i = 0; i < _movePips.Length; i++)
                {
                    if (_movePips[i] == null) continue;
                    bool lit = i < movesRemaining;
                    _movePips[i].color = lit ? TimberCampPalette.AmberGold : SpentPipColor;
                }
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
            topRect.anchoredPosition = new Vector2(0f, -24f);
            topRect.sizeDelta = new Vector2(-48f, 250f);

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
                P1AvatarColor,
                font,
                out _p1Group,
                out _p1Border,
                out _p1ScoreText);

            BuildPlayerCard(
                cardsRect,
                "Player2Card",
                _player2Name,
                P2AvatarColor,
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
            pipsLayout.spacing = 16f;
            pipsLayout.childAlignment = TextAnchor.MiddleCenter;
            pipsLayout.childControlWidth = false;
            pipsLayout.childControlHeight = false;
            pipsLayout.childForceExpandWidth = false;
            pipsLayout.childForceExpandHeight = false;

            _movePips = new Image[BoardConstants.MovesPerTurn];
            for (int i = 0; i < BoardConstants.MovesPerTurn; i++)
            {
                var pipGo = new GameObject($"MovePip_{i}");
                pipGo.transform.SetParent(pipsRect, false);
                var pr = pipGo.AddComponent<RectTransform>();
                pr.sizeDelta = new Vector2(26f, 26f);

                var pipImg = pipGo.AddComponent<Image>();
                pipImg.sprite = _pipSprite;
                pipImg.color = TimberCampPalette.AmberGold;
                pipImg.preserveAspect = true;
                _movePips[i] = pipImg;
            }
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
                _animationQueue.OnTurnChanged -= HandleTurnChanged;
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
        }
    }
}
