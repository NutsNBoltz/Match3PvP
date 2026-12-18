using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Error-isolated audio playback component for Match3PvP SFX.
    /// Uses separate AudioSources for pitch-ramped cascade clears vs. unpitched special/UI cues.
    /// Missing clips degrade silently without ever interrupting AnimationQueue.
    /// </summary>
    public sealed class AudioView : MonoBehaviour
    {
        // Pentatonic / major musical cascade pitch ramp (clamped at step 6 so high cascades never turn shrill).
        private static readonly float[] CascadePitchTable = { 1.000f, 1.122f, 1.260f, 1.335f, 1.498f, 1.682f };

        [Header("Master SFX Volume")]
        [Range(0f, 1f)]
        [SerializeField] private float _sfxVolume = 0.85f;
        [SerializeField] private bool _muted = false;

        [Header("Core Match Clips")]
        [SerializeField] private AudioClip _swapClip;
        [SerializeField] private AudioClip _invalidSwapClip;
        [SerializeField] private AudioClip _matchClearClip;
        [SerializeField] private AudioClip _tileLandClip;

        [Header("Special & Milestone Clips")]
        [SerializeField] private AudioClip _lineSweepClip;
        [SerializeField] private AudioClip _bombBlastClip;
        [SerializeField] private AudioClip _boltZapClip;
        [SerializeField] private AudioClip _extraMoveClip;
        [SerializeField] private AudioClip _turnSwitchClip;
        [SerializeField] private AudioClip _matchWinClip;

        private AudioSource _mainSource;
        private AudioSource _cascadeSource;
        private float _lastLandSoundTime = -10f;
        private int _lastActivePlayer = -1;

        public float SfxVolume
        {
            get => _sfxVolume;
            set => _sfxVolume = Mathf.Clamp01(value);
        }

        public bool Muted
        {
            get => _muted;
            set => _muted = value;
        }

        private void Awake()
        {
            _mainSource = gameObject.AddComponent<AudioSource>();
            _mainSource.playOnAwake = false;
            _mainSource.spatialBlend = 0f;

            _cascadeSource = gameObject.AddComponent<AudioSource>();
            _cascadeSource.playOnAwake = false;
            _cascadeSource.spatialBlend = 0f;
        }

        public void ResetMatchAudioState()
        {
            _lastActivePlayer = -1;
        }

        public void PlaySwap()
        {
            PlayClip(_mainSource, _swapClip, 0.72f, 1.0f);
        }

        public void PlayInvalidSwap()
        {
            PlayClip(_mainSource, _invalidSwapClip, 0.65f, 1.0f);
        }

        public void PlayMatchClear(int cascadeStep)
        {
            int idx = Mathf.Clamp(cascadeStep - 1, 0, CascadePitchTable.Length - 1);
            PlayClip(_cascadeSource, _matchClearClip, 0.78f, CascadePitchTable[idx]);
        }

        public void PlayTileLand()
        {
            // Rate-limit settle taps so multi-tile drops never clip audio.
            if (Time.unscaledTime - _lastLandSoundTime < 0.09f)
            {
                return;
            }

            _lastLandSoundTime = Time.unscaledTime;
            PlayClip(_mainSource, _tileLandClip, 0.45f, 1.0f);
        }

        public void PlayLineSweep()
        {
            PlayClip(_mainSource, _lineSweepClip, 0.85f, 1.0f);
        }

        public void PlayBombBlast(bool isDoubleBomb)
        {
            PlayClip(_mainSource, _bombBlastClip, isDoubleBomb ? 1.0f : 0.88f, isDoubleBomb ? 0.88f : 1.0f);
        }

        public void PlayBoltZap()
        {
            PlayClip(_mainSource, _boltZapClip, 0.85f, 1.0f);
        }

        public void PlayExtraMove()
        {
            PlayClip(_mainSource, _extraMoveClip, 0.92f, 1.0f);
        }

        public void PlayTurnSwitchIfChanged(int activePlayerIndex)
        {
            bool changed = _lastActivePlayer >= 0 && _lastActivePlayer != activePlayerIndex;
            _lastActivePlayer = activePlayerIndex;
            if (!changed)
            {
                return;
            }

            float pitch = activePlayerIndex == 0 ? 1.0f : 1.08f;
            PlayClip(_mainSource, _turnSwitchClip, 0.75f, pitch);
        }

        public void PlayMatchWin()
        {
            PlayClip(_mainSource, _matchWinClip, 0.90f, 1.0f);
        }

        private void PlayClip(AudioSource source, AudioClip clip, float volumeScale, float pitch)
        {
            if (_muted || source == null || clip == null || _sfxVolume <= 0.001f)
            {
                return;
            }

            source.pitch = pitch;
            source.PlayOneShot(clip, _sfxVolume * volumeScale);
        }
    }
}
