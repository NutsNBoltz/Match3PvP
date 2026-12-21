using System.Collections;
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
    /// Clean Clash Royale-inspired homepage UI + 8-Ball Pool style opponent matchmaking ticker.
    /// Keeps everything strictly clamped inside the portrait container using proportional anchors.
    /// </summary>
    public sealed class StartMenuView : MonoBehaviour
    {
        private static readonly Color HomeBgColor = new Color32(0x1B, 0x24, 0x28, 0xFF);
        private static readonly Color TopBarBgColor = new Color32(0x14, 0x1A, 0x1D, 0xF5);
        private static readonly Color NavBarBgColor = new Color32(0x13, 0x18, 0x1B, 0xFA);
        private static readonly Color NavTabIdleColor = new Color32(0x23, 0x2C, 0x30, 0xFF);
        private static readonly Color NavTabActiveColor = new Color32(0x30, 0x3D, 0x42, 0xFF);
        private static readonly Color PanelDarkColor = new Color32(0x24, 0x1D, 0x18, 0xFF);
        private static readonly Color SlotWellColor = new Color32(0x1A, 0x15, 0x12, 0xFF);
        private static readonly Color ButtonShadowGold = new Color32(0x9E, 0x6A, 0x1C, 0xFF);
        private static readonly Color ButtonHighlightGold = new Color32(0xFF, 0xDF, 0x91, 0xFF);
        private static readonly Color CancelFaceColor = new Color32(0x52, 0x5C, 0x62, 0xFF);
        private static readonly Color CancelShadowColor = new Color32(0x2D, 0x34, 0x38, 0xFF);
        private static readonly Color P1Color = new Color32(0x4E, 0xA3, 0xE8, 0xFF);
        private static readonly Color P2Color = new Color32(0xD9, 0x4B, 0x4B, 0xFF);
        private static readonly Color InkDarkColor = new Color32(0x1F, 0x28, 0x2B, 0xFF);
        private static readonly Color MutedTextColor = new Color32(0x8D, 0x9B, 0xA2, 0xFF);
        private static readonly Color OutlineBlack = new Color32(0x0E, 0x12, 0x14, 0xFF);

        // Decoy names & Timber Camp badge tints cycled during the 8-Ball Pool matchmaking reel
        private static readonly string[] TickerCandidateNames =
        {
            "KAI", "MIRA", "DEX", "LUNA", "TARO", "NORA",
            "REX", "SORA", "FINN", "ZARA", "MILO", "ARIA",
            "COLE", "JADE", "OTTO", "VERA"
        };

        private static readonly TokenColor[] TickerCandidateColors =
        {
            TokenColor.Green, TokenColor.Orange, TokenColor.Purple, TokenColor.Yellow,
            TokenColor.Red, TokenColor.Blue, TokenColor.Orange, TokenColor.Green
        };

        [Header("References")]
        [SerializeField] private BoardView _boardView;
        [SerializeField] private BotController _botController;
        [SerializeField] private Sprite _homeBackgroundSprite;
        [SerializeField] private Sprite _cardSprite;
        [SerializeField] private Sprite _silhouetteSprite;
        [SerializeField] private Sprite _pipSprite;
        [SerializeField] private Sprite _crossCutBlueDiagramSprite;
        [SerializeField] private Sprite _crossCutRedDiagramSprite;

        [Header("Layout")]
        [SerializeField] private float _portraitTargetAspect = 9f / 16.5f;

        private GameObject _menuCanvasRoot;
        private RectTransform _safePortraitRoot;
        private CanvasGroup _menuCanvasGroup;

        // Homepage panel
        private GameObject _homePanelRoot;
        private RectTransform _playButtonRect;
        private Text _headerRankSubText;
        private Text _headerTrophyPillText;

        // 8-Ball Pool Matchmaking ticker panel
        private GameObject _matchmakingPanelRoot;
        private Text _mmArenaTagText;
        private Text _mmStatusText;
        private Text _mmTimerText;
        private Text _mmLocalTrophyText;
        private RectTransform _mmVsRect;
        private RectTransform _mmOpponentCardRect;
        private Image _mmOpponentBorder;
        private RectTransform _mmReelContentRect;
        private Image _mmOpponentBadgeImg;
        private Text _mmOpponentNameText;
        private Text _mmOpponentSubText;
        private GameObject _mmCancelButtonObj;

        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private Rect _lastSafeArea;

        private Tween _pulseTween;
        private Tween _reelTween;
        private Tween _vsTween;
        private Sequence _transitionSequence;
        private Coroutine _matchmakingCoroutine;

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

            EnsureEventSystem();
            BuildMenuCanvas();
            ApplySafePortraitBounds();
        }

        private void OnEnable()
        {
            if (_boardView != null)
            {
                _boardView.OnReturnToMenuRequested += ShowMenu;
            }
        }

        private void Start()
        {
            if (_boardView != null && _boardView.IsMatchActive)
            {
                HideMenuImmediate();
            }
            else
            {
                ShowMenu();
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

        public void ShowMenu()
        {
            if (_menuCanvasRoot == null)
            {
                return;
            }

            StopMatchmakingAndTweens();
            RefreshProfileHeader();
            _menuCanvasRoot.SetActive(true);

            if (_homePanelRoot != null) _homePanelRoot.SetActive(true);
            if (_matchmakingPanelRoot != null) _matchmakingPanelRoot.SetActive(false);

            if (_menuCanvasGroup != null)
            {
                _menuCanvasGroup.alpha = 1f;
                _menuCanvasGroup.blocksRaycasts = true;
                _menuCanvasGroup.interactable = true;
            }

            StartButtonPulse();
        }

        private void HideMenuImmediate()
        {
            StopMatchmakingAndTweens();
            if (_menuCanvasRoot != null)
            {
                _menuCanvasRoot.SetActive(false);
            }
        }

        private void HandlePlayClicked()
        {
            StopMatchmakingAndTweens();

            if (_homePanelRoot != null) _homePanelRoot.SetActive(false);
            if (_matchmakingPanelRoot != null) _matchmakingPanelRoot.SetActive(true);

            _matchmakingCoroutine = StartCoroutine(RunMatchmakingTicker());
        }

        private void HandleCancelMatchmakingClicked()
        {
            ShowMenu();
        }

        private void RefreshProfileHeader()
        {
            PlayerProfileData profile = PlayerProfileStore.Current;
            if (_headerTrophyPillText != null)
            {
                _headerTrophyPillText.text = $"{profile.Trophies} TROPHIES";
            }

            if (_headerRankSubText != null)
            {
                _headerRankSubText.text = $"ARENA {profile.ArenaNumber}  •  {profile.Wins}W-{profile.Losses}L";
            }

            if (_mmArenaTagText != null)
            {
                _mmArenaTagText.text = $"ARENA {profile.ArenaNumber}  •  TIMBER CAMP";
            }

            if (_mmLocalTrophyText != null)
            {
                _mmLocalTrophyText.text = $"{profile.Trophies} TR";
            }
        }

        private IEnumerator RunMatchmakingTicker()
        {
            PlayerProfileData profile = PlayerProfileStore.Current;
            int playerTrophies = profile.Trophies;
            var matchRng = new System.Random(System.Guid.NewGuid().GetHashCode());
            int matchedBotTrophies = PlayerProfileRules.RollMatchedBotTrophies(playerTrophies, matchRng);

            RefreshProfileHeader();

            if (_mmCancelButtonObj != null) _mmCancelButtonObj.SetActive(true);
            if (_mmOpponentBorder != null) _mmOpponentBorder.color = TimberCampPalette.MutedBrass;
            if (_mmOpponentCardRect != null) _mmOpponentCardRect.localScale = Vector3.one;
            if (_mmVsRect != null) _mmVsRect.localScale = Vector3.one;
            if (_mmStatusText != null)
            {
                _mmStatusText.color = TimberCampPalette.ParchmentCard;
                _mmStatusText.text = "FINDING OPPONENT...";
            }

            // 8-Ball Pool decelerating slot-reel intervals (fast spin -> slows down -> locks in!)
            float[] tickDurations =
            {
                0.055f, 0.055f, 0.060f, 0.060f, 0.065f, 0.070f,
                0.075f, 0.085f, 0.095f, 0.110f, 0.125f, 0.145f,
                0.175f, 0.215f, 0.265f
            };

            float elapsed = 0f;
            int startOffset = UnityEngine.Random.Range(0, TickerCandidateNames.Length);

            for (int i = 0; i < tickDurations.Length; i++)
            {
                float step = tickDurations[i];
                int nameIdx = (startOffset + i) % TickerCandidateNames.Length;
                int colorIdx = (startOffset + i) % TickerCandidateColors.Length;
                int fakeTrophies = PlayerProfileRules.RollMatchedBotTrophies(playerTrophies, matchRng);

                // Update right slot candidate
                if (_mmOpponentNameText != null)
                {
                    _mmOpponentNameText.text = TickerCandidateNames[nameIdx];
                }
                if (_mmOpponentSubText != null)
                {
                    _mmOpponentSubText.text = $"{fakeTrophies} TR";
                }
                if (_mmOpponentBadgeImg != null)
                {
                    _mmOpponentBadgeImg.color = TimberCampPalette.GetTokenColor(TickerCandidateColors[colorIdx]);
                }

                // Crisp vertical roulette kick on the slot content
                if (_mmReelContentRect != null)
                {
                    if (_reelTween.isAlive) _reelTween.Stop();
                    _mmReelContentRect.anchoredPosition = new Vector2(0f, 34f);
                    _reelTween = Tween.UIAnchoredPositionY(
                        _mmReelContentRect,
                        0f,
                        duration: Mathf.Min(step * 0.85f, 0.14f),
                        ease: Ease.OutCubic);
                }

                // Animated searching dots + elapsed clock
                int dots = (i % 3) + 1;
                if (_mmStatusText != null)
                {
                    _mmStatusText.text = "FINDING OPPONENT" + new string('.', dots);
                }
                if (_mmTimerText != null)
                {
                    int sec = Mathf.FloorToInt(elapsed);
                    _mmTimerText.text = $"0:{sec:00}";
                }

                elapsed += step;
                yield return new WaitForSecondsRealtime(step);
            }

            // LOCK IN: Match bot to player's trophy bracket!
            if (_botController == null)
            {
                _botController = FindAnyObjectByType<BotController>();
            }
            if (_botController != null)
            {
                _botController.SetTrophyRating(matchedBotTrophies);
            }

            if (_mmCancelButtonObj != null) _mmCancelButtonObj.SetActive(false);

            if (_mmOpponentNameText != null) _mmOpponentNameText.text = "PLAYER 2";
            if (_mmOpponentSubText != null) _mmOpponentSubText.text = $"{matchedBotTrophies} TR";
            if (_mmOpponentBadgeImg != null) _mmOpponentBadgeImg.color = P2Color;
            if (_mmOpponentBorder != null) _mmOpponentBorder.color = TimberCampPalette.AmberGold;

            if (_mmStatusText != null)
            {
                _mmStatusText.color = TimberCampPalette.AmberGold;
                _mmStatusText.text = "OPPONENT FOUND!";
            }
            if (_mmTimerText != null)
            {
                _mmTimerText.text = "MATCH STARTING...";
            }

            if (_mmReelContentRect != null)
            {
                if (_reelTween.isAlive) _reelTween.Stop();
                _mmReelContentRect.anchoredPosition = Vector2.zero;
            }

            if (_mmOpponentCardRect != null)
            {
                _mmOpponentCardRect.localScale = new Vector3(1.10f, 1.10f, 1f);
                Tween.Scale(_mmOpponentCardRect, Vector3.one, 0.24f, Ease.OutBack);
            }

            if (_mmVsRect != null)
            {
                if (_vsTween.isAlive) _vsTween.Stop();
                _mmVsRect.localScale = new Vector3(1.26f, 1.26f, 1f);
                _vsTween = Tween.Scale(_mmVsRect, Vector3.one, 0.26f, Ease.OutBack);
            }

            yield return new WaitForSecondsRealtime(0.75f);

            // Transition smoothly into the live board
            if (_menuCanvasGroup != null)
            {
                _menuCanvasGroup.blocksRaycasts = false;
                _menuCanvasGroup.interactable = false;
            }

            if (_boardView != null)
            {
                _boardView.StartMatch();
            }

            _matchmakingCoroutine = null;

            if (_menuCanvasGroup != null)
            {
                _transitionSequence = Sequence.Create()
                    .Group(Tween.Alpha(_menuCanvasGroup, 0f, 0.20f, Ease.OutQuad))
                    .OnComplete(this, menu => menu.HideMenuImmediate());
            }
            else
            {
                HideMenuImmediate();
            }
        }

        private void StartButtonPulse()
        {
            if (_playButtonRect == null)
            {
                return;
            }

            _playButtonRect.localScale = Vector3.one;
            _pulseTween = Tween.Scale(
                _playButtonRect,
                new Vector3(1.028f, 1.028f, 1f),
                duration: 0.90f,
                ease: Ease.InOutSine,
                cycles: -1,
                cycleMode: CycleMode.Yoyo);
        }

        private void BuildMenuCanvas()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _menuCanvasRoot = new GameObject("StartMenuCanvas");
            _menuCanvasRoot.transform.SetParent(transform, false);

            var canvas = _menuCanvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = _menuCanvasRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _menuCanvasRoot.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafePortraitMenuRoot");
            safeGo.transform.SetParent(_menuCanvasRoot.transform, false);
            _safePortraitRoot = safeGo.AddComponent<RectTransform>();
            _menuCanvasGroup = safeGo.AddComponent<CanvasGroup>();

            // Stone tile portrait backdrop behind BOTH the Homepage and Matchmaking Roller screen
            var bgImg = safeGo.AddComponent<Image>();
            if (_homeBackgroundSprite != null)
            {
                bgImg.sprite = _homeBackgroundSprite;
                bgImg.color = Color.white;
                bgImg.preserveAspect = false;
            }
            else
            {
                bgImg.color = HomeBgColor;
            }

            // Subtle dark glaze so light-colored headlines, timers, and VS text stay crisp over stone tiles
            var glazeGo = new GameObject("BackgroundReadabilityGlaze");
            glazeGo.transform.SetParent(_safePortraitRoot, false);
            var glazeRect = glazeGo.AddComponent<RectTransform>();
            glazeRect.anchorMin = Vector2.zero;
            glazeRect.anchorMax = Vector2.one;
            glazeRect.offsetMin = Vector2.zero;
            glazeRect.offsetMax = Vector2.zero;
            var glazeImg = glazeGo.AddComponent<Image>();
            glazeImg.color = new Color32(0x14, 0x1A, 0x1E, 0x42);
            glazeImg.raycastTarget = false;

            // Homepage container
            _homePanelRoot = new GameObject("HomePanel");
            _homePanelRoot.transform.SetParent(_safePortraitRoot, false);
            var homeRect = _homePanelRoot.AddComponent<RectTransform>();
            homeRect.anchorMin = Vector2.zero;
            homeRect.anchorMax = Vector2.one;
            homeRect.offsetMin = Vector2.zero;
            homeRect.offsetMax = Vector2.zero;

            BuildTopHeaderBar(homeRect, font);
            BuildPlayButton(homeRect, font);
            BuildBottomNavDock(homeRect, font);

            // 8-Ball Pool Matchmaking Ticker container
            BuildMatchmakingPanel(font);
            _matchmakingPanelRoot.SetActive(false);
        }

        private void BuildTopHeaderBar(RectTransform parent, Font font)
        {
            var barGo = new GameObject("TopHeaderBar");
            barGo.transform.SetParent(parent, false);
            var barRect = barGo.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0.905f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.offsetMin = Vector2.zero;
            barRect.offsetMax = Vector2.zero;

            var barImg = barGo.AddComponent<Image>();
            barImg.color = TopBarBgColor;

            var trimGo = new GameObject("HeaderBrassTrim");
            trimGo.transform.SetParent(barRect, false);
            var trimRect = trimGo.AddComponent<RectTransform>();
            trimRect.anchorMin = new Vector2(0f, 0f);
            trimRect.anchorMax = new Vector2(1f, 0f);
            trimRect.pivot = new Vector2(0.5f, 0f);
            trimRect.sizeDelta = new Vector2(0f, 4f);
            var trimImg = trimGo.AddComponent<Image>();
            trimImg.color = TimberCampPalette.MutedBrass;

            var profileGo = new GameObject("PlayerProfileChip");
            profileGo.transform.SetParent(barRect, false);
            var profileRect = profileGo.AddComponent<RectTransform>();
            profileRect.anchorMin = new Vector2(0.04f, 0.14f);
            profileRect.anchorMax = new Vector2(0.62f, 0.88f);
            profileRect.offsetMin = Vector2.zero;
            profileRect.offsetMax = Vector2.zero;

            var avatarGo = new GameObject("AvatarBadge");
            avatarGo.transform.SetParent(profileRect, false);
            var avatarRect = avatarGo.AddComponent<RectTransform>();
            avatarRect.anchorMin = new Vector2(0f, 0.5f);
            avatarRect.anchorMax = new Vector2(0f, 0.5f);
            avatarRect.pivot = new Vector2(0f, 0.5f);
            avatarRect.anchoredPosition = Vector2.zero;
            avatarRect.sizeDelta = new Vector2(72f, 72f);

            var avatarImg = avatarGo.AddComponent<Image>();
            avatarImg.sprite = _pipSprite;
            avatarImg.color = P1Color;
            avatarImg.preserveAspect = true;

            var silGo = new GameObject("Silhouette");
            silGo.transform.SetParent(avatarRect, false);
            var silRect = silGo.AddComponent<RectTransform>();
            silRect.anchorMin = new Vector2(0.16f, 0.16f);
            silRect.anchorMax = new Vector2(0.84f, 0.84f);
            silRect.offsetMin = Vector2.zero;
            silRect.offsetMax = Vector2.zero;
            var silImg = silGo.AddComponent<Image>();
            silImg.sprite = _silhouetteSprite;
            silImg.color = InkDarkColor;
            silImg.preserveAspect = true;

            var nameGo = new GameObject("PlayerNameText");
            nameGo.transform.SetParent(profileRect, false);
            var nameRect = nameGo.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0.50f);
            nameRect.anchorMax = new Vector2(1f, 0.98f);
            nameRect.offsetMin = new Vector2(88f, 0f);
            nameRect.offsetMax = Vector2.zero;
            var nameText = nameGo.AddComponent<Text>();
            nameText.font = font;
            nameText.fontSize = 28;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.LowerLeft;
            nameText.color = TimberCampPalette.ParchmentCard;
            nameText.text = "MATCH3 PVP";

            var rankGo = new GameObject("RankSubText");
            rankGo.transform.SetParent(profileRect, false);
            var rankRect = rankGo.AddComponent<RectTransform>();
            rankRect.anchorMin = new Vector2(0f, 0.02f);
            rankRect.anchorMax = new Vector2(1f, 0.48f);
            rankRect.offsetMin = new Vector2(88f, 0f);
            rankRect.offsetMax = Vector2.zero;
            _headerRankSubText = rankGo.AddComponent<Text>();
            _headerRankSubText.font = font;
            _headerRankSubText.fontSize = 19;
            _headerRankSubText.fontStyle = FontStyle.Bold;
            _headerRankSubText.alignment = TextAnchor.UpperLeft;
            _headerRankSubText.color = MutedTextColor;
            _headerRankSubText.text = "ARENA 1  •  0W-0L";

            var pillGo = new GameObject("TrophyPill");
            pillGo.transform.SetParent(barRect, false);
            var pillRect = pillGo.AddComponent<RectTransform>();
            pillRect.anchorMin = new Vector2(0.62f, 0.24f);
            pillRect.anchorMax = new Vector2(0.96f, 0.78f);
            pillRect.offsetMin = Vector2.zero;
            pillRect.offsetMax = Vector2.zero;

            var pillBorder = pillGo.AddComponent<Image>();
            pillBorder.sprite = _cardSprite;
            pillBorder.type = Image.Type.Sliced;
            pillBorder.color = TimberCampPalette.MutedBrass;

            var pillInnerGo = new GameObject("PillInner");
            pillInnerGo.transform.SetParent(pillRect, false);
            var pillInnerRect = pillInnerGo.AddComponent<RectTransform>();
            pillInnerRect.anchorMin = Vector2.zero;
            pillInnerRect.anchorMax = Vector2.one;
            pillInnerRect.offsetMin = new Vector2(4f, 4f);
            pillInnerRect.offsetMax = new Vector2(-4f, -4f);
            var pillInnerImg = pillInnerGo.AddComponent<Image>();
            pillInnerImg.sprite = _cardSprite;
            pillInnerImg.type = Image.Type.Sliced;
            pillInnerImg.color = PanelDarkColor;

            var pillLabelGo = new GameObject("PillLabel");
            pillLabelGo.transform.SetParent(pillInnerRect, false);
            var pillLabelRect = pillLabelGo.AddComponent<RectTransform>();
            pillLabelRect.anchorMin = Vector2.zero;
            pillLabelRect.anchorMax = Vector2.one;
            pillLabelRect.offsetMin = Vector2.zero;
            pillLabelRect.offsetMax = Vector2.zero;
            _headerTrophyPillText = pillLabelGo.AddComponent<Text>();
            _headerTrophyPillText.font = font;
            _headerTrophyPillText.fontSize = 21;
            _headerTrophyPillText.fontStyle = FontStyle.Bold;
            _headerTrophyPillText.alignment = TextAnchor.MiddleCenter;
            _headerTrophyPillText.color = TimberCampPalette.AmberGold;
            _headerTrophyPillText.text = "0 TROPHIES";
        }

        private void BuildPlayButton(RectTransform parent, Font font)
        {
            var btnRootGo = new GameObject("PlayButton");
            btnRootGo.transform.SetParent(parent, false);
            _playButtonRect = btnRootGo.AddComponent<RectTransform>();
            _playButtonRect.anchorMin = new Vector2(0.16f, 0.21f);
            _playButtonRect.anchorMax = new Vector2(0.84f, 0.305f);
            _playButtonRect.offsetMin = Vector2.zero;
            _playButtonRect.offsetMax = Vector2.zero;

            var shadowImg = btnRootGo.AddComponent<Image>();
            shadowImg.sprite = _cardSprite;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = ButtonShadowGold;

            var faceGo = new GameObject("ButtonFace");
            faceGo.transform.SetParent(_playButtonRect, false);
            var faceRect = faceGo.AddComponent<RectTransform>();
            faceRect.anchorMin = Vector2.zero;
            faceRect.anchorMax = Vector2.one;
            faceRect.offsetMin = new Vector2(6f, 14f);
            faceRect.offsetMax = new Vector2(-6f, -6f);

            var faceImg = faceGo.AddComponent<Image>();
            faceImg.sprite = _cardSprite;
            faceImg.type = Image.Type.Sliced;
            faceImg.color = TimberCampPalette.AmberGold;

            var rimGo = new GameObject("TopRimHighlight");
            rimGo.transform.SetParent(faceRect, false);
            var rimRect = rimGo.AddComponent<RectTransform>();
            rimRect.anchorMin = new Vector2(0.04f, 0.80f);
            rimRect.anchorMax = new Vector2(0.96f, 0.94f);
            rimRect.offsetMin = Vector2.zero;
            rimRect.offsetMax = Vector2.zero;
            var rimImg = rimGo.AddComponent<Image>();
            rimImg.sprite = _cardSprite;
            rimImg.type = Image.Type.Sliced;
            rimImg.color = new Color(ButtonHighlightGold.r, ButtonHighlightGold.g, ButtonHighlightGold.b, 0.45f);
            rimImg.raycastTarget = false;

            var btn = btnRootGo.AddComponent<Button>();
            btn.targetGraphic = faceImg;
            btn.onClick.AddListener(HandlePlayClicked);

            var labelGo = new GameObject("PlayLabel");
            labelGo.transform.SetParent(faceRect, false);
            var labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var labelText = labelGo.AddComponent<Text>();
            labelText.font = font;
            labelText.fontSize = 52;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = Color.white;
            labelText.text = "PLAY";

            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = OutlineBlack;
            outline.effectDistance = new Vector2(3f, -3f);

            var shadow = labelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color32(0x4A, 0x2C, 0x08, 0xCC);
            shadow.effectDistance = new Vector2(0f, -4f);
        }

        private void BuildBottomNavDock(RectTransform parent, Font font)
        {
            var navGo = new GameObject("BottomNavDock");
            navGo.transform.SetParent(parent, false);
            var navRect = navGo.AddComponent<RectTransform>();
            navRect.anchorMin = new Vector2(0f, 0f);
            navRect.anchorMax = new Vector2(1f, 0.095f);
            navRect.offsetMin = Vector2.zero;
            navRect.offsetMax = Vector2.zero;

            var navImg = navGo.AddComponent<Image>();
            navImg.color = NavBarBgColor;

            var lineGo = new GameObject("NavTopLine");
            lineGo.transform.SetParent(navRect, false);
            var lineRect = lineGo.AddComponent<RectTransform>();
            lineRect.anchorMin = new Vector2(0f, 1f);
            lineRect.anchorMax = new Vector2(1f, 1f);
            lineRect.pivot = new Vector2(0.5f, 1f);
            lineRect.sizeDelta = new Vector2(0f, 4f);
            var lineImg = lineGo.AddComponent<Image>();
            lineImg.color = TimberCampPalette.MutedBrass;

            var rowGo = new GameObject("NavTabsRow");
            rowGo.transform.SetParent(navRect, false);
            var rowRect = rowGo.AddComponent<RectTransform>();
            rowRect.anchorMin = Vector2.zero;
            rowRect.anchorMax = Vector2.one;
            rowRect.offsetMin = new Vector2(14f, 10f);
            rowRect.offsetMax = new Vector2(-14f, -12f);

            var rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 10f;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;

            BuildNavTab(rowRect, "BOOSTERS", isActive: false, font);
            BuildNavTab(rowRect, "BATTLE", isActive: true, font);
            BuildNavTab(rowRect, "ARENAS", isActive: false, font);
        }

        private void BuildNavTab(RectTransform parent, string label, bool isActive, Font font)
        {
            var tabGo = new GameObject("Tab_" + label);
            tabGo.transform.SetParent(parent, false);
            var tabImg = tabGo.AddComponent<Image>();
            tabImg.sprite = _cardSprite;
            tabImg.type = Image.Type.Sliced;
            tabImg.color = isActive ? NavTabActiveColor : NavTabIdleColor;

            if (isActive)
            {
                var accentGo = new GameObject("ActiveBar");
                accentGo.transform.SetParent(tabGo.transform, false);
                var accentRect = accentGo.AddComponent<RectTransform>();
                accentRect.anchorMin = new Vector2(0.15f, 0.88f);
                accentRect.anchorMax = new Vector2(0.85f, 0.96f);
                accentRect.offsetMin = Vector2.zero;
                accentRect.offsetMax = Vector2.zero;
                var accentImg = accentGo.AddComponent<Image>();
                accentImg.color = TimberCampPalette.AmberGold;
            }

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(tabGo.transform, false);
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = isActive ? 25 : 21;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = isActive ? TimberCampPalette.AmberGold : MutedTextColor;
            txt.text = label;
        }

        private void BuildMatchmakingPanel(Font font)
        {
            _matchmakingPanelRoot = new GameObject("MatchmakingTickerPanel");
            _matchmakingPanelRoot.transform.SetParent(_safePortraitRoot, false);
            var mmRect = _matchmakingPanelRoot.AddComponent<RectTransform>();
            mmRect.anchorMin = Vector2.zero;
            mmRect.anchorMax = Vector2.one;
            mmRect.offsetMin = Vector2.zero;
            mmRect.offsetMax = Vector2.zero;

            // Top Arena Banner Tag
            var arenaGo = new GameObject("MatchmakingArenaTag");
            arenaGo.transform.SetParent(mmRect, false);
            var arenaRect = arenaGo.AddComponent<RectTransform>();
            arenaRect.anchorMin = new Vector2(0.22f, 0.84f);
            arenaRect.anchorMax = new Vector2(0.78f, 0.895f);
            arenaRect.offsetMin = Vector2.zero;
            arenaRect.offsetMax = Vector2.zero;

            var arenaBorder = arenaGo.AddComponent<Image>();
            arenaBorder.sprite = _cardSprite;
            arenaBorder.type = Image.Type.Sliced;
            arenaBorder.color = TimberCampPalette.MutedBrass;

            var arenaInnerGo = new GameObject("Inner");
            arenaInnerGo.transform.SetParent(arenaRect, false);
            var arenaInnerRect = arenaInnerGo.AddComponent<RectTransform>();
            arenaInnerRect.anchorMin = Vector2.zero;
            arenaInnerRect.anchorMax = Vector2.one;
            arenaInnerRect.offsetMin = new Vector2(4f, 4f);
            arenaInnerRect.offsetMax = new Vector2(-4f, -4f);
            var arenaInnerImg = arenaInnerGo.AddComponent<Image>();
            arenaInnerImg.sprite = _cardSprite;
            arenaInnerImg.type = Image.Type.Sliced;
            arenaInnerImg.color = PanelDarkColor;

            var arenaLabelGo = new GameObject("Label");
            arenaLabelGo.transform.SetParent(arenaInnerRect, false);
            var arenaLabelRect = arenaLabelGo.AddComponent<RectTransform>();
            arenaLabelRect.anchorMin = Vector2.zero;
            arenaLabelRect.anchorMax = Vector2.one;
            arenaLabelRect.offsetMin = Vector2.zero;
            arenaLabelRect.offsetMax = Vector2.zero;
            _mmArenaTagText = arenaLabelGo.AddComponent<Text>();
            _mmArenaTagText.font = font;
            _mmArenaTagText.fontSize = 24;
            _mmArenaTagText.fontStyle = FontStyle.Bold;
            _mmArenaTagText.alignment = TextAnchor.MiddleCenter;
            _mmArenaTagText.color = TimberCampPalette.AmberGold;
            _mmArenaTagText.text = "ARENA 1  •  TIMBER CAMP";

            // Status Headline ("FINDING OPPONENT..." -> "OPPONENT FOUND!")
            var statusGo = new GameObject("StatusHeadline");
            statusGo.transform.SetParent(mmRect, false);
            var statusRect = statusGo.AddComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(0.06f, 0.745f);
            statusRect.anchorMax = new Vector2(0.94f, 0.815f);
            statusRect.offsetMin = Vector2.zero;
            statusRect.offsetMax = Vector2.zero;

            _mmStatusText = statusGo.AddComponent<Text>();
            _mmStatusText.font = font;
            _mmStatusText.fontSize = 38;
            _mmStatusText.fontStyle = FontStyle.Bold;
            _mmStatusText.alignment = TextAnchor.MiddleCenter;
            _mmStatusText.color = TimberCampPalette.ParchmentCard;
            _mmStatusText.text = "FINDING OPPONENT...";

            var statusOutline = statusGo.AddComponent<Outline>();
            statusOutline.effectColor = OutlineBlack;
            statusOutline.effectDistance = new Vector2(2.5f, -2.5f);

            // Elapsed Timer Subtitle
            var timerGo = new GameObject("SearchTimer");
            timerGo.transform.SetParent(mmRect, false);
            var timerRect = timerGo.AddComponent<RectTransform>();
            timerRect.anchorMin = new Vector2(0.10f, 0.695f);
            timerRect.anchorMax = new Vector2(0.90f, 0.74f);
            timerRect.offsetMin = Vector2.zero;
            timerRect.offsetMax = Vector2.zero;

            _mmTimerText = timerGo.AddComponent<Text>();
            _mmTimerText.font = font;
            _mmTimerText.fontSize = 24;
            _mmTimerText.fontStyle = FontStyle.Bold;
            _mmTimerText.alignment = TextAnchor.MiddleCenter;
            _mmTimerText.color = MutedTextColor;
            _mmTimerText.text = "0:00";

            // 8-Ball Pool Head-to-Head Stage (Player 1 Left | VS | Spinning Opponent Right)
            // Left Player 1 Card (0.05 -> 0.43)
            BuildLockedPlayerCard(mmRect, font);

            // Center VS Medallion (0.43 -> 0.57)
            var vsGo = new GameObject("VsMedallion");
            vsGo.transform.SetParent(mmRect, false);
            _mmVsRect = vsGo.AddComponent<RectTransform>();
            _mmVsRect.anchorMin = new Vector2(0.43f, 0.485f);
            _mmVsRect.anchorMax = new Vector2(0.57f, 0.575f);
            _mmVsRect.offsetMin = Vector2.zero;
            _mmVsRect.offsetMax = Vector2.zero;

            var vsText = vsGo.AddComponent<Text>();
            vsText.font = font;
            vsText.fontSize = 44;
            vsText.fontStyle = FontStyle.Bold;
            vsText.alignment = TextAnchor.MiddleCenter;
            vsText.color = TimberCampPalette.AmberGold;
            vsText.text = "VS";
            var vsOutline = vsGo.AddComponent<Outline>();
            vsOutline.effectColor = OutlineBlack;
            vsOutline.effectDistance = new Vector2(3f, -3f);

            // Right Opponent Roulette Ticker Card (0.57 -> 0.95)
            BuildOpponentTickerCard(mmRect, font);

            // Cancel Button at bottom (disappears once Opponent Found)
            _mmCancelButtonObj = new GameObject("CancelMatchmakingButton");
            _mmCancelButtonObj.transform.SetParent(mmRect, false);
            var cancelRect = _mmCancelButtonObj.AddComponent<RectTransform>();
            cancelRect.anchorMin = new Vector2(0.24f, 0.16f);
            cancelRect.anchorMax = new Vector2(0.76f, 0.235f);
            cancelRect.offsetMin = Vector2.zero;
            cancelRect.offsetMax = Vector2.zero;

            var cancelShadow = _mmCancelButtonObj.AddComponent<Image>();
            cancelShadow.sprite = _cardSprite;
            cancelShadow.type = Image.Type.Sliced;
            cancelShadow.color = CancelShadowColor;

            var cancelFaceGo = new GameObject("Face");
            cancelFaceGo.transform.SetParent(cancelRect, false);
            var cancelFaceRect = cancelFaceGo.AddComponent<RectTransform>();
            cancelFaceRect.anchorMin = Vector2.zero;
            cancelFaceRect.anchorMax = Vector2.one;
            cancelFaceRect.offsetMin = new Vector2(5f, 10f);
            cancelFaceRect.offsetMax = new Vector2(-5f, -4f);

            var cancelFaceImg = cancelFaceGo.AddComponent<Image>();
            cancelFaceImg.sprite = _cardSprite;
            cancelFaceImg.type = Image.Type.Sliced;
            cancelFaceImg.color = CancelFaceColor;

            var cancelBtn = _mmCancelButtonObj.AddComponent<Button>();
            cancelBtn.targetGraphic = cancelFaceImg;
            cancelBtn.onClick.AddListener(HandleCancelMatchmakingClicked);

            var cancelLblGo = new GameObject("Label");
            cancelLblGo.transform.SetParent(cancelFaceRect, false);
            var cancelLblRect = cancelLblGo.AddComponent<RectTransform>();
            cancelLblRect.anchorMin = Vector2.zero;
            cancelLblRect.anchorMax = Vector2.one;
            cancelLblRect.offsetMin = Vector2.zero;
            cancelLblRect.offsetMax = Vector2.zero;
            var cancelLbl = cancelLblGo.AddComponent<Text>();
            cancelLbl.font = font;
            cancelLbl.fontSize = 30;
            cancelLbl.fontStyle = FontStyle.Bold;
            cancelLbl.alignment = TextAnchor.MiddleCenter;
            cancelLbl.color = Color.white;
            cancelLbl.text = "CANCEL";
        }

        private void BuildLockedPlayerCard(RectTransform parent, Font font)
        {
            var cardGo = new GameObject("LocalPlayerSlot");
            cardGo.transform.SetParent(parent, false);
            var cardRect = cardGo.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.05f, 0.40f);
            cardRect.anchorMax = new Vector2(0.43f, 0.65f);
            cardRect.offsetMin = Vector2.zero;
            cardRect.offsetMax = Vector2.zero;

            var borderImg = cardGo.AddComponent<Image>();
            borderImg.sprite = _cardSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.color = P1Color;

            var innerGo = new GameObject("Inner");
            innerGo.transform.SetParent(cardRect, false);
            var innerRect = innerGo.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(6f, 6f);
            innerRect.offsetMax = new Vector2(-6f, -6f);
            var innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = _cardSprite;
            innerImg.type = Image.Type.Sliced;
            innerImg.color = SlotWellColor;

            var badgeGo = new GameObject("P1Badge");
            badgeGo.transform.SetParent(innerRect, false);
            var badgeRect = badgeGo.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.5f, 0.64f);
            badgeRect.anchorMax = new Vector2(0.5f, 0.64f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.sizeDelta = new Vector2(104f, 104f);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = _pipSprite;
            badgeImg.color = P1Color;
            badgeImg.preserveAspect = true;

            var silGo = new GameObject("Silhouette");
            silGo.transform.SetParent(badgeRect, false);
            var silRect = silGo.AddComponent<RectTransform>();
            silRect.anchorMin = new Vector2(0.16f, 0.16f);
            silRect.anchorMax = new Vector2(0.84f, 0.84f);
            silRect.offsetMin = Vector2.zero;
            silRect.offsetMax = Vector2.zero;
            var silImg = silGo.AddComponent<Image>();
            silImg.sprite = _silhouetteSprite;
            silImg.color = InkDarkColor;
            silImg.preserveAspect = true;

            var nameGo = new GameObject("Name");
            nameGo.transform.SetParent(innerRect, false);
            var nameRect = nameGo.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.05f, 0.24f);
            nameRect.anchorMax = new Vector2(0.95f, 0.40f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;
            var nameTxt = nameGo.AddComponent<Text>();
            nameTxt.font = font;
            nameTxt.fontSize = 28;
            nameTxt.fontStyle = FontStyle.Bold;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.color = TimberCampPalette.ParchmentCard;
            nameTxt.text = "PLAYER 1";

            var subGo = new GameObject("Sub");
            subGo.transform.SetParent(innerRect, false);
            var subRect = subGo.AddComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0.05f, 0.08f);
            subRect.anchorMax = new Vector2(0.95f, 0.22f);
            subRect.offsetMin = Vector2.zero;
            subRect.offsetMax = Vector2.zero;
            _mmLocalTrophyText = subGo.AddComponent<Text>();
            _mmLocalTrophyText.font = font;
            _mmLocalTrophyText.fontSize = 20;
            _mmLocalTrophyText.fontStyle = FontStyle.Bold;
            _mmLocalTrophyText.alignment = TextAnchor.MiddleCenter;
            _mmLocalTrophyText.color = P1Color;
            _mmLocalTrophyText.text = "0 TR";
        }

        private void BuildOpponentTickerCard(RectTransform parent, Font font)
        {
            var cardGo = new GameObject("OpponentTickerSlot");
            cardGo.transform.SetParent(parent, false);
            _mmOpponentCardRect = cardGo.AddComponent<RectTransform>();
            _mmOpponentCardRect.anchorMin = new Vector2(0.57f, 0.40f);
            _mmOpponentCardRect.anchorMax = new Vector2(0.95f, 0.65f);
            _mmOpponentCardRect.offsetMin = Vector2.zero;
            _mmOpponentCardRect.offsetMax = Vector2.zero;

            _mmOpponentBorder = cardGo.AddComponent<Image>();
            _mmOpponentBorder.sprite = _cardSprite;
            _mmOpponentBorder.type = Image.Type.Sliced;
            _mmOpponentBorder.color = TimberCampPalette.MutedBrass;

            // Masked inner reel well (clips the vertical roulette scroll cleanly!)
            var wellGo = new GameObject("ReelWell");
            wellGo.transform.SetParent(_mmOpponentCardRect, false);
            var wellRect = wellGo.AddComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(6f, 6f);
            wellRect.offsetMax = new Vector2(-6f, -6f);
            var wellImg = wellGo.AddComponent<Image>();
            wellImg.sprite = _cardSprite;
            wellImg.type = Image.Type.Sliced;
            wellImg.color = SlotWellColor;
            wellGo.AddComponent<RectMask2D>();

            var reelContentGo = new GameObject("ReelContent");
            reelContentGo.transform.SetParent(wellRect, false);
            _mmReelContentRect = reelContentGo.AddComponent<RectTransform>();
            _mmReelContentRect.anchorMin = Vector2.zero;
            _mmReelContentRect.anchorMax = Vector2.one;
            _mmReelContentRect.offsetMin = Vector2.zero;
            _mmReelContentRect.offsetMax = Vector2.zero;

            var badgeGo = new GameObject("OpponentBadge");
            badgeGo.transform.SetParent(_mmReelContentRect, false);
            var badgeRect = badgeGo.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.5f, 0.64f);
            badgeRect.anchorMax = new Vector2(0.5f, 0.64f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.sizeDelta = new Vector2(104f, 104f);
            _mmOpponentBadgeImg = badgeGo.AddComponent<Image>();
            _mmOpponentBadgeImg.sprite = _pipSprite;
            _mmOpponentBadgeImg.color = P2Color;
            _mmOpponentBadgeImg.preserveAspect = true;

            var silGo = new GameObject("Silhouette");
            silGo.transform.SetParent(badgeRect, false);
            var silRect = silGo.AddComponent<RectTransform>();
            silRect.anchorMin = new Vector2(0.16f, 0.16f);
            silRect.anchorMax = new Vector2(0.84f, 0.84f);
            silRect.offsetMin = Vector2.zero;
            silRect.offsetMax = Vector2.zero;
            var silImg = silGo.AddComponent<Image>();
            silImg.sprite = _silhouetteSprite;
            silImg.color = InkDarkColor;
            silImg.preserveAspect = true;

            var nameGo = new GameObject("OpponentName");
            nameGo.transform.SetParent(_mmReelContentRect, false);
            var nameRect = nameGo.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.05f, 0.24f);
            nameRect.anchorMax = new Vector2(0.95f, 0.40f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;
            _mmOpponentNameText = nameGo.AddComponent<Text>();
            _mmOpponentNameText.font = font;
            _mmOpponentNameText.fontSize = 28;
            _mmOpponentNameText.fontStyle = FontStyle.Bold;
            _mmOpponentNameText.alignment = TextAnchor.MiddleCenter;
            _mmOpponentNameText.color = TimberCampPalette.ParchmentCard;
            _mmOpponentNameText.text = "SEARCHING";

            var subGo = new GameObject("OpponentSub");
            subGo.transform.SetParent(_mmReelContentRect, false);
            var subRect = subGo.AddComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0.05f, 0.08f);
            subRect.anchorMax = new Vector2(0.95f, 0.22f);
            subRect.offsetMin = Vector2.zero;
            subRect.offsetMax = Vector2.zero;
            _mmOpponentSubText = subGo.AddComponent<Text>();
            _mmOpponentSubText.font = font;
            _mmOpponentSubText.fontSize = 20;
            _mmOpponentSubText.fontStyle = FontStyle.Bold;
            _mmOpponentSubText.alignment = TextAnchor.MiddleCenter;
            _mmOpponentSubText.color = P2Color;
            _mmOpponentSubText.text = "ARENA 1";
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

        private void OnDisable()
        {
            if (_boardView != null)
            {
                _boardView.OnReturnToMenuRequested -= ShowMenu;
            }

            StopMatchmakingAndTweens();
        }

        private void OnDestroy()
        {
            StopMatchmakingAndTweens();
        }

        private void StopMatchmakingAndTweens()
        {
            if (_matchmakingCoroutine != null)
            {
                StopCoroutine(_matchmakingCoroutine);
                _matchmakingCoroutine = null;
            }

            if (_pulseTween.isAlive) _pulseTween.Stop();
            if (_reelTween.isAlive) _reelTween.Stop();
            if (_vsTween.isAlive) _vsTween.Stop();
            if (_transitionSequence.isAlive) _transitionSequence.Stop();
        }
    }
}
