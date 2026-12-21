using System.Collections.Generic;
using Match3PvP.Core;
using PrimeTween;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Renders the Timber Camp recessed 8x8 board and pooled TileViews from a headless Core/ BoardState.
    /// Zero match/turn rule authority lives here.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const int FrameSortingOrder = 0;
        private const int CellSortingOrder = 2;
        private const float CellSize = 1.0f;
        private const float CellVisualFill = 0.94f;
        // Token PNGs have ~13.6% outer padding built in; at 0.98x cell size, each token fills ~75% of its 0.94 walnut cell (~12% clean margin all around).
        private const float TokenScaleFactor = 0.98f;
        // Inner walnut well of slim BoardFrame_TimberCamp.png occupies 952 / 1024 of the sprite width.
        private const float FrameInnerWellRatio = 952f / 1024f;
        private const float FrameInnerGutter = 0.16f;

        [Header("Board Initialization")]
        [SerializeField] private int _debugSeed = 12345;
        [SerializeField] private bool _lockSeedForDebugging = false;
        [SerializeField] private bool _waitForStartMenu = true;
        [SerializeField] private bool _showTokens = true;
        [SerializeField] private bool _highContrastTokens = false;

        [Header("Timber Camp Sprites")]
        [Tooltip("Indexed by TokenColor: 0=Blue, 1=Red, 2=Green, 3=Yellow, 4=Purple, 5=Orange.")]
        [SerializeField] private Sprite[] _tokenSprites = new Sprite[BoardConstants.ColorCount];
        [Tooltip("Indexed by SpecialType: 1=LineHorizontal, 2=LineVertical, 3=Bomb, 4=Bolt.")]
        [SerializeField] private Sprite[] _specialBadgeSprites = new Sprite[5];
        [SerializeField] private Sprite _cellSprite;
        [SerializeField] private Sprite _boardFrameSprite;
        [SerializeField] private Sprite _tileHighlightSprite;
        [SerializeField] private Sprite _solidSquareSprite;
        [SerializeField] private Sprite _shockwaveRingSprite;
        [SerializeField] private Sprite _blastDiscSprite;

        [Header("Camera Framing")]
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private float _horizontalPaddingCells = 0.45f;
        [SerializeField] private float _verticalPaddingCells = 1.50f;

        private readonly Dictionary<int, TileView> _activeTilesById = new Dictionary<int, TileView>(64);
        private readonly TileView[,] _gridViews = new TileView[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
        private readonly SpriteRenderer[,] _cellRenderers = new SpriteRenderer[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
        private readonly Color[,] _cellBaseColors = new Color[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
        private readonly Sequence[,] _cellFlashSequences = new Sequence[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
        private readonly Stack<TileView> _tilePool = new Stack<TileView>(24);

        private BoardState _boardState;
        private AnimationQueue _animationQueue;
        private EffectsView _effectsView;
        private AudioView _audioView;
        private Transform _boardContentRoot;
        private Transform _cellsRoot;
        private Transform _tilesRoot;
        private Vector3 _boardVisualOffset;
        private int _matchCounter;

        public BoardState BoardState => _boardState;
        public AnimationQueue AnimationQueue => _animationQueue;
        public EffectsView EffectsView => _effectsView;
        public AudioView AudioView => _audioView;
        public float CellWorldSize => CellSize;
        public float FrameWorldSize => (BoardConstants.BoardWidth * CellSize + FrameInnerGutter) / FrameInnerWellRatio;
        public bool IsAnimating => _animationQueue != null && _animationQueue.IsAnimating;
        public bool IsMatchActive { get; private set; }
        public BoosterId TargetingBooster { get; private set; } = BoosterId.None;
        public LineDirection TargetingDirection { get; private set; } = LineDirection.Horizontal;
        public float TurnTimeRemaining { get; private set; } = BoardConstants.TurnDurationSeconds;
        public int LastMoveCascadeDepth { get; private set; }
        public bool LastMoveHadSpecialCombo { get; private set; }

        public event System.Action<BoardState> OnBoardInitialized;
        public event System.Action OnTargetingStateChanged;
        public event System.Action OnReturnToMenuRequested;

        public void SetTurnTimeRemaining(float seconds)
        {
            TurnTimeRemaining = Mathf.Max(0f, seconds);
        }

        private void Awake()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }

            _animationQueue = GetComponent<AnimationQueue>();
            if (_animationQueue == null)
            {
                _animationQueue = gameObject.AddComponent<AnimationQueue>();
            }
            _animationQueue.Initialize(this);

            BuildBoardVisuals();
            PrewarmTilePool(BoardConstants.BoardWidth * BoardConstants.BoardHeight + 24);

            _effectsView = GetComponent<EffectsView>();
            if (_effectsView == null)
            {
                _effectsView = gameObject.AddComponent<EffectsView>();
            }
            _effectsView.Initialize(this, _boardContentRoot, _solidSquareSprite, _shockwaveRingSprite, _blastDiscSprite);

            _audioView = GetComponent<AudioView>();
            if (_audioView == null)
            {
                _audioView = gameObject.AddComponent<AudioView>();
            }

            // Let MobileViewportFrame own camera framing when present on the same root.
            if (GetComponent<MobileViewportFrame>() == null)
            {
                ConfigureCameraBackdrop();
            }
        }

        /// <summary>
        /// Shifts the visual board root (frame, cells, and tiles) inside the mobile viewport container.
        /// </summary>
        public void SetBoardVisualOffset(Vector3 localOffset)
        {
            _boardVisualOffset = localOffset;
            if (_boardContentRoot != null)
            {
                _boardContentRoot.localPosition = localOffset;
            }
        }

        private void Start()
        {
            int activeSeed = _lockSeedForDebugging ? _debugSeed : GenerateFreshSeed();
            IsMatchActive = !_waitForStartMenu;
            InitializeFromCore(new BoardState(activeSeed, isPvP: !IsBotMatchActive()));
        }

        /// <summary>
        /// Starts a fresh match from the pre-match Start Screen, activating input and the turn timer.
        /// </summary>
        public void StartMatch()
        {
            IsMatchActive = true;
            RestartMatch();
        }

        /// <summary>
        /// Pauses active gameplay and signals StartMenuView to reopen.
        /// </summary>
        public void ReturnToStartMenu()
        {
            IsMatchActive = false;
            CancelBoosterTargeting();
            if (_animationQueue != null)
            {
                _animationQueue.StopPlayback();
            }

            OnReturnToMenuRequested?.Invoke();
        }

        /// <summary>
        /// Renders a fresh BoardState snapshot into the pooled 8x8 grid.
        /// </summary>
        public void InitializeFromCore(BoardState boardState)
        {
            _boardState = boardState;
            LastMoveCascadeDepth = 0;
            LastMoveHadSpecialCombo = false;
            TurnTimeRemaining = BoardConstants.TurnDurationSeconds;
            CancelBoosterTargeting();
            StopAllCellFlashes();
            ReleaseAllActiveTiles();
            if (_audioView != null)
            {
                _audioView.ResetMatchAudioState();
                if (_boardState != null)
                {
                    _audioView.PlayTurnSwitchIfChanged(_boardState.Turn.ActivePlayerIndex);
                }
            }

            if (!_showTokens)
            {
                return;
            }

            TileData[,] snapshot = _boardState.CreateSnapshot();
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    SpawnTileView(snapshot[x, y], x, y);
                }
            }

            OnBoardInitialized?.Invoke(_boardState);
        }

        /// <summary>
        /// Starts a brand-new 3-round match using a fresh deterministic seed on the pooled tiles.
        /// </summary>
        public void RestartMatch()
        {
            if (_animationQueue != null)
            {
                _animationQueue.StopPlayback();
            }

            _matchCounter++;
            int nextSeed = _lockSeedForDebugging
                ? _debugSeed + _matchCounter
                : GenerateFreshSeed();
            InitializeFromCore(new BoardState(nextSeed, isPvP: !IsBotMatchActive()));
        }

        private bool IsBotMatchActive()
        {
            BotController bot = GetComponent<BotController>();
            if (bot == null)
            {
                bot = FindAnyObjectByType<BotController>();
            }

            return bot != null && bot.IsBotEnabled;
        }

        private static int GenerateFreshSeed()
        {
            // Seed is generated outside Core/ so BoardState remains 100% deterministic for any given seed.
            return System.Guid.NewGuid().GetHashCode();
        }

        /// <summary>
        /// Forces the current turn to end when the 30s turn clock expires.
        /// Ignored while an animation sequence is running so players are never timed out mid-cascade.
        /// </summary>
        public bool TriggerTurnTimeout()
        {
            if (!IsMatchActive || _boardState == null || IsAnimating || _boardState.Turn.IsMatchOver)
            {
                return false;
            }

            List<BoardEvent> events = _boardState.ForceTimeoutTurn();
            if (events.Count == 0)
            {
                return false;
            }

            _animationQueue.PlayEvents(events);
            return true;
        }

        public void SetBoosterTargeting(BoosterId id, LineDirection direction)
        {
            if (_boardState == null || IsAnimating || _boardState.Turn.IsMatchOver)
            {
                return;
            }

            if (id != BoosterId.None && !_boardState.Turn.IsBoosterReady(_boardState.Turn.ActivePlayerIndex, id))
            {
                return;
            }

            TargetingBooster = id;
            TargetingDirection = direction;
            OnTargetingStateChanged?.Invoke();
        }

        public void ToggleTargetingDirection()
        {
            if (TargetingBooster != BoosterId.LineSweeper)
            {
                return;
            }

            TargetingDirection = TargetingDirection == LineDirection.Horizontal
                ? LineDirection.Vertical
                : LineDirection.Horizontal;
            OnTargetingStateChanged?.Invoke();
        }

        public void CancelBoosterTargeting()
        {
            if (TargetingBooster == BoosterId.None)
            {
                return;
            }

            TargetingBooster = BoosterId.None;
            OnTargetingStateChanged?.Invoke();
        }

        /// <summary>
        /// Submits a BoosterCommand to Core/ and plays the resulting BoardEvent list via AnimationQueue.
        /// Locks input via AnimationQueue until playback settles.
        /// </summary>
        public bool TrySubmitBooster(BoosterCommand command)
        {
            if (!IsMatchActive || _boardState == null || IsAnimating || _boardState.Turn.IsMatchOver)
            {
                return false;
            }

            List<BoardEvent> events = _boardState.TryFireBooster(command);
            CancelBoosterTargeting();
            if (events.Count == 0)
            {
                return false;
            }

            RecordMoveComplexity(events);
            _animationQueue.PlayEvents(events);
            return true;
        }

        /// <summary>
        /// Submits a player swap to Core/ and plays the resulting BoardEvent list via AnimationQueue.
        /// Ignored while an animation sequence is already running or after the match has ended.
        /// </summary>
        public bool TrySubmitSwap(int x1, int y1, int x2, int y2)
        {
            if (!IsMatchActive || _boardState == null || IsAnimating || _boardState.Turn.IsMatchOver)
            {
                return false;
            }

            List<BoardEvent> events = _boardState.TrySwap(x1, y1, x2, y2);
            if (events.Count == 0)
            {
                return false;
            }

            RecordMoveComplexity(events);
            _animationQueue.PlayEvents(events);
            return true;
        }

        private void RecordMoveComplexity(List<BoardEvent> events)
        {
            int maxCascade = 0;
            bool hadSpecialCombo = false;
            int specialTriggers = 0;

            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is ClearEvent clear && clear.CascadeStep > maxCascade)
                {
                    maxCascade = clear.CascadeStep;
                }
                else if (events[i] is SpecialCombineEvent)
                {
                    hadSpecialCombo = true;
                }
                else if (events[i] is SpecialTriggeredEvent)
                {
                    specialTriggers++;
                }
            }

            LastMoveCascadeDepth = maxCascade;
            LastMoveHadSpecialCombo = hadSpecialCombo || specialTriggers >= 2;
        }

        /// <summary>
        /// Converts a world-space pointer position to canonical (x, y) grid coordinates.
        /// Returns false if outside the 8x8 grid.
        /// </summary>
        public bool TryWorldToGrid(Vector3 worldPos, out int x, out int y)
        {
            Vector3 localPos = _boardContentRoot != null
                ? _boardContentRoot.InverseTransformPoint(worldPos)
                : transform.InverseTransformPoint(worldPos);

            float halfWidth = (BoardConstants.BoardWidth - 1) * 0.5f * CellSize;
            float halfHeight = (BoardConstants.BoardHeight - 1) * 0.5f * CellSize;

            x = Mathf.RoundToInt((localPos.x + halfWidth) / CellSize);
            y = Mathf.RoundToInt((localPos.y + halfHeight) / CellSize);

            if (!BoardState.IsInBounds(x, y))
            {
                return false;
            }

            // Ensure pointer actually landed inside the cell bounds (not out on the wood frame).
            Vector3 cellCenter = GridToLocalPosition(x, y);
            return Mathf.Abs(localPos.x - cellCenter.x) <= CellSize * 0.5f
                && Mathf.Abs(localPos.y - cellCenter.y) <= CellSize * 0.5f;
        }

        public TileView GetTileViewAt(int x, int y)
        {
            if (!BoardState.IsInBounds(x, y))
            {
                return null;
            }

            return _gridViews[x, y];
        }

        public TileView GetTileViewById(int tileId)
        {
            _activeTilesById.TryGetValue(tileId, out TileView view);
            return view;
        }

        /// <summary>
        /// Updates the visual grid lookup when two adjacent tiles swap places.
        /// </summary>
        public void SwapGridViews(int x1, int y1, int x2, int y2)
        {
            TileView a = _gridViews[x1, y1];
            TileView b = _gridViews[x2, y2];
            _gridViews[x1, y1] = b;
            _gridViews[x2, y2] = a;

            if (a != null) a.SetGridCoordinates(x2, y2);
            if (b != null) b.SetGridCoordinates(x1, y1);
        }

        /// <summary>
        /// Releases a cleared tile view back to the pool.
        /// </summary>
        public void ReleaseTileAt(int x, int y)
        {
            if (!BoardState.IsInBounds(x, y))
            {
                return;
            }

            TileView tileView = _gridViews[x, y];
            if (tileView == null)
            {
                return;
            }

            _gridViews[x, y] = null;
            _activeTilesById.Remove(tileView.TileId);
            tileView.StopActiveTweens();
            tileView.gameObject.SetActive(false);
            _tilePool.Push(tileView);
        }

        /// <summary>
        /// Spawns a newly forged special TileView at (x, y) from the pool for SpecialForgedEvent playback.
        /// </summary>
        public TileView SpawnForgedSpecialView(int x, int y, int tileId, TokenColor color, SpecialType special)
        {
            if (BoardState.IsInBounds(x, y) && _gridViews[x, y] != null)
            {
                ReleaseTileAt(x, y);
            }

            TileView tileView = _tilePool.Count > 0
                ? _tilePool.Pop()
                : CreateTileViewInstance(_activeTilesById.Count);

            tileView.transform.localPosition = GridToLocalPosition(x, y);
            tileView.Bind(
                new TileData(tileId, color, special),
                x,
                y,
                GetTokenSprite(color),
                GetSpecialBadgeSprite(special),
                _highContrastTokens);

            _activeTilesById[tileId] = tileView;
            if (BoardState.IsInBounds(x, y))
            {
                _gridViews[x, y] = tileView;
            }

            return tileView;
        }

        /// <summary>
        /// Moves an existing surviving tile view or spawns a pooled refill tile above the board
        /// so AnimationQueue can drop it smoothly into (toX, toY).
        /// </summary>
        public TileView PrepareDropTileView(
            int fromX,
            int fromY,
            int toX,
            int toY,
            int tileId,
            TokenColor color,
            SpecialType special)
        {
            TileView tileView;
            if (fromY >= BoardConstants.BoardHeight)
            {
                tileView = _tilePool.Count > 0
                    ? _tilePool.Pop()
                    : CreateTileViewInstance(_activeTilesById.Count);

                tileView.transform.localPosition = GridToLocalPosition(fromX, fromY);
                tileView.Bind(
                    new TileData(tileId, color, special),
                    toX,
                    toY,
                    GetTokenSprite(color),
                    GetSpecialBadgeSprite(special),
                    _highContrastTokens);
                _activeTilesById[tileId] = tileView;
            }
            else
            {
                if (!_activeTilesById.TryGetValue(tileId, out tileView) || tileView == null)
                {
                    tileView = _gridViews[fromX, fromY];
                }

                if (BoardState.IsInBounds(fromX, fromY) && _gridViews[fromX, fromY] == tileView)
                {
                    _gridViews[fromX, fromY] = null;
                }

                if (tileView != null)
                {
                    tileView.SetGridCoordinates(toX, toY);
                }
            }

            if (tileView != null && BoardState.IsInBounds(toX, toY))
            {
                _gridViews[toX, toY] = tileView;
            }

            return tileView;
        }

        /// <summary>
        /// Rebinds all 64 tiles after a deterministic deadlock reshuffle.
        /// </summary>
        public void ApplyReshuffleVisuals(IReadOnlyList<(int x, int y, int tileId, TokenColor color, SpecialType special)> tiles)
        {
            ReleaseAllActiveTiles();
            for (int i = 0; i < tiles.Count; i++)
            {
                (int x, int y, int tileId, TokenColor color, SpecialType special) = tiles[i];
                SpawnTileView(new TileData(tileId, color, special), x, y);
            }
        }

        /// <summary>
        /// Double-flickers the recessed grid boxes in the match's color when a special piece is forged.
        /// Non-blocking visual juice; always restores each cell's exact walnut base color.
        /// </summary>
        public void FlashCellsForSpecialForge(IReadOnlyList<(int x, int y)> cells, TokenColor matchColor, int originX, int originY)
        {
            Color tokenColor = TimberCampPalette.GetTokenColor(matchColor);
            Color brightFlash = Color.Lerp(tokenColor, Color.white, 0.28f);

            if (cells == null || cells.Count == 0)
            {
                FlashSingleCell(originX, originY, brightFlash, tokenColor, 0f);
                return;
            }

            // If a giant chain cleared half the board, focus the forge flicker on the local cells around the forge origin.
            bool limitRadius = cells.Count > 10;
            int idx = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                (int cx, int cy) = cells[i];
                if (limitRadius && (Mathf.Abs(cx - originX) + Mathf.Abs(cy - originY)) > 4)
                {
                    continue;
                }

                FlashSingleCell(cx, cy, brightFlash, tokenColor, idx * 0.015f);
                idx++;
            }
        }

        private void FlashSingleCell(int x, int y, Color brightFlash, Color midColor, float startDelay)
        {
            if (!BoardState.IsInBounds(x, y))
            {
                return;
            }

            SpriteRenderer sr = _cellRenderers[x, y];
            if (sr == null)
            {
                return;
            }

            if (_cellFlashSequences[x, y].isAlive)
            {
                _cellFlashSequences[x, y].Stop();
            }

            Color baseColor = _cellBaseColors[x, y];
            sr.color = baseColor;

            // Crisp 2-beat dopamine flicker in the match's color, settling cleanly back to dark walnut.
            _cellFlashSequences[x, y] = Sequence.Create()
                .Chain(Tween.Color(sr, brightFlash, duration: 0.055f, ease: Ease.OutQuad, startDelay: startDelay))
                .Chain(Tween.Color(sr, baseColor, duration: 0.055f, ease: Ease.InQuad))
                .Chain(Tween.Color(sr, midColor, duration: 0.06f, ease: Ease.OutQuad))
                .Chain(Tween.Color(sr, baseColor, duration: 0.14f, ease: Ease.OutQuad));
        }

        private void StopAllCellFlashes()
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (_cellFlashSequences[x, y].isAlive)
                    {
                        _cellFlashSequences[x, y].Stop();
                    }

                    if (_cellRenderers[x, y] != null)
                    {
                        _cellRenderers[x, y].color = _cellBaseColors[x, y];
                    }
                }
            }
        }

        private void OnDisable()
        {
            StopAllCellFlashes();
        }

        private void OnDestroy()
        {
            StopAllCellFlashes();
        }

        /// <summary>
        /// Converts canonical (x, y) bottom-left grid coordinates into local world position centered at (0, 0).
        /// </summary>
        public Vector3 GridToLocalPosition(int x, int y)
        {
            float halfWidth = (BoardConstants.BoardWidth - 1) * 0.5f * CellSize;
            float halfHeight = (BoardConstants.BoardHeight - 1) * 0.5f * CellSize;
            return new Vector3(x * CellSize - halfWidth, y * CellSize - halfHeight, 0f);
        }

        /// <summary>
        /// Toggles high-contrast silhouette backing on all active tiles.
        /// </summary>
        public void SetHighContrastTokens(bool enabled)
        {
            _highContrastTokens = enabled;
            foreach (KeyValuePair<int, TileView> entry in _activeTilesById)
            {
                entry.Value.SetHighContrast(enabled);
            }
        }

        private void ConfigureCameraBackdrop()
        {
            if (_targetCamera == null)
            {
                return;
            }

            _targetCamera.orthographic = true;
            _targetCamera.clearFlags = CameraClearFlags.SolidColor;
            _targetCamera.backgroundColor = TimberCampPalette.SlateBackdrop;
            _targetCamera.transform.position = new Vector3(0f, 0f, -10f);

            FitCameraToBoard();
        }

        private void FitCameraToBoard()
        {
            if (_targetCamera == null)
            {
                return;
            }

            float frameUnits = (BoardConstants.BoardWidth * CellSize + FrameInnerGutter) / FrameInnerWellRatio;
            float requiredWidth = frameUnits + _horizontalPaddingCells;
            float requiredHeight = frameUnits + _verticalPaddingCells;
            float aspect = _targetCamera.aspect > 0.01f ? _targetCamera.aspect : (9f / 16f);

            float sizeForHeight = requiredHeight * 0.5f;
            float sizeForWidth = (requiredWidth / aspect) * 0.5f;
            _targetCamera.orthographicSize = Mathf.Max(sizeForHeight, sizeForWidth);
        }

        private void BuildBoardVisuals()
        {
            _boardContentRoot = new GameObject("BoardContent").transform;
            _boardContentRoot.SetParent(transform, false);
            _boardContentRoot.localPosition = _boardVisualOffset;

            _cellsRoot = new GameObject("BoardCells").transform;
            _cellsRoot.SetParent(_boardContentRoot, false);

            _tilesRoot = new GameObject("Tiles").transform;
            _tilesRoot.SetParent(_boardContentRoot, false);

            if (_boardFrameSprite != null)
            {
                var frameGo = new GameObject("TimberCampFrame");
                frameGo.transform.SetParent(_cellsRoot, false);
                frameGo.transform.localPosition = Vector3.zero;

                var frameRenderer = frameGo.AddComponent<SpriteRenderer>();
                frameRenderer.sprite = _boardFrameSprite;
                frameRenderer.sortingOrder = FrameSortingOrder;

                // Scale frame so its recessed walnut well wraps the 8x8 cells with a clean inner cushion.
                float spriteSize = _boardFrameSprite.bounds.size.x;
                if (spriteSize > 0.001f)
                {
                    float targetFrameUnits = (BoardConstants.BoardWidth * CellSize + FrameInnerGutter) / FrameInnerWellRatio;
                    float scale = targetFrameUnits / spriteSize;
                    frameGo.transform.localScale = new Vector3(scale, scale, 1f);
                }
            }

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    var cellGo = new GameObject($"Cell_{x}_{y}");
                    cellGo.transform.SetParent(_cellsRoot, false);
                    cellGo.transform.localPosition = GridToLocalPosition(x, y);

                    var cellRenderer = cellGo.AddComponent<SpriteRenderer>();
                    cellRenderer.sprite = _cellSprite;
                    Color baseCellColor = ((x + y) % 2 == 0)
                        ? TimberCampPalette.WalnutCellDark
                        : TimberCampPalette.WalnutCellLight;
                    cellRenderer.color = baseCellColor;
                    cellRenderer.sortingOrder = CellSortingOrder;

                    _cellRenderers[x, y] = cellRenderer;
                    _cellBaseColors[x, y] = baseCellColor;

                    if (_cellSprite != null && _cellSprite.bounds.size.x > 0.001f)
                    {
                        float cellScale = (CellSize * CellVisualFill) / _cellSprite.bounds.size.x;
                        cellGo.transform.localScale = new Vector3(cellScale, cellScale, 1f);
                    }
                }
            }
        }

        private void PrewarmTilePool(int count)
        {
            for (int i = 0; i < count; i++)
            {
                TileView tileView = CreateTileViewInstance(i);
                tileView.gameObject.SetActive(false);
                _tilePool.Push(tileView);
            }
        }

        private TileView CreateTileViewInstance(int index)
        {
            var tileGo = new GameObject($"TileView_{index}");
            tileGo.transform.SetParent(_tilesRoot, false);

            var tokenRenderer = tileGo.AddComponent<SpriteRenderer>();

            var highlightGo = new GameObject("HighlightRing");
            highlightGo.transform.SetParent(tileGo.transform, false);
            var highlightRenderer = highlightGo.AddComponent<SpriteRenderer>();
            highlightRenderer.sprite = _tileHighlightSprite;

            var contrastGo = new GameObject("HighContrastBackdrop");
            contrastGo.transform.SetParent(tileGo.transform, false);
            var contrastRenderer = contrastGo.AddComponent<SpriteRenderer>();
            contrastRenderer.sprite = _cellSprite;
            contrastRenderer.color = new Color32(0x14, 0x10, 0x0E, 0xCC);

            Vector3 baseScale = ComputeTokenBaseScale();
            if (_tileHighlightSprite != null && _tileHighlightSprite.bounds.size.x > 0.001f)
            {
                float ringRatio = (CellSize / _tileHighlightSprite.bounds.size.x) / baseScale.x;
                highlightGo.transform.localScale = new Vector3(ringRatio, ringRatio, 1f);
            }

            if (_cellSprite != null && _cellSprite.bounds.size.x > 0.001f)
            {
                float contrastRatio = ((CellSize * 0.88f) / _cellSprite.bounds.size.x) / baseScale.x;
                contrastGo.transform.localScale = new Vector3(contrastRatio, contrastRatio, 1f);
            }

            var tileView = tileGo.AddComponent<TileView>();
            tileView.InitializeRenderers(tokenRenderer, highlightRenderer, contrastRenderer, baseScale);
            return tileView;
        }

        private Vector3 ComputeTokenBaseScale()
        {
            for (int i = 0; i < BoardConstants.ColorCount; i++)
            {
                Sprite referenceSprite = GetTokenSprite((TokenColor)i);
                if (referenceSprite != null && referenceSprite.bounds.size.x > 0.001f)
                {
                    float scale = (CellSize * TokenScaleFactor) / referenceSprite.bounds.size.x;
                    return new Vector3(scale, scale, 1f);
                }
            }

            return new Vector3(TokenScaleFactor, TokenScaleFactor, 1f);
        }

        private void SpawnTileView(TileData data, int x, int y)
        {
            TileView tileView = _tilePool.Count > 0
                ? _tilePool.Pop()
                : CreateTileViewInstance(_activeTilesById.Count);

            tileView.transform.localPosition = GridToLocalPosition(x, y);
            tileView.Bind(data, x, y, GetTokenSprite(data.Color), GetSpecialBadgeSprite(data.Special), _highContrastTokens);
            _activeTilesById[data.TileId] = tileView;
            _gridViews[x, y] = tileView;
        }

        private Sprite GetSpecialBadgeSprite(SpecialType special)
        {
            int idx = (int)special;
            if (idx > 0 && _specialBadgeSprites != null && idx < _specialBadgeSprites.Length)
            {
                return _specialBadgeSprites[idx];
            }

            return null;
        }

        private void ReleaseAllActiveTiles()
        {
            foreach (KeyValuePair<int, TileView> entry in _activeTilesById)
            {
                entry.Value.StopActiveTweens();
                entry.Value.gameObject.SetActive(false);
                _tilePool.Push(entry.Value);
            }

            _activeTilesById.Clear();
            System.Array.Clear(_gridViews, 0, _gridViews.Length);
        }

        private Sprite GetTokenSprite(TokenColor color)
        {
            int idx = (int)color;
            if (_tokenSprites != null && idx >= 0 && idx < _tokenSprites.Length)
            {
                return _tokenSprites[idx];
            }

            return null;
        }
    }
}
