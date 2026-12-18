# Match3PvP — Master Implementation Plan & System Specifications

> **Working Title:** `Match3PvP` (display name and bundle ID are changeable prior to store submission).
> **Primary Pitch:** A fair, tactile, low-glare 1v1 turn-based shared-board Match-3 duel inspired by *Match Masters*, paired with a low-pressure Single-Player Track and a Timber Camp aesthetic.
> **Target Stack & Pipeline:** Unity 6 (2D URP) · C# · PrimeTween 1.5.2 · UGS (Relay, Matchmaker, Cloud Save — Phase 4+) · Linux dev (16 GB RAM) → Android USB daily test & WebGL friend share link → iOS Cloud Build (no local Xcode).

---

## 1. Authority & Precedence

`MASTER_PLAN.md` is the **Rank 1 canonical implementation specification**. When any two project documents disagree, the higher-ranked document wins unconditionally:

| Rank | Document | Authority Scope |
|---|---|---|
| **1** | **`MASTER_PLAN.md`** *(this file)* | Frozen constants, `BoardEvent` contracts, edge-case rules, folder layout, Slice 0 smoke gate, phase exit criteria, and serialization boundaries. |
| **2** | **`ENGINEERING_STANDARDS.md`** | Binding engineering law: state ownership, SOLID/seam boundaries, C#/Unity 6 style, PrimeTween lifecycle hygiene, determinism, and security/fairness rules. |
| **3** | **`ARCHITECTURE.md`** | System topology: seed sync protocol, UGS Relay/Matchmaker vs. bot fallback, and persistence/economy trust boundaries. |
| **4** | **`GAME_DESIGN_DOCUMENT.md`** | Pitch-level vision: Timber Camp feel, 5-move duel pacing, Single-Player Track, and opt-in monetization direction. **Never overrides locked constants or contracts.** |
| **5** | **`POST_MVP_FEATURES.md`** | Explicitly deferred backlog (Wilds, special pieces, bonus-move forging, boosters, Arena 2/3 twists, Battle Pass, iOS TestFlight). **Out of bounds until promoted by phase gate.** |

- **`GEMINI.md`** is the operational session-rules wrapper that enforces this hierarchy, the 6-rung anti-overengineering gate, and the session-start checklist before any code is written.
- **Change Control:** Locked Slice 0 constants and `BoardEvent` signatures may only be changed by an explicit update to `MASTER_PLAN.md` approved by the developer—never silently altered inside code.

---

## 2. Canonical Constants & Event Contracts

### 2.1 Frozen Slice 0 Constants (`Assets/Scripts/Core/BoardConstants.cs`)

| Constant / Type | Locked Value | Notes |
|---|---|---|
| `BoardWidth` | `8` | Columns `x ∈ [0, 7]`, left-to-right. |
| `BoardHeight` | `8` | Rows `y ∈ [0, 7]`, bottom-to-top (`(0, 0)` is bottom-left). |
| `ColorCount` | `6` | Slice 0 base colors only; no Wilds or blockers. |
| `MovesPerTurn` | `5` | Decrements **only** on valid swaps that produce ≥ 1 match. |
| `RoundsPerMatch` | `3` | Each round = 1 full turn for P1 + 1 full turn for P2 (6 turns / 30 moves total); highest score wins. |
| `IsPvP` | `bool` (match config) | When `true`, RNG refills and reshuffles are strictly uniform and un-rigged. Weighted drops or rubber-banding are forbidden when `IsPvP == true`. |
| `BasePointsPerTile` | `1` | Pure integer scoring: `1 token = 1 pt` (`pointsEarned = cells.Count * BasePointsPerTile`). |

```csharp
public enum TokenColor : byte
{
    Blue = 0,
    Red = 1,
    Green = 2,
    Yellow = 3,
    Purple = 4,
    Orange = 5
}
```

### 2.2 `BoardEvent` Hierarchy (`Assets/Scripts/Core/BoardEvents.cs`)

`Assets/Scripts/Core/` is 100% pure C# (zero `UnityEngine`, `UnityEngine.UI`, or `PrimeTween`). Every swap resolves synchronously inside `Core/` and returns an ordered `List<BoardEvent>` consumed sequentially by `Assets/Scripts/View/`:

1. **`abstract class BoardEvent`** — Immutable base type for all playback events.
2. **`SwapEvent(int x1, int y1, int x2, int y2)`** — Emitted first for a valid adjacent swap that yields at least one match-3+.
3. **`InvalidSwapEvent(int x1, int y1, int x2, int y2)`** — Emitted for a valid in-bounds adjacent swap that yields zero matches. Board state is restored untouched; move counter does **not** decrement.
4. **`ClearEvent(int cascadeStep, int pointsEarned, IReadOnlyList<(int x, int y)> cells)`** — Emitted once per cascade step (`cascadeStep` is 1-based). `cells` contains deduplicated coordinates sorted deterministically (`x` ascending, then `y` ascending).
5. **`GravityDropEvent(int cascadeStep, IReadOnlyList<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> moves)`** — Emitted immediately after each `ClearEvent`.
   - Existing tiles collapsing downward have `0 <= fromY < BoardHeight` and retain their original `tileId`.
   - Newly refilled tiles spawn above the board with `fromY >= BoardHeight` (stacked deterministically per column: first spawn at `BoardHeight`, second at `BoardHeight + 1`, etc.) and receive a monotonically increasing `tileId` from `BoardState`.
6. **`BoardReshuffledEvent(IReadOnlyList<(int x, int y, int tileId, TokenColor color)> tiles)`** *(deadlock safety)* — Emitted **only** if a settled board has zero legal swaps remaining; provides the deterministically reshuffled board snapshot so `View/` can animate/sync without polling `Core/` internals.
7. **`TurnChangedEvent(int activePlayerIndex, int movesRemaining, int p1Score, int p2Score)`** — Emitted **once** after a valid swap's entire cascade (and any deadlock reshuffle) has settled.
   - If `movesRemaining > 0`, `activePlayerIndex` stays the same.
   - When `movesRemaining` reaches `0`, `activePlayerIndex` toggles (`0 ↔ 1`) and `movesRemaining` resets to `MovesPerTurn` (`5`).

### 2.3 Edge-Case & Determinism Rules

- **Out-of-bounds & non-adjacent guards:** If `(x1, y1)` or `(x2, y2)` is outside `[0, BoardWidth - 1] × [0, BoardHeight - 1]`, or if `Math.Abs(x1 - x2) + Math.Abs(y1 - y2) != 1`, `Core/` rejects the request immediately, mutates nothing, and returns an empty `List<BoardEvent>` (no exception thrown on bad UI/network input).
- **Initial board spawn:** Generated column-by-column (`x = 0..7`), bottom-to-top (`y = 0..7`) using a single `System.Random(seed)`. Must guarantee **zero** pre-existing 3-in-a-row matches and **at least one** legal swap.
- **L / T / Cross match deduplication:** Horizontal and vertical runs of length ≥ 3 detected in the same cascade step are merged into a single deduplicated cell list before clearing and scoring—no tile is ever cleared or scored twice in one step.
- **Scoring:** Deterministic integer math: `pointsEarned = cells.Count * BasePointsPerTile` (`1 token = 1 pt`). Points credit the `activePlayerIndex` who initiated the swap.
- **Deterministic traversal:** Never iterate unordered `HashSet<T>` or `Dictionary<K, V>` when consuming `System.Random` or building `BoardEvent` lists. Always traverse columns `x = 0..7` and rows `y = 0..7`.
- **Deadlock (zero-moves) reshuffle:** After every cascade settles, `Core/` checks for at least one legal adjacent swap. If none exist, `Core/` reshuffles tile colors deterministically with the match's `System.Random` until there are zero 3-matches and ≥ 1 legal swap (with a bounded retry cap + deterministic constructive fallback so an infinite loop is mathematically impossible), then emits `BoardReshuffledEvent`.
- **No mid-turn mutation from `View/`:** `View/` never writes to `BoardState` or `TurnState`. All visual state is a pure projection of the initial board snapshot plus the ordered `BoardEvent` stream.

### 2.4 Timber Camp Reference Palette (View / UI Only)

| Role | Hex | Usage |
|---|---|---|
| Backdrop / Slate | `#1F282B` | Low-glare background canvas |
| Recessed Board Tray | `#2D241E` | 8×8 grid recessed well |
| Frame / Wood | `#7D5432` | Timber border trim |
| Muted Brass | `#B88B4A` | Hardware accents, turn frame highlights |
| UI Cards / Parchment | `#DFD3BC` | Player score cards, move pip containers |
| Accents | `#F2B84B` / `#4EA3E8` | Amber gold (active turn/highlights) · River blue (secondary) |

*(Each of the 6 token colors must also have a distinct silhouette/icon shape so the board remains readable under color-vision deficiency and low-glare mobile lighting.)*

---

## 3. Slice 0 Mandatory Smoke Gate

**Hard Gate:** Every item below must pass before any Phase 1+ feature work begins.

| # | Gate Check | Pass Criteria |
|---|---|---|
| **SG-1** | **Headless `Core/` Isolation** | `Assets/Scripts/Core/` compiles cleanly with zero `using UnityEngine`, `using UnityEngine.UI`, or `using PrimeTween` references (enforced via `Match3PvP.Core.asmdef` with `noEngineReferences: true`). |
| **SG-2** | **Clean Initial Spawn** | Across ≥ 100 distinct seeds in `Assets/Tests/Core/`, every initialized `8x8` board has **0** pre-existing 3-matches and **≥ 1** legal swap. |
| **SG-3** | **Deterministic Seed Replay** | Two independent `Core/` instances initialized with the same seed and fed the same swap sequence produce identical `BoardEvent` lists, identical `tileId`s, identical final grids, and identical scores. |
| **SG-4** | **Swap, Cascade & Edge Cases** | Automated tests verify: out-of-bounds/non-adjacent no-op; invalid swap emits `InvalidSwapEvent` with zero state change and zero move decrement; valid swap clears 3+, deduplicates L/T/cross shapes, drops/refills with unique `tileId`s, scores cascades accurately, and resolves forced deadlocks deterministically. |
| **SG-5** | **Turn Accounting** | `5` valid swaps decrement `movesRemaining` (`5 → 4 → 3 → 2 → 1 → 0`), switch `activePlayerIndex` (`0 ↔ 1`), reset moves to `5`, and credit each player's score independently without desync. |
| **SG-6** | **Input Lock & PrimeTween Hygiene** | In Play Mode, `BoardView` / `AnimationQueue` sets `_isAnimating = true` before playback, blocks all pointer/drag/swipe inputs during swaps and multi-step cascades, and reliably restores `_isAnimating = false` on completion, `InvalidSwapEvent`, and scene reload (zero `MissingReferenceException`, zero orphaned/stuck tiles). |
| **SG-7** | **Target Build Health** | Unity Console shows **zero red errors**; a playable **WebGL** share build (and/or **Android USB** debug build) exports cleanly from the 16 GB RAM Linux dev machine and runs the full 5-move local pass-and-play loop. |

---

## 4. Canonical `Assets/` Folder Layout

Keep every file in its single canonical seam. Do **not** invent parallel top-level folders (e.g., `Managers/`, `Helpers/`, `GameLogic/`, `LocalMode/`).

```text
Match3PvP/
├── GEMINI.md                     # Session rules, 6-rung gate, architectural invariants
├── MASTER_PLAN.md                # Canonical spec, constants, event contracts, phase gates
├── ENGINEERING_STANDARDS.md      # Coding style, ownership map, PrimeTween & fairness law
├── ARCHITECTURE.md               # Topology, UGS seed sync, bot fallback, trust boundaries
├── GAME_DESIGN_DOCUMENT.md       # Vision reference (Timber Camp, feel, future modes)
├── POST_MVP_FEATURES.md          # Deferred backlog (out of bounds until promoted)
└── Assets/
    ├── Art/
    │   ├── Tokens/               # 6 base color sprites with distinct silhouettes
    │   ├── Mascots/              # Deferred (post-Slice 0)
    │   └── Arenas/
    │       └── TimberCamp/       # Slate/wood/brass/parchment base assets
    ├── Audio/                    # Crisp click, swap, pop, cascade chime SFX
    ├── Prefabs/                  # TileView, BoardRoot, MatchHud prefabs
    ├── Scenes/                   # Main/Duel scene (never overwrite unrequested)
    ├── Scripts/
    │   ├── Core/                 # Pure C# ONLY (Match3PvP.Core.asmdef, noEngineReferences: true)
    │   │                         # BoardConstants, BoardEvents, BoardState, MatchDetector, TurnState
    │   ├── View/                 # MonoBehaviours + PrimeTween 1.5.2 (zero rule authority)
    │   │                         # BoardView, TileView, AnimationQueue, EffectsView, InputHandler
    │   ├── UI/                   # Read-only HUD projections
    │   │                         # MatchHudView, PlayerCardView, MovePipsView
    │   └── Network/              # Phase 4+: UGS Relay, Matchmaker, SeedSync, MoveTransport
    └── Tests/
        └── Core/                 # Edit-mode / headless NUnit tests for Core/ invariants
```

### Anti-Duplication Rules
- **Single Gameplay Pipeline:** Local pass-and-play, future Single-Player/Bot matches, and future UGS 1v1 matches **all** drive the exact same `Core/` → `List<BoardEvent>` → `View/` pipeline. Never fork a "local-only" match engine.
- **No Speculative Folders:** Do not create empty placeholder scripts or interfaces in `Network/` or `Mascots/` during Slice 0.

---

## 5. Phased Delivery Roadmap & Exit Criteria

Each phase is **scope-frozen**. Do not pull items forward from a later phase or pre-wire speculative abstractions for them.

| Phase | Scope | Mandatory Exit Criteria | Explicitly Out of Scope |
|---|---|---|---|
| **Phase 0: Slice 0** *(Active — Frozen)* | `8x8` shared grid, `6` base colors, `5` moves/turn, swap → clear → gravity → refill → cascade → score tally, local pass-and-play HUD, basic Timber Camp palette, PrimeTween playback with `_isAnimating` lock. | All **7 Smoke Gate checks (SG-1 through SG-7)** pass; playable WebGL link / Android USB APK tested. | Wilds, special pieces, boosters, bots, Single-Player progression, UGS networking, ads/IAP, Arena 2/3. |
| **Phase 1: Tactile Juice & Audio** | Timber Camp silhouette polish, tuned PrimeTween easing/anticipation/settle curves, cascade pitch-ramping audio, crisp swap/invalid-bounce/clear feedback, floating score pops, mobile touch/swipe ergonomics. | Zero gameplay rule changes; 60 FPS target on mid-tier Android USB device and WebGL; zero GC spikes or tween overlap bugs under rapid input. | New token types, boosters, bots, networking, monetization. |
| **Phase 2: Single-Player Track & Bot** | Deterministic bot move-selector (reads `BoardState` via read-only API, submits swaps through the same `Core/` pipeline), `IsPvP = false` fairness boundary, low-pressure Single-Player Track stages/goals. | Bot never mutates `Core/` directly; `IsPvP == true` path remains 100% un-rigged (verified by test); complete solo loop playable offline. | Live UGS PvP, special pieces/boosters (unless explicitly promoted), IAP/ads. |
| **Phase 3: Match Depth (Specials & Boosters)** | Promoted selectively from `POST_MVP_FEATURES.md`: 4+/5+ special pieces (Line Sweepers, Cross Bursts), Wild/Prismatic tokens, bonus-move forging, and booster charge loop via additive `BoardEvent` subtypes. | Existing Slice 0 tests stay green; deterministic replay holds with special chain reactions; zero `Core/` rewrites that break the `BoardEvent` contract. | Live UGS networking, Arena 2/3 reskins, Battle Pass/IAP. |
| **Phase 4: UGS 1v1 Live Sync** | UGS Matchmaker + Relay transport in `Assets/Scripts/Network/`, deterministic match seed handshake, turn-swap validation, turn timer, reconnect/desync detection, and transparent bot fallback on queue timeout. | Two real devices (Android + WebGL/Editor) complete full 1v1 duels with identical board states on every turn; desync detector catches tampered/divergent moves; no secrets/tokens logged. | Monetization/IAP, iOS store submission, Arena 2/3. |
| **Phase 5: Meta, Monetization & Ship** | Cloud Save profile & trophy ladder, opt-in rewarded ads, starter bundle / cosmetics / Battle Pass (server-validated), Arena 2/3 twists, and iOS Cloud Build / TestFlight pipeline. | Zero client-trusted currency/receipt mutations; zero forced interstitials; Android + iOS Cloud Build artifacts signed and verified. | — |

### Scope-Freeze Rule for AI Sessions
If a prompt asks for a Slice 0 task, **do not** add `TokenType.Wild`, `IBoosterService`, `INetworkTransport`, `ScriptableObject` theme databases, or `PlayerPrefs` save wrappers "to prepare for later." Build only what the active phase requires.

---

## 6. Data & Serialization Boundaries

Keep persistence and wire formats completely outside `Assets/Scripts/Core/`:

1. **`Core/` Stays Serialization-Free:** `Core/` exposes plain immutable structs/DTOs (e.g., `MatchConfig`, `BoardSnapshot`, `SwapCommand`, `BoardEvent`) and never references `JsonUtility`, `Newtonsoft.Json`, `PlayerPrefs`, file I/O, or UGS Cloud Save.
2. **Deterministic Match Replay Payload (Versioned):**
   - Any saved or synced match is uniquely represented by:
     - `schemaVersion` (`int`, starts at `1`)
     - `matchSeed` (`int`)
     - `isPvP` (`bool`)
     - `moves`: ordered list of `(int turnIndex, int x1, int y1, int x2, int y2)`
   - Replaying `moves` from `matchSeed` through `Core/` must deterministically reconstruct the exact board, scores, and outcome on any platform (Linux, Android, WebGL, iOS).
3. **Local Preferences vs. Authoritative Economy:**
   - **Local-only (non-sensitive):** Audio volume, haptics toggle, reduced-motion toggle. Stored via a thin adapter in `UI/` or `View/` with `schemaVersion`.
   - **Authoritative (Phase 4/5 — Cloud Save / Server-Validated):** Trophies, coins/gems, unlocked cosmetics, Battle Pass progress, starter bundle ownership, and rewarded-ad/IAP entitlements. Never trust client-reported balances, match outcomes, or unverified store receipts.
4. **Forward-Compatible Schema Versioning:** Every persisted JSON payload and network message carries an explicit integer `schemaVersion` field so future phases can migrate cleanly without breaking existing player saves or replays.
