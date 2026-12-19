using System;
using Match3PvP.Core;
using Match3PvP.View;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace Match3PvP.UI
{
    public enum BoosterCardState : byte
    {
        Charging = 0,
        Ready = 1,
        Targeting = 2
    }

    /// <summary>
    /// Reusable minimal neutral diagram card for a single active booster.
    /// No character mascots or fantasy frames; strictly displays diagram, label, charge progress,
    /// Charging/Ready/Targeting states, and an optional H/V orientation chip for LineSweeper.
    /// </summary>
    public sealed class BoosterCardView : MonoBehaviour
    {
        private static readonly Color ChargingBorderColor = new Color32(0x36, 0x42, 0x47, 0xFF);
        private static readonly Color ReadyBorderColor = new Color32(0xF2, 0xB8, 0x4B, 0xFF);
        private static readonly Color TargetingBorderColor = new Color32(0xFF, 0xF7, 0xE6, 0xFF);
        private static readonly Color CardSurfaceColor = new Color32(0x28, 0x31, 0x35, 0xFF);
        private static readonly Color TrackColor = new Color32(0x18, 0x1E, 0x20, 0xFF);
        private static readonly Color LabelColor = new Color32(0xDF, 0xD3, 0xBC, 0xFF);
        private static readonly Color ChipBgColor = new Color32(0x4E, 0xA3, 0xE8, 0xFF);
        private static readonly Color InkDarkColor = new Color32(0x1F, 0x28, 0x2B, 0xFF);

        private BoosterId _boosterId;
        private int _ownerPlayerIndex;
        private Color _chargeAccentColor;
        private CanvasGroup _canvasGroup;
        private Image _borderImage;
        private Image _diagramImage;
        private RectTransform _progressFillRect;
        private Image _progressFillImage;
        private Text _chargeText;
        private GameObject _orientChipGo;
        private Text _orientChipText;

        private BoosterCardState _currentState = BoosterCardState.Charging;
        private Tween _pulseTween;

        public BoosterId BoosterId => _boosterId;
        public int OwnerPlayerIndex => _ownerPlayerIndex;
        public event Action<int, BoosterId> OnCardClicked;
        public event Action OnOrientationToggled;

        /// <summary>
        /// Builds the neutral minimal diagram card UI hierarchy inside this RectTransform.
        /// </summary>
        public void Build(
            int ownerPlayerIndex,
            BoosterId id,
            string shortLabel,
            Color chargeAccentColor,
            Sprite cardSprite,
            Sprite diagramSprite,
            Font font,
            bool showOrientationChip)
        {
            _ownerPlayerIndex = ownerPlayerIndex;
            _boosterId = id;
            _chargeAccentColor = chargeAccentColor;

            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

            // Outer state border (Charging / Ready / Targeting)
            _borderImage = gameObject.AddComponent<Image>();
            _borderImage.sprite = cardSprite;
            _borderImage.type = Image.Type.Sliced;
            _borderImage.color = ChargingBorderColor;

            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = _borderImage;
            button.onClick.AddListener(HandleCardClick);

            // Inner neutral dark-slate card body
            var bodyGo = new GameObject("CardBody");
            bodyGo.transform.SetParent(transform, false);
            var bodyRect = bodyGo.AddComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(5f, 5f);
            bodyRect.offsetMax = new Vector2(-5f, -5f);

            var bodyImg = bodyGo.AddComponent<Image>();
            bodyImg.sprite = cardSprite;
            bodyImg.type = Image.Type.Sliced;
            bodyImg.color = CardSurfaceColor;
            bodyImg.raycastTarget = false;

            // Left: Minimal 5x5 mini-grid diagram icon
            var iconGo = new GameObject("DiagramIcon");
            iconGo.transform.SetParent(bodyRect, false);
            var iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(16f, 0f);
            iconRect.sizeDelta = new Vector2(96f, 96f);

            _diagramImage = iconGo.AddComponent<Image>();
            _diagramImage.sprite = diagramSprite;
            _diagramImage.preserveAspect = true;
            _diagramImage.raycastTarget = false;

            // Right: Label + Progress Bar + Counter
            var infoGo = new GameObject("InfoBlock");
            infoGo.transform.SetParent(bodyRect, false);
            var infoRect = infoGo.AddComponent<RectTransform>();
            infoRect.anchorMin = Vector2.zero;
            infoRect.anchorMax = Vector2.one;
            infoRect.offsetMin = new Vector2(126f, 14f);
            infoRect.offsetMax = new Vector2(-16f, -14f);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(infoRect, false);
            var labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.58f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var labelText = labelGo.AddComponent<Text>();
            labelText.font = font;
            labelText.fontSize = 26;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = LabelColor;
            labelText.text = shortLabel;
            labelText.raycastTarget = false;

            // Progress bar track
            var trackGo = new GameObject("ChargeTrack");
            trackGo.transform.SetParent(infoRect, false);
            var trackRect = trackGo.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0.28f);
            trackRect.anchorMax = new Vector2(1f, 0.52f);
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;

            var trackImg = trackGo.AddComponent<Image>();
            trackImg.sprite = cardSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = TrackColor;
            trackImg.raycastTarget = false;

            var fillGo = new GameObject("ChargeFill");
            fillGo.transform.SetParent(trackRect, false);
            _progressFillRect = fillGo.AddComponent<RectTransform>();
            _progressFillRect.anchorMin = Vector2.zero;
            _progressFillRect.anchorMax = new Vector2(0f, 1f);
            _progressFillRect.offsetMin = new Vector2(2f, 2f);
            _progressFillRect.offsetMax = new Vector2(-2f, -2f);

            _progressFillImage = fillGo.AddComponent<Image>();
            _progressFillImage.sprite = cardSprite;
            _progressFillImage.type = Image.Type.Sliced;
            _progressFillImage.color = _chargeAccentColor;
            _progressFillImage.raycastTarget = false;

            // Charge counter / state text
            var countGo = new GameObject("ChargeCounter");
            countGo.transform.SetParent(infoRect, false);
            var countRect = countGo.AddComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0f, 0f);
            countRect.anchorMax = new Vector2(0.68f, 0.28f);
            countRect.offsetMin = Vector2.zero;
            countRect.offsetMax = Vector2.zero;

            _chargeText = countGo.AddComponent<Text>();
            _chargeText.font = font;
            _chargeText.fontSize = 20;
            _chargeText.fontStyle = FontStyle.Bold;
            _chargeText.alignment = TextAnchor.LowerLeft;
            _chargeText.color = LabelColor;
            _chargeText.raycastTarget = false;

            // Optional H/V orientation toggle chip for LineSweeper
            if (showOrientationChip)
            {
                _orientChipGo = new GameObject("OrientationChip");
                _orientChipGo.transform.SetParent(infoRect, false);
                var chipRect = _orientChipGo.AddComponent<RectTransform>();
                chipRect.anchorMin = new Vector2(1f, 0f);
                chipRect.anchorMax = new Vector2(1f, 0f);
                chipRect.pivot = new Vector2(1f, 0f);
                chipRect.anchoredPosition = new Vector2(0f, -2f);
                chipRect.sizeDelta = new Vector2(88f, 36f);

                var chipImg = _orientChipGo.AddComponent<Image>();
                chipImg.sprite = cardSprite;
                chipImg.type = Image.Type.Sliced;
                chipImg.color = ChipBgColor;

                var chipBtn = _orientChipGo.AddComponent<Button>();
                chipBtn.targetGraphic = chipImg;
                chipBtn.onClick.AddListener(HandleOrientationClick);

                var chipTxtGo = new GameObject("ChipText");
                chipTxtGo.transform.SetParent(chipRect, false);
                var chipTxtRect = chipTxtGo.AddComponent<RectTransform>();
                chipTxtRect.anchorMin = Vector2.zero;
                chipTxtRect.anchorMax = Vector2.one;
                chipTxtRect.offsetMin = Vector2.zero;
                chipTxtRect.offsetMax = Vector2.zero;

                _orientChipText = chipTxtGo.AddComponent<Text>();
                _orientChipText.font = font;
                _orientChipText.fontSize = 18;
                _orientChipText.fontStyle = FontStyle.Bold;
                _orientChipText.alignment = TextAnchor.MiddleCenter;
                _orientChipText.color = InkDarkColor;
                _orientChipText.text = "ROW ↔";

                _orientChipGo.SetActive(false);
            }
        }

        public void UpdateView(int currentCharge, int maxCharge, BoosterCardState state, Sprite diagramSprite = null, LineDirection direction = LineDirection.Horizontal)
        {
            if (diagramSprite != null && _diagramImage != null)
            {
                _diagramImage.sprite = diagramSprite;
            }

            float ratio = maxCharge > 0 ? Mathf.Clamp01((float)currentCharge / maxCharge) : 0f;
            if (_progressFillRect != null)
            {
                _progressFillRect.anchorMax = new Vector2(ratio, 1f);
            }

            if (_chargeText != null)
            {
                _chargeText.text = state == BoosterCardState.Targeting
                    ? "TAP CELL"
                    : (state == BoosterCardState.Ready ? "READY" : $"{currentCharge}/{maxCharge}");
                _chargeText.color = state == BoosterCardState.Ready
                    ? ReadyBorderColor
                    : (state == BoosterCardState.Targeting ? TargetingBorderColor : LabelColor);
            }

            if (_orientChipGo != null)
            {
                _orientChipGo.SetActive(state == BoosterCardState.Targeting);
                if (_orientChipText != null)
                {
                    _orientChipText.text = direction == LineDirection.Horizontal ? "ROW ↔" : "COL ↕";
                }
            }

            ApplyVisualState(state);
        }

        private void ApplyVisualState(BoosterCardState state)
        {
            bool stateChanged = _currentState != state;
            _currentState = state;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = state == BoosterCardState.Charging ? 0.62f : 1f;
            }

            if (_borderImage != null)
            {
                switch (state)
                {
                    case BoosterCardState.Ready:
                        _borderImage.color = ReadyBorderColor;
                        break;
                    case BoosterCardState.Targeting:
                        _borderImage.color = TargetingBorderColor;
                        break;
                    default:
                        _borderImage.color = ChargingBorderColor;
                        break;
                }
            }

            if (!stateChanged)
            {
                return;
            }

            StopPulse();

            if (state == BoosterCardState.Ready)
            {
                transform.localScale = Vector3.one;
                _pulseTween = Tween.Scale(
                    transform,
                    new Vector3(1.032f, 1.032f, 1f),
                    duration: 0.75f,
                    ease: Ease.InOutSine,
                    cycles: -1,
                    cycleMode: CycleMode.Yoyo);
            }
            else if (state == BoosterCardState.Targeting)
            {
                transform.localScale = new Vector3(1.045f, 1.045f, 1f);
            }
            else
            {
                transform.localScale = Vector3.one;
            }
        }

        private void HandleCardClick()
        {
            OnCardClicked?.Invoke(_ownerPlayerIndex, _boosterId);
        }

        private void HandleOrientationClick()
        {
            OnOrientationToggled?.Invoke();
        }

        private void StopPulse()
        {
            if (_pulseTween.isAlive)
            {
                _pulseTween.Stop();
            }
        }

        private void OnDisable()
        {
            StopPulse();
        }

        private void OnDestroy()
        {
            StopPulse();
        }
    }
}
