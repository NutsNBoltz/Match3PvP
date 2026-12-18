# Match3PvP — Engineering Standards & Architecture Law

> **Authority:** Rank 2 binding engineering law for `Match3PvP` (Unity 6 2D URP · C# · PrimeTween 1.5.2 · UGS Phase 4+). Alongside `MASTER_PLAN.md` (Rank 1), this document overrides all vision (`GAME_DESIGN_DOCUMENT.md`) and deferred (`POST_MVP_FEATURES.md`) notes.
> **Core Principle:** Protect determinism, input responsiveness, PvP fairness, and economy integrity with the simplest direct design. Zero speculative abstractions, zero client-trusted economy state, and zero Unity leakage into `Core/`.

---

## 1. State Ownership Table

Every piece of runtime and persistent state has **exactly one canonical owner**. Consumers may only read snapshots or subscribe to ordered events—never mutate another layer's state.

| State Domain | Canonical Owner | Allowed Consumers & Access Pattern | Forbidden Pattern |
|---|---|---|---|
| **Board grid, `tileId` counter, seeded RNG, match/cascade rules** | `Assets/Scripts/Core/` (`BoardState`, `MatchDetector`) | `View/` reads initial `BoardSnapshot` + `List<BoardEvent>`; future Bot reads read-only grid query API | `View/` mutating tiles directly or keeping a second authoritative grid |
| **Active player (`0`/`1`), moves left (`5`), P1/P2 scores** | `Assets/Scripts/Core/` (`TurnState`) | `UI/` (`MatchHudView`) updates strictly from `TurnChangedEvent` / initial snapshot | `UI/` decrementing moves or adding points independently |
| **Input lock (`_isAnimating`)** | `Assets/Scripts/View/` (`AnimationQueue` / `BoardView`) | `InputHandler` queries `_isAnimating` before dispatching pointer/drag/swipe swaps | Putting input locks or timers inside `Core/` |
| **Tile transforms, sprite pools, PrimeTween handles, VFX/SFX** | `Assets/Scripts/View/` (`BoardView`, `TileView`, `EffectsView`) | Internal to `View/`; zero gameplay authority | Letting tween completion decide match rules or scores |
| **Matchmaking, seed handshake, remote move sync** *(Phase 4+)* | `Assets/Scripts/Network/` (UGS Matchmaker / Relay adapters) | Feeds validated seeds and `SwapCommand`s into `Core/`; broadcasts local moves | Bypassing `Core/` to apply remote board patches directly to `View/` |
| **Player profile, trophies, currencies, cosmetics, IAP/ad entitlements** *(Phase 5+)* | Server / UGS Cloud Save & Economy service | Client holds read-only cached projection for `UI/` | Client-side currency math, unverified receipt grants, or `PlayerPrefs` wallets |
| **Local UX preferences** *(volume, haptics, reduced motion)* | Thin adapter in `UI/` or `View/` (versioned schema) | Read by audio/FX/input components | Reading `PlayerPrefs` inside `Core/` |

---

## 2. SOLID & Seam Law

### 2.1 Compile-Time Seam Enforcement
- **`Assets/Scripts/Core/`** must compile under `Match3PvP.Core.asmdef` with `"noEngineReferences": true`. Any `using UnityEngine`, `using UnityEngine.UI`, `using PrimeTween`, or UGS SDK reference in `Core/` is a hard build failure.
- **Strict Dependency DAG:**
  - `Core/` → *nothing* (BCL / standard C# only).
  - `View/` → `Core/`, `UnityEngine`, `PrimeTween`.
  - `UI/` → `Core/` (read-only DTOs/events), `UnityEngine.UI` / `TMPro`. Never reaches into `BoardView`'s tile array.
  - `Network/` *(Phase 4+)* → `Core/`, UGS packages. Never reaches into `View/` transforms.

### 2.2 Single Gameplay Pipeline (Liskov / Adapter Law)
- Local pass-and-play (Slice 0), Single-Player/Bot (Phase 2), and UGS 1v1 PvP (Phase 4) **must** all drive the exact same `Core/` → `List<BoardEvent>` → `View/` pipeline.
- **Forbidden:** Creating a parallel "local-only" match loop, duplicating match-3 detection in `View/`, or branching core cascade rules inside `MonoBehaviour`s.

### 2.3 Additive Extensibility (Open/Closed)
- Extend `BoardEvent` by adding new immutable event subclasses (e.g., `BoardReshuffledEvent`, future `SpecialSpawnedEvent`) rather than mutating existing Slice 0 event fields or overloading `ClearEvent` with unrelated semantics.
- Avoid static global singletons (`GameManager.Instance`), `SendMessage`, or reflection-based event buses. Pass explicit references via inspector `[SerializeField]` or constructor injection.

---

## 3. C# & Unity 6 Hygiene

### 3.1 Naming & Encapsulation
- **Identifiers:** `PascalCase` for types, methods, properties, events, and public `const` fields (`BoardWidth`, `MovesPerTurn`); `_camelCase` for private and `[SerializeField]` fields; `camelCase` for locals and parameters; `I` prefix for interfaces.
- **Inspector fields:** Always `[SerializeField] private`, never public mutable fields. Validate required references in `Awake()` and fail loudly with `Debug.LogError` if a prefab wiring is missing.
- **Guard clauses & docs:** Validate grid bounds (`0 <= x < BoardWidth`, `0 <= y < BoardHeight`) and Manhattan adjacency (`|dx| + |dy| == 1`) at `Core/` entry points. Add concise XML doc comments on public `Core/` methods and brief *why* comments on non-obvious math or deterministic traversal order.

### 3.2 Hot-Path, WebGL & IL2CPP Discipline
- **Zero per-frame / per-cascade churn:**
  - Cache component and grid references on initialization; never call `FindFirstObjectByType`, `GameObject.Find`, or `GetComponent` inside `Update()` or `BoardEvent` playback loops.
  - Avoid LINQ (`Select`, `Where`, `OrderBy`, `ToList`) in `Update()`, `MatchDetector`, or `AnimationQueue` hot paths to prevent GC allocations on mobile and WebGL.
  - Reuse pre-allocated scratch buffers/lists inside `MatchDetector` where practical.
- **IL2CPP / iOS Cloud Build & WebGL AOT safety:**
  - Never use `System.Reflection`, `dynamic`, or `Expression.Compile` at runtime (breaks AOT/code-stripping on iOS and inflates WebGL WASM size).
  - Never block the main thread (`Thread.Sleep`, `Task.Wait()`, `.Result`)—WebGL is single-threaded and will hard-freeze the browser tab.

### 3.3 PrimeTween 1.5.2 Lifecycle & Cancellation Law
- **Zero overlapping tweens:** Every `TileView` tracks its active movement/scale `Tween` or `Sequence` handle. Before starting a conflicting tween on the same tile, complete or stop the active handle (`if (_moveTween.isAlive) _moveTween.Complete();`).
- **Zero-allocation target-bound callbacks:** Prefer PrimeTween's target-bound callback overloads (passing `target: this` into `OnComplete` / `ChainCallback`) so closures do not allocate and callbacks automatically skip if the target `MonoBehaviour` is destroyed.
- **No `async void` playback loops:** Drive `List<BoardEvent>` playback through a tracked PrimeTween `Sequence` chain (or a single cancellable coroutine stopped in `OnDestroy()`). Never fire-and-forget `async void` methods that survive scene teardown.
- **Guaranteed `_isAnimating` unlock:**
  - Set `_isAnimating = true` synchronously **before** dispatching the first tween.
  - Guarantee `_isAnimating = false` on every exit path: normal sequence completion, `InvalidSwapEvent` bounce-back, empty event list, caught playback error, and `OnDisable()` / `OnDestroy()`.
  - On `OnDestroy()`, stop the active master `Sequence` cleanly so no callback fires on a torn-down scene (`MissingReferenceException` = hard bug).

---

## 4. Determinism, Netcode & Anti-Cheat Boundaries

### 4.1 Deterministic RNG & Traversal Parity
- **Single RNG source:** Each match creates one `System.Random(seed)` owned by `BoardState`.
- **Forbidden in `Core/`:** `UnityEngine.Random`, `Guid.NewGuid()`, `DateTime.UtcNow`, `Environment.TickCount`, floating-point score math, or iterating unordered `HashSet<T>` / `Dictionary<K, V>` when consuming RNG or emitting events.
- **Canonical traversal order:** Always iterate `x = 0..BoardWidth - 1`, then `y = 0..BoardHeight - 1` for board generation, match collection, gravity collapse, refill spawns, and deadlock reshuffles.
- **Cross-platform replay guarantee:** Given the same `(matchSeed, isPvP)` and ordered swap list, `Core/` must produce bit-identical `BoardEvent` sequences and final scores across Linux, Android, WebGL, and iOS.

### 4.2 PvP Fairness Wall (`IsPvP`)
- When `IsPvP == true`, token generation, refills, and deadlock reshuffles **must** be strictly uniform across the `ColorCount = 6` base colors.
- Weighted drops, streak pity curves, or bot rubber-banding are **strictly forbidden** when `IsPvP == true` and may only exist in Phase 2+ behind an explicit `if (!IsPvP)` gate covered by a dedicated fairness regression test.
- Monetization (Phase 5+) is strictly non-pay-to-win: no paid stat boosts or rigged PvP refills, and zero forced interstitial ads.

### 4.3 Network, Economy & Idempotency Rules *(Phase 4–5)*
- **Authoritative validation:** Remote moves must be validated for active player turn, bounds, and board state digest before advancing `Core/`. Never trust client-reported match winners, trophy deltas, or currency balances.
- **Idempotency keys:** Every rewarded-ad completion, IAP receipt validation, Battle Pass claim, and Cloud Save economy write must carry a unique transaction/idempotency ID so retries after mobile disconnects never double-grant or silently drop rewards.
- **Safe logging:** Never log UGS auth tokens, session tickets, player emails/PII, or raw App Store / Google Play receipt payloads in any build configuration.

---

## 5. Performance & Error-Boundary Rules

### 5.1 Mobile, WebGL & 16 GB Linux Dev Budget
- **Frame budget:** Target locked **60 FPS** (`< 8 ms` CPU frame time during multi-step cascades) on mid-tier Android USB devices and WebGL.
- **Object pooling:** `BoardView` pools and reuses `TileView` instances (64 active + refill reserve) and clears/rebinds them by `tileId` on `GravityDropEvent`. Never `Instantiate` or `Destroy` tile prefabs during a match. Pool pop/burst FX similarly.
- **Memory discipline:** Keep textures compressed/atlased appropriately for 2D URP so WebGL WASM heap and the 16 GB RAM Linux dev machine stay lean.

### 5.2 Error Isolation
- **Cosmetic failures cannot break gameplay:** Missing audio clips, unhooked optional VFX prefabs, or HUD text formatting issues must log a warning/error and degrade gracefully—never throw out of `AnimationQueue`, corrupt `BoardState`, or leave `_isAnimating == true`.
- **Invalid input is data, not an exception:** Out-of-bounds clicks, rapid double-taps, or stale network swaps return empty event lists or `InvalidSwapEvent` cleanly without throwing.

### 5.3 Forbidden Shortcuts
- No `Time.timeScale = 0` hacks to pause board animations.
- No `WaitForSeconds(...)` guessing PrimeTween durations—chain steps directly via `Sequence.Create()` / `Chain()` / `Group()`.
- No polling `BoardState` inside `Update()` to detect visual changes.
- No unrequested edits to `ProjectSettings/`, `Packages/`, or `.unity` scene files.

---

## 6. Minimum Verification Matrix

Every code change must keep its corresponding verification tier green before moving on:

| Layer / Target | Mandatory Checks | Pass Condition |
|---|---|---|
| **`Core/` Headless (NUnit / Edit Mode)** | Compile `Match3PvP.Core.asmdef` (`noEngineReferences: true`); 100-seed spawn sweep; bounds/non-adjacent guards; invalid swap immutability; L/T/cross deduplication; gravity `tileId` continuity; forced deadlock reshuffle; 5-move turn switch. | 100% pass, zero warnings/errors, zero Unity references. |
| **Determinism & Fairness (`Tests/Core/`)** | Dual-instance replay test (same seed + 30+ swaps); `IsPvP == true` uniform distribution sanity check. | Identical `BoardEvent` stream, `tileId`s, grid, and scores; zero rigged bias in PvP. |
| **`View/` & `UI/` Play Mode Smoke** | Rapid-tap & drag spam during valid swaps, invalid swaps, and 2+ step cascades; scene reload mid-animation. | Input stays locked while `_isAnimating == true`, unlocks cleanly on every path, zero `MissingReferenceException`, zero stuck/orphaned tiles, zero red Console errors. |
| **Target Builds (Slice 0 Gate)** | Export **WebGL** share build and/or **Android USB** debug APK from Linux dev machine; play ≥ 2 full 5-move turns. | Clean build, responsive touch/pointer input, smooth 60 FPS cascades, accurate P1/P2 score & move pip transitions. |
