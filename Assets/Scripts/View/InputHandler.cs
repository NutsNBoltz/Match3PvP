using Match3PvP.Core;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Match3PvP.View
{
    /// <summary>
    /// Captures touch/mouse swipes and tap-then-tap adjacent swaps and forwards them to BoardView.
    /// Completely locked while AnimationQueue.IsAnimating == true.
    /// </summary>
    public sealed class InputHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BoardView _boardView;
        [SerializeField] private BotController _botController;
        [SerializeField] private Camera _targetCamera;

        [Header("Swipe Ergonomics")]
        [Tooltip("Fraction of one cell width required to trigger a directional swipe.")]
        [SerializeField] private float _swipeThresholdCells = 0.24f;

        private bool _isDragging;
        private int _dragStartX;
        private int _dragStartY;
        private Vector3 _dragStartWorld;

        private bool _hasSelection;
        private int _selectedX;
        private int _selectedY;

        private void Awake()
        {
            if (_boardView == null)
            {
                _boardView = GetComponent<BoardView>();
            }

            if (_botController == null)
            {
                _botController = GetComponent<BotController>();
                if (_botController == null)
                {
                    _botController = FindAnyObjectByType<BotController>();
                }
            }

            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }
        }

        private void Update()
        {
            if (_boardView == null || _targetCamera == null)
            {
                return;
            }

            bool botTurn = _botController != null
                && _boardView.BoardState != null
                && _botController.IsControllingPlayer(_boardView.BoardState.Turn.ActivePlayerIndex);

            if (!_boardView.IsMatchActive
                || _boardView.IsAnimating
                || botTurn
                || (_boardView.BoardState != null && _boardView.BoardState.Turn.IsMatchOver))
            {
                _isDragging = false;
                return;
            }

            if (!TryReadPointer(out bool pressedThisFrame, out bool isHeld, out bool releasedThisFrame, out Vector2 screenPos))
            {
                return;
            }

            Vector3 worldPos = ScreenToBoardWorld(screenPos);

            if (pressedThisFrame)
            {
                // Ignore clicks over UI controls (e.g., Booster Dock cards or H/V toggle chip).
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }

                if (_boardView.TargetingBooster != BoosterId.None)
                {
                    if (_boardView.TryWorldToGrid(worldPos, out int tx, out int ty))
                    {
                        _boardView.TrySubmitBooster(new BoosterCommand(
                            _boardView.TargetingBooster,
                            row: ty,
                            col: tx,
                            direction: _boardView.TargetingDirection));
                    }
                    else
                    {
                        _boardView.CancelBoosterTargeting();
                    }

                    _isDragging = false;
                    return;
                }

                if (_boardView.TryWorldToGrid(worldPos, out int gx, out int gy))
                {
                    _isDragging = true;
                    _dragStartX = gx;
                    _dragStartY = gy;
                    _dragStartWorld = worldPos;
                }
                else
                {
                    ClearSelection();
                    _isDragging = false;
                }

                return;
            }

            if (_isDragging && isHeld)
            {
                Vector3 delta = worldPos - _dragStartWorld;
                float threshold = _boardView.CellWorldSize * _swipeThresholdCells;

                if (Mathf.Abs(delta.x) >= threshold || Mathf.Abs(delta.y) >= threshold)
                {
                    int targetX = _dragStartX;
                    int targetY = _dragStartY;

                    if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                    {
                        targetX += delta.x > 0f ? 1 : -1;
                    }
                    else
                    {
                        targetY += delta.y > 0f ? 1 : -1;
                    }

                    _isDragging = false;
                    ClearSelection();

                    if (BoardState.IsInBounds(targetX, targetY))
                    {
                        _boardView.TrySubmitSwap(_dragStartX, _dragStartY, targetX, targetY);
                    }
                }

                return;
            }

            if (_isDragging && releasedThisFrame)
            {
                _isDragging = false;
                HandleTap(_dragStartX, _dragStartY);
            }
        }

        private void HandleTap(int x, int y)
        {
            if (!_hasSelection)
            {
                SelectCell(x, y);
                return;
            }

            if (_selectedX == x && _selectedY == y)
            {
                ClearSelection();
                return;
            }

            int manhattan = Mathf.Abs(_selectedX - x) + Mathf.Abs(_selectedY - y);
            if (manhattan == 1)
            {
                int fromX = _selectedX;
                int fromY = _selectedY;
                ClearSelection();
                _boardView.TrySubmitSwap(fromX, fromY, x, y);
            }
            else
            {
                SelectCell(x, y);
            }
        }

        private void SelectCell(int x, int y)
        {
            ClearSelection();
            TileView tile = _boardView.GetTileViewAt(x, y);
            if (tile == null)
            {
                return;
            }

            _hasSelection = true;
            _selectedX = x;
            _selectedY = y;
            tile.SetSelected(true);
        }

        private void ClearSelection()
        {
            if (!_hasSelection)
            {
                return;
            }

            TileView tile = _boardView != null ? _boardView.GetTileViewAt(_selectedX, _selectedY) : null;
            if (tile != null)
            {
                tile.SetSelected(false);
            }

            _hasSelection = false;
        }

        private Vector3 ScreenToBoardWorld(Vector2 screenPos)
        {
            float zDist = -_targetCamera.transform.position.z;
            Vector3 world = _targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
            world.z = 0f;
            return world;
        }

        private static bool TryReadPointer(
            out bool pressedThisFrame,
            out bool isHeld,
            out bool releasedThisFrame,
            out Vector2 screenPos)
        {
#if ENABLE_INPUT_SYSTEM
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                pressedThisFrame = pointer.press.wasPressedThisFrame;
                isHeld = pointer.press.isPressed;
                releasedThisFrame = pointer.press.wasReleasedThisFrame;
                screenPos = pointer.position.ReadValue();
                return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                pressedThisFrame = touch.phase == TouchPhase.Began;
                isHeld = touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary;
                releasedThisFrame = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
                screenPos = touch.position;
                return true;
            }

            pressedThisFrame = Input.GetMouseButtonDown(0);
            isHeld = Input.GetMouseButton(0);
            releasedThisFrame = Input.GetMouseButtonUp(0);
            screenPos = Input.mousePosition;
            return pressedThisFrame || isHeld || releasedThisFrame;
#else
            pressedThisFrame = false;
            isHeld = false;
            releasedThisFrame = false;
            screenPos = Vector2.zero;
            return false;
#endif
        }
    }
}
