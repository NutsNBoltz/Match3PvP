using System.Collections.Generic;
using Match3PvP.Core;
using PrimeTween;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Pooled visual effects layer for directional Row/Column line sweeps (and future Bomb/Bolt FX).
    /// Zero gameplay authority; safely stops and recycles all active FX on teardown.
    /// </summary>
    public sealed class EffectsView : MonoBehaviour
    {
        private const int OuterBeamSortingOrder = 22;
        private const int CoreBeamSortingOrder = 23;
        private const float SweepTravelDuration = 0.17f;
        private const float SweepFadeDuration = 0.09f;
        private const float OuterBeamThickness = 0.42f;
        private const float CoreBeamThickness = 0.16f;
        private const float BombShockwaveDuration = 0.24f;
        private const float BoltArcThickness = 0.20f;
        private const float BoltArcCoreThickness = 0.08f;
        private const float BoltArcDuration = 0.14f;

        private static readonly Color WarmCoreColor = new Color32(0xFF, 0xF7, 0xE6, 0xFF);

        [SerializeField] private Sprite _solidSquareSprite;
        [SerializeField] private Sprite _shockwaveRingSprite;
        [SerializeField] private Sprite _blastDiscSprite;

        private sealed class SweepBeamInstance
        {
            public GameObject Root;
            public Transform Transform;
            public SpriteRenderer OuterRenderer;
            public SpriteRenderer CoreRenderer;
        }

        private readonly Stack<SweepBeamInstance> _beamPool = new Stack<SweepBeamInstance>(48);
        private readonly List<SweepBeamInstance> _activeBeams = new List<SweepBeamInstance>(48);
        private readonly Stack<SpriteRenderer> _ringPool = new Stack<SpriteRenderer>(8);
        private readonly List<SpriteRenderer> _activeRings = new List<SpriteRenderer>(8);
        private readonly List<Sequence> _activeSequences = new List<Sequence>(48);

        private BoardView _boardView;
        private Transform _boardContentRoot;
        private Transform _fxRoot;

        public void Initialize(
            BoardView boardView,
            Transform boardContentRoot,
            Sprite solidSquareSprite,
            Sprite shockwaveRingSprite,
            Sprite blastDiscSprite)
        {
            _boardView = boardView;
            _boardContentRoot = boardContentRoot;
            if (_solidSquareSprite == null) _solidSquareSprite = solidSquareSprite;
            if (_shockwaveRingSprite == null) _shockwaveRingSprite = shockwaveRingSprite;
            if (_blastDiscSprite == null) _blastDiscSprite = blastDiscSprite;

            if (_fxRoot == null)
            {
                _fxRoot = new GameObject("BoardEffects").transform;
                _fxRoot.SetParent(boardContentRoot != null ? boardContentRoot : transform, false);
                _fxRoot.localPosition = Vector3.zero;
            }

            PrewarmBeams(48);
            PrewarmRings(8);
        }

        /// <summary>
        /// Launches crisp directional sweep beams outward from (originX, originY) for Row/Col deleters.
        /// </summary>
        public void PlayLineSweep(int originX, int originY, TokenColor color, bool horizontal, bool vertical)
        {
            if (_boardView == null || _solidSquareSprite == null)
            {
                return;
            }

            Color beamTint = TimberCampPalette.GetTokenColor(color);
            Vector3 origin = _boardView.GridToLocalPosition(originX, originY);

            if (horizontal)
            {
                Vector3 leftEdge = _boardView.GridToLocalPosition(0, originY) + new Vector3(-_boardView.CellWorldSize * 0.5f, 0f, 0f);
                Vector3 rightEdge = _boardView.GridToLocalPosition(BoardConstants.BoardWidth - 1, originY) + new Vector3(_boardView.CellWorldSize * 0.5f, 0f, 0f);

                SpawnHalfBeam(origin, leftEdge, beamTint, isHorizontal: true);
                SpawnHalfBeam(origin, rightEdge, beamTint, isHorizontal: true);
            }

            if (vertical)
            {
                Vector3 bottomEdge = _boardView.GridToLocalPosition(originX, 0) + new Vector3(0f, -_boardView.CellWorldSize * 0.5f, 0f);
                Vector3 topEdge = _boardView.GridToLocalPosition(originX, BoardConstants.BoardHeight - 1) + new Vector3(0f, _boardView.CellWorldSize * 0.5f, 0f);

                SpawnHalfBeam(origin, bottomEdge, beamTint, isHorizontal: false);
                SpawnHalfBeam(origin, topEdge, beamTint, isHorizontal: false);
            }
        }

        /// <summary>
        /// Clean placeholder FX for CrossCut booster: single expanding ring (player-colored) + tiny tray micro-nudge.
        /// </summary>
        public void PlayCrossCutRing(int col, int row, int playerIndex)
        {
            if (_boardView == null)
            {
                return;
            }

            Vector3 origin = _boardView.GridToLocalPosition(col, row);
            Color tint = TimberCampPalette.GetTokenColor(BoosterConfig.GetChargeColorForPlayer(playerIndex));

            if (_shockwaveRingSprite != null)
            {
                SpriteRenderer ring = AcquireRing();
                ring.sprite = _shockwaveRingSprite;
                ring.sortingOrder = OuterBeamSortingOrder;
                ring.transform.localPosition = origin;
                ring.transform.localScale = new Vector3(0.40f, 0.40f, 1f);
                ring.color = new Color(tint.r, tint.g, tint.b, 0.92f);

                float spriteSize = Mathf.Max(0.01f, _shockwaveRingSprite.bounds.size.x);
                float endScale = 3.2f / spriteSize;

                Sequence ringSeq = Sequence.Create()
                    .Group(Tween.Scale(ring.transform, new Vector3(endScale, endScale, 1f), 0.20f, Ease.OutQuad))
                    .Group(Tween.Color(ring, new Color(tint.r, tint.g, tint.b, 0f), 0.20f, Ease.InQuad))
                    .OnComplete(this, fx => fx.ReleaseRing(ring));
                _activeSequences.Add(ringSeq);
            }

            if (_boardContentRoot != null)
            {
                Sequence nudgeSeq = Sequence.Create()
                    .Chain(Tween.PunchLocalPosition(_boardContentRoot, new Vector3(0.045f, -0.045f, 0f), duration: 0.13f, frequency: 18f));
                _activeSequences.Add(nudgeSeq);
            }
        }

        /// <summary>
        /// Clean placeholder FX for LineSweeper booster: crisp 60ms thin rail flash across the full row or column.
        /// </summary>
        public void PlayThinRailFlash(int col, int row, LineDirection direction, int playerIndex = 0)
        {
            if (_boardView == null || _solidSquareSprite == null)
            {
                return;
            }

            bool isHorizontal = direction == LineDirection.Horizontal;
            Vector3 center = isHorizontal
                ? (_boardView.GridToLocalPosition(0, row) + _boardView.GridToLocalPosition(BoardConstants.BoardWidth - 1, row)) * 0.5f
                : (_boardView.GridToLocalPosition(col, 0) + _boardView.GridToLocalPosition(col, BoardConstants.BoardHeight - 1)) * 0.5f;

            float span = (isHorizontal ? BoardConstants.BoardWidth : BoardConstants.BoardHeight) * _boardView.CellWorldSize;
            const float railThickness = 0.16f;
            const float flashDuration = 0.06f;

            SweepBeamInstance rail = _beamPool.Count > 0 ? _beamPool.Pop() : CreateBeamInstance();
            _activeBeams.Add(rail);

            rail.Root.SetActive(true);
            rail.Transform.localPosition = center;
            rail.Transform.localRotation = Quaternion.identity;
            rail.Transform.localScale = isHorizontal
                ? new Vector3(span, railThickness, 1f)
                : new Vector3(railThickness, span, 1f);

            rail.CoreRenderer.transform.localScale = isHorizontal
                ? new Vector3(1f, 0.45f, 1f)
                : new Vector3(0.45f, 1f, 1f);

            Color railTint = TimberCampPalette.GetTokenColor(BoosterConfig.GetChargeColorForPlayer(playerIndex));
            rail.OuterRenderer.color = new Color(railTint.r, railTint.g, railTint.b, 0.92f);
            rail.CoreRenderer.color = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0.98f);

            Sequence seq = Sequence.Create()
                .ChainDelay(flashDuration)
                .Chain(Tween.Color(rail.OuterRenderer, new Color(railTint.r, railTint.g, railTint.b, 0f), 0.07f, Ease.InQuad))
                .Group(Tween.Color(rail.CoreRenderer, new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0f), 0.07f, Ease.InQuad))
                .OnComplete(this, fx => fx.ReleaseBeam(rail));

            _activeSequences.Add(seq);
        }

        /// <summary>
        /// Plays a crisp radial Bomb shockwave + warm core blast flash (3x3 solo or 4x4 double-bomb)
        /// plus a subtle tactile board micro-punch.
        /// </summary>
        public void PlayBombExplosion(int originX, int originY, TokenColor color, bool isLarge4x4)
        {
            if (_boardView == null)
            {
                return;
            }

            Vector3 origin = _boardView.GridToLocalPosition(originX, originY);
            Color blastTint = TimberCampPalette.GetTokenColor(color);
            float targetDiameter = isLarge4x4 ? 4.4f : 3.25f;

            // 1. Expanding outer shockwave ring
            if (_shockwaveRingSprite != null)
            {
                SpriteRenderer ring = AcquireRing();
                ring.sprite = _shockwaveRingSprite;
                ring.sortingOrder = OuterBeamSortingOrder;
                ring.transform.localPosition = origin;
                ring.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
                ring.color = new Color(blastTint.r, blastTint.g, blastTint.b, 0.95f);

                float spriteSize = Mathf.Max(0.01f, _shockwaveRingSprite.bounds.size.x);
                float endScale = targetDiameter / spriteSize;

                Sequence ringSeq = Sequence.Create()
                    .Group(Tween.Scale(ring.transform, new Vector3(endScale, endScale, 1f), BombShockwaveDuration, Ease.OutQuad))
                    .Group(Tween.Color(ring, new Color(blastTint.r, blastTint.g, blastTint.b, 0f), BombShockwaveDuration, Ease.InQuad))
                    .OnComplete(this, fx => fx.ReleaseRing(ring));
                _activeSequences.Add(ringSeq);
            }

            // 2. Crisp warm inner flash disc
            if (_blastDiscSprite != null)
            {
                SpriteRenderer disc = AcquireRing();
                disc.sprite = _blastDiscSprite;
                disc.sortingOrder = CoreBeamSortingOrder;
                disc.transform.localPosition = origin;
                disc.transform.localScale = new Vector3(0.35f, 0.35f, 1f);
                disc.color = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0.85f);

                float spriteSize = Mathf.Max(0.01f, _blastDiscSprite.bounds.size.x);
                float endScale = (targetDiameter * 0.72f) / spriteSize;

                Sequence discSeq = Sequence.Create()
                    .Group(Tween.Scale(disc.transform, new Vector3(endScale, endScale, 1f), BombShockwaveDuration * 0.78f, Ease.OutQuad))
                    .Group(Tween.Color(disc, new Color(blastTint.r, blastTint.g, blastTint.b, 0f), BombShockwaveDuration * 0.78f, Ease.InQuad))
                    .OnComplete(this, fx => fx.ReleaseRing(disc));
                _activeSequences.Add(discSeq);
            }

            // 3. Subtle tactile board micro-punch (restrained, zero jarring camera shake)
            if (_boardContentRoot != null)
            {
                float strength = isLarge4x4 ? 0.085f : 0.055f;
                Sequence shakeSeq = Sequence.Create()
                    .Chain(Tween.PunchLocalPosition(_boardContentRoot, new Vector3(strength, -strength, 0f), duration: 0.16f, frequency: 18f));
                _activeSequences.Add(shakeSeq);
            }
        }

        /// <summary>
        /// Fires a crisp 2-segment kinked lightning arc from (originX, originY) to (targetX, targetY).
        /// </summary>
        public void PlayBoltArc(int originX, int originY, int targetX, int targetY, TokenColor color, float startDelay)
        {
            if (_boardView == null || _solidSquareSprite == null)
            {
                return;
            }

            Vector3 start = _boardView.GridToLocalPosition(originX, originY);
            Vector3 end = _boardView.GridToLocalPosition(targetX, targetY);
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f)
            {
                return;
            }

            // Deterministic jagged midpoint kink perpendicular to the bolt direction.
            Vector3 perp = new Vector3(-delta.y, delta.x, 0f).normalized;
            float kinkSign = ((targetX + targetY) % 2 == 0) ? 1f : -1f;
            float kinkAmount = Mathf.Clamp(dist * 0.14f, 0.14f, 0.42f) * kinkSign;
            Vector3 mid = (start + end) * 0.5f + perp * kinkAmount;

            Color arcTint = TimberCampPalette.GetTokenColor(color);
            SpawnArcSegment(start, mid, arcTint, startDelay);
            SpawnArcSegment(mid, end, arcTint, startDelay + 0.015f);

            // Crisp impact spark dot at the struck target tile
            if (_blastDiscSprite != null)
            {
                SpriteRenderer spark = AcquireRing();
                spark.sprite = _blastDiscSprite;
                spark.sortingOrder = CoreBeamSortingOrder;
                spark.transform.localPosition = end;
                spark.transform.localScale = Vector3.zero;
                spark.color = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0.95f);

                float spriteSize = Mathf.Max(0.01f, _blastDiscSprite.bounds.size.x);
                float popScale = 0.72f / spriteSize;

                Sequence sparkSeq = Sequence.Create()
                    .Chain(Tween.Scale(spark.transform, new Vector3(popScale, popScale, 1f), 0.06f, Ease.OutQuad, startDelay: startDelay + 0.02f))
                    .Group(Tween.Color(spark, new Color(arcTint.r, arcTint.g, arcTint.b, 0f), 0.11f, Ease.InQuad, startDelay: startDelay + 0.05f))
                    .OnComplete(this, fx => fx.ReleaseRing(spark));
                _activeSequences.Add(sparkSeq);
            }
        }

        private void SpawnArcSegment(Vector3 p0, Vector3 p1, Color arcTint, float startDelay)
        {
            Vector3 diff = p1 - p0;
            float length = Mathf.Max(0.05f, diff.magnitude);
            float angleDeg = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            SweepBeamInstance seg = _beamPool.Count > 0 ? _beamPool.Pop() : CreateBeamInstance();
            _activeBeams.Add(seg);

            seg.Root.SetActive(true);
            seg.Transform.localPosition = (p0 + p1) * 0.5f;
            seg.Transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            seg.Transform.localScale = new Vector3(length, 0f, 1f);

            float coreRatio = BoltArcCoreThickness / BoltArcThickness;
            seg.CoreRenderer.transform.localScale = new Vector3(1f, coreRatio, 1f);

            Color startOuter = new Color(arcTint.r, arcTint.g, arcTint.b, 0.92f);
            Color endOuter = new Color(arcTint.r, arcTint.g, arcTint.b, 0f);
            Color startCore = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0.98f);
            Color endCore = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0f);

            seg.OuterRenderer.color = startOuter;
            seg.CoreRenderer.color = startCore;

            Sequence seq = Sequence.Create()
                .Chain(Tween.Scale(seg.Transform, new Vector3(length, BoltArcThickness, 1f), 0.045f, Ease.OutQuad, startDelay: startDelay))
                .Chain(Tween.Scale(seg.Transform, new Vector3(length, 0.02f, 1f), BoltArcDuration, Ease.InQuad))
                .Group(Tween.Color(seg.OuterRenderer, endOuter, BoltArcDuration, Ease.InQuad))
                .Group(Tween.Color(seg.CoreRenderer, endCore, BoltArcDuration, Ease.InQuad))
                .OnComplete(this, fx => fx.ReleaseBeam(seg));

            _activeSequences.Add(seq);
        }

        private void SpawnHalfBeam(Vector3 origin, Vector3 edgeTarget, Color beamTint, bool isHorizontal)
        {
            float fullLength = Mathf.Max(0.35f, Vector3.Distance(origin, edgeTarget));
            Vector3 finalCenter = (origin + edgeTarget) * 0.5f;

            SweepBeamInstance beam = _beamPool.Count > 0 ? _beamPool.Pop() : CreateBeamInstance();
            _activeBeams.Add(beam);

            beam.Root.SetActive(true);
            beam.Transform.localPosition = origin;
            beam.Transform.localRotation = Quaternion.identity;

            Color startOuter = new Color(beamTint.r, beamTint.g, beamTint.b, 0.92f);
            Color endOuter = new Color(beamTint.r, beamTint.g, beamTint.b, 0f);
            Color startCore = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0.96f);
            Color endCore = new Color(WarmCoreColor.r, WarmCoreColor.g, WarmCoreColor.b, 0f);

            beam.OuterRenderer.color = startOuter;
            beam.CoreRenderer.color = startCore;

            float coreRatio = CoreBeamThickness / OuterBeamThickness;
            beam.CoreRenderer.transform.localScale = isHorizontal
                ? new Vector3(1f, coreRatio, 1f)
                : new Vector3(coreRatio, 1f, 1f);

            Vector3 startScale = isHorizontal
                ? new Vector3(0.18f, OuterBeamThickness, 1f)
                : new Vector3(OuterBeamThickness, 0.18f, 1f);
            Vector3 fullScale = isHorizontal
                ? new Vector3(fullLength, OuterBeamThickness, 1f)
                : new Vector3(OuterBeamThickness, fullLength, 1f);
            Vector3 endTaperScale = isHorizontal
                ? new Vector3(fullLength, 0.04f, 1f)
                : new Vector3(0.04f, fullLength, 1f);

            beam.Transform.localScale = startScale;

            Sequence seq = Sequence.Create()
                .Group(Tween.LocalPosition(beam.Transform, finalCenter, SweepTravelDuration, Ease.OutQuad))
                .Group(Tween.Scale(beam.Transform, fullScale, SweepTravelDuration, Ease.OutQuad))
                .Chain(Tween.Scale(beam.Transform, endTaperScale, SweepFadeDuration, Ease.InQuad))
                .Group(Tween.Color(beam.OuterRenderer, endOuter, SweepFadeDuration, Ease.InQuad))
                .Group(Tween.Color(beam.CoreRenderer, endCore, SweepFadeDuration, Ease.InQuad))
                .OnComplete(this, fx => fx.ReleaseBeam(beam));

            _activeSequences.Add(seq);
        }

        private void PrewarmBeams(int count)
        {
            while (_beamPool.Count < count)
            {
                SweepBeamInstance beam = CreateBeamInstance();
                beam.Root.SetActive(false);
                _beamPool.Push(beam);
            }
        }

        private SweepBeamInstance CreateBeamInstance()
        {
            var root = new GameObject("SweepBeamFX");
            root.transform.SetParent(_fxRoot != null ? _fxRoot : transform, false);

            var outerSr = root.AddComponent<SpriteRenderer>();
            outerSr.sprite = _solidSquareSprite;
            outerSr.sortingOrder = OuterBeamSortingOrder;

            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(root.transform, false);
            coreGo.transform.localScale = new Vector3(1f, CoreBeamThickness / OuterBeamThickness, 1f);

            var coreSr = coreGo.AddComponent<SpriteRenderer>();
            coreSr.sprite = _solidSquareSprite;
            coreSr.sortingOrder = CoreBeamSortingOrder;

            return new SweepBeamInstance
            {
                Root = root,
                Transform = root.transform,
                OuterRenderer = outerSr,
                CoreRenderer = coreSr
            };
        }

        private void ReleaseBeam(SweepBeamInstance beam)
        {
            if (beam == null || beam.Root == null)
            {
                return;
            }

            _activeBeams.Remove(beam);
            beam.Root.SetActive(false);
            _beamPool.Push(beam);
        }

        private void PrewarmRings(int count)
        {
            while (_ringPool.Count < count)
            {
                SpriteRenderer sr = CreateRingInstance();
                sr.gameObject.SetActive(false);
                _ringPool.Push(sr);
            }
        }

        private SpriteRenderer CreateRingInstance()
        {
            var go = new GameObject("BlastRingFX");
            go.transform.SetParent(_fxRoot != null ? _fxRoot : transform, false);
            return go.AddComponent<SpriteRenderer>();
        }

        private SpriteRenderer AcquireRing()
        {
            SpriteRenderer sr = _ringPool.Count > 0 ? _ringPool.Pop() : CreateRingInstance();
            sr.gameObject.SetActive(true);
            _activeRings.Add(sr);
            return sr;
        }

        private void ReleaseRing(SpriteRenderer sr)
        {
            if (sr == null)
            {
                return;
            }

            _activeRings.Remove(sr);
            sr.gameObject.SetActive(false);
            _ringPool.Push(sr);
        }

        public void StopAllEffects()
        {
            for (int i = 0; i < _activeSequences.Count; i++)
            {
                if (_activeSequences[i].isAlive)
                {
                    _activeSequences[i].Stop();
                }
            }
            _activeSequences.Clear();

            for (int i = 0; i < _activeBeams.Count; i++)
            {
                if (_activeBeams[i].Root != null)
                {
                    _activeBeams[i].Root.SetActive(false);
                    _beamPool.Push(_activeBeams[i]);
                }
            }
            _activeBeams.Clear();

            for (int i = 0; i < _activeRings.Count; i++)
            {
                if (_activeRings[i] != null)
                {
                    _activeRings[i].gameObject.SetActive(false);
                    _ringPool.Push(_activeRings[i]);
                }
            }
            _activeRings.Clear();
        }

        private void OnDisable()
        {
            StopAllEffects();
        }

        private void OnDestroy()
        {
            StopAllEffects();
        }
    }
}
