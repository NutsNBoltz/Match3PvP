using Match3PvP.Core;
using Match3PvP.View;
using UnityEngine;
using UnityEngine.UI;

namespace Match3PvP.UI
{
    /// <summary>
    /// Safe-area-padded bottom dock beneath the 8x8 board showing each player's own equipped booster:
    /// Left = Player 1 (Blue charge, 3x3 CrossCut), Right = Player 2 (Red charge, 3x3 CrossCut).
    /// Only the active player's booster can be targeted/fired on their turn; opponent charge stays visible.
    /// </summary>
    public sealed class BoosterDockView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BoardView _boardView;
        [SerializeField] private BotController _botController;
        [SerializeField] private Sprite _cardSprite;
        [SerializeField] private Sprite _crossCutBlueDiagramSprite;
        [SerializeField] private Sprite _crossCutRedDiagramSprite;
        [SerializeField] private Sprite _lineHorizontalDiagramSprite;
        [SerializeField] private Sprite _lineVerticalDiagramSprite;

        [Header("Layout")]
        [SerializeField] private float _portraitTargetAspect = 9f / 16.5f;

        private RectTransform _safePortraitRoot;
        private BoosterCardView _p1Card;
        private BoosterCardView _p2Card;
        private AnimationQueue _animationQueue;

        private LineDirection _preferredLineDirection = LineDirection.Horizontal;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;

        private void Awake()
        {
            if (_boardView == null)
            {
                _boardView = FindAnyObjectByType<BoardView>();
            }

            if (_botController == null)
            {
                _botController = FindAnyObjectByType<BotController>();
            }

            BuildDockCanvas();
            ApplySafePortraitBounds();
        }

        private void OnEnable()
        {
            if (_boardView != null)
            {
                _boardView.OnBoardInitialized += HandleBoardInitialized;
                _boardView.OnTargetingStateChanged += RefreshCards;
                SubscribeQueue();
            }
        }

        private void Start()
        {
            if (_boardView != null)
            {
                SubscribeQueue();
                RefreshCards();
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

        private void SubscribeQueue()
        {
            if (_animationQueue != null || _boardView == null)
            {
                return;
            }

            _animationQueue = _boardView.AnimationQueue;
            if (_animationQueue != null)
            {
                _animationQueue.OnBoosterChargeChanged += HandleBoosterChargeChanged;
                _animationQueue.OnTurnChanged += HandleTurnChanged;
            }
        }

        private void HandleBoardInitialized(BoardState boardState)
        {
            RefreshCards();
        }

        private void HandleBoosterChargeChanged(BoosterChargeChangedEvent e)
        {
            RefreshCards();
        }

        private void HandleTurnChanged(TurnChangedEvent e)
        {
            if (_boardView != null)
            {
                _boardView.CancelBoosterTargeting();
            }

            RefreshCards();
        }

        private void HandleCardClicked(int ownerPlayerIndex, BoosterId clickedId)
        {
            if (_boardView == null || _boardView.BoardState == null || !_boardView.IsMatchActive || _boardView.IsAnimating)
            {
                return;
            }

            int activePlayer = _boardView.BoardState.Turn.ActivePlayerIndex;
            // Only a human active player may manually tap their own booster card.
            if (ownerPlayerIndex != activePlayer)
            {
                return;
            }

            if (_botController != null && _botController.IsControllingPlayer(activePlayer))
            {
                return;
            }

            if (_boardView.TargetingBooster == clickedId)
            {
                _boardView.CancelBoosterTargeting();
                return;
            }

            if (!_boardView.BoardState.Turn.IsBoosterReady(activePlayer, clickedId))
            {
                return;
            }

            _boardView.SetBoosterTargeting(clickedId, _preferredLineDirection);
        }

        private void RefreshCards()
        {
            if (_boardView == null || _boardView.BoardState == null)
            {
                return;
            }

            TurnState turn = _boardView.BoardState.Turn;
            int activePlayer = turn.ActivePlayerIndex;
            BoosterId targeting = _boardView.TargetingBooster;

            UpdatePlayerCard(_p1Card, playerIndex: 0, activePlayer, turn, targeting, _crossCutBlueDiagramSprite);
            UpdatePlayerCard(_p2Card, playerIndex: 1, activePlayer, turn, targeting, _crossCutRedDiagramSprite);
        }

        private static void UpdatePlayerCard(
            BoosterCardView card,
            int playerIndex,
            int activePlayer,
            TurnState turn,
            BoosterId targeting,
            Sprite diagramSprite)
        {
            if (card == null)
            {
                return;
            }

            BoosterId equipped = turn.GetEquippedBooster(playerIndex);
            int charge = turn.GetBoosterCharge(playerIndex, equipped);
            int cost = BoosterConfig.GetCost(equipped);
            bool isMyTurn = playerIndex == activePlayer && !turn.IsMatchOver;
            bool isReady = turn.IsBoosterReady(playerIndex, equipped);

            BoosterCardState state;
            if (isMyTurn && targeting == equipped)
            {
                state = BoosterCardState.Targeting;
            }
            else if (isMyTurn && isReady)
            {
                state = BoosterCardState.Ready;
            }
            else
            {
                state = BoosterCardState.Charging;
            }

            card.UpdateView(charge, cost, state, diagramSprite);
        }

        private void BuildDockCanvas()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("BoosterDockCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafePortraitDockRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            _safePortraitRoot = safeGo.AddComponent<RectTransform>();

            var dockRowGo = new GameObject("BoosterBottomDock");
            dockRowGo.transform.SetParent(_safePortraitRoot, false);
            var dockRect = dockRowGo.AddComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0f);
            dockRect.pivot = new Vector2(0.5f, 0f);
            dockRect.anchoredPosition = new Vector2(0f, 34f);
            dockRect.sizeDelta = new Vector2(-48f, 142f);

            var hLayout = dockRowGo.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 22f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            // Left Card: Player 1's Booster (Blue charge, 3x3 CrossCut)
            var p1Go = new GameObject("Player1BoosterCard");
            p1Go.transform.SetParent(dockRect, false);
            p1Go.AddComponent<RectTransform>();
            _p1Card = p1Go.AddComponent<BoosterCardView>();
            _p1Card.Build(
                ownerPlayerIndex: 0,
                BoosterId.CrossCut,
                "P1 • 3x3 CUT",
                TimberCampPalette.GetTokenColor(BoosterConfig.Player1ChargeColor),
                _cardSprite,
                _crossCutBlueDiagramSprite,
                font,
                showOrientationChip: false);
            _p1Card.OnCardClicked += HandleCardClicked;

            // Right Card: Player 2's Booster (Red charge, 3x3 CrossCut)
            var p2Go = new GameObject("Player2BoosterCard");
            p2Go.transform.SetParent(dockRect, false);
            p2Go.AddComponent<RectTransform>();
            _p2Card = p2Go.AddComponent<BoosterCardView>();
            _p2Card.Build(
                ownerPlayerIndex: 1,
                BoosterId.CrossCut,
                "P2 • 3x3 CUT",
                TimberCampPalette.GetTokenColor(BoosterConfig.Player2ChargeColor),
                _cardSprite,
                _crossCutRedDiagramSprite,
                font,
                showOrientationChip: false);
            _p2Card.OnCardClicked += HandleCardClicked;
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
                _boardView.OnTargetingStateChanged -= RefreshCards;
            }

            if (_animationQueue != null)
            {
                _animationQueue.OnBoosterChargeChanged -= HandleBoosterChargeChanged;
                _animationQueue.OnTurnChanged -= HandleTurnChanged;
            }
        }
    }
}
