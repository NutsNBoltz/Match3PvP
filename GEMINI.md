# Match3PvP — Agent & Architectural Session Rules

> **Working Title:** `Match3PvP` (display name and bundle ID changeable prior to store submission).
> **Primary Pitch:** A fair, tactile, low-glare 1v1 turn-based shared-board Match-3 duel inspired by *Match Masters*, paired with a low-pressure Single-Player Track.
> **Core Feel:** "Buttery" tactile PrimeTween animations, crisp audio feedback, readable low-glare Timber Camp UI (distinct silhouettes per color), and transparent rules with zero casino clutter or forced interstitials.
> **Target Stack & Pipeline:** Unity 6 (2D URP) · C# · PrimeTween 1.5.2 · UGS (Relay, Matchmaker, Cloud Save — post-Slice 0) · Linux dev (16 GB RAM) → Android USB daily test & WebGL friend share link → iOS Cloud Build (no local Xcode).

---

## 1. Documentation Authority Order

When specifications conflict, higher-ranked documents win unconditionally. Vision and deferred docs never override locked constants or architecture law.

| Rank | Document | Role & Binding Scope |
|---|---|---|
| **1** | **`MASTER_PLAN.md`** | **Canonical implementation spec:** Frozen Slice 0 constants (`8x8`, `6` colors, `5` moves/turn), `BoardEvent` contracts, folder seams, and Slice 0 smoke gate. |
| **2** | **`ENGINEERING_STANDARDS.md`** | **Binding engineering law:** State ownership map, SOLID/seam boundaries, C# & Unity 6 style, PrimeTween hygiene, determinism, fairness, and verification rules. |
| **3** | **`ARCHITECTURE.md`** | **System topology:** Deterministic seed synchronization, UGS Relay/Matchmaker vs. bot fallback, and persistence/economy trust boundaries. |
| **4** | **`GAME_DESIGN_DOCUMENT.md`** | **Vision reference (non-canonical for constants):** Timber Camp aesthetic, 5-move duel feel, Single-Player Track, and future opt-in monetization direction. |
| **5** | **`POST_MVP_FEATURES.md`** | **Explicitly deferred backlog:** Wild/Prismatic tokens, special pieces, bonus-move forging, boosters, Arena 2/3 twists, Battle Pass, and iOS TestFlight. Do not implement unless explicitly promoted. |

---

## 2. Mandatory Session-Start Checklist

Complete these checks **before** creating or editing any script, prefab, or test:

1. **Read the binding pair:** Read `MASTER_PLAN.md` and `ENGINEERING_STANDARDS.md` to confirm current constants, `BoardEvent` signatures, and ownership rules.
2. **Verify active slice scope:** Confirm the requested task belongs to **Slice 0** (Section 5) or an explicitly approved promotion from `MASTER_PLAN.md`. Reject or defer `POST_MVP_FEATURES.md` scope creep.
3. **Locate the canonical seam:** Map every change to its single owner:
   - Pure rules & state → `Assets/Scripts/Core/`
   - PrimeTween playback & board visuals → `Assets/Scripts/View/`
   - HUD & turn/score projections → `Assets/Scripts/UI/`
   - Transport & matchmaking (later) → `Assets/Scripts/Network/`
   - Headless verification → `Assets/Tests/Core/`
4. **Extend the single path:** Build on the existing Slice 0 `Core/` → `List<BoardEvent>` → `View/` pipeline. Never create a parallel "local-only" gameplay loop or duplicate board state in `View/`.
5. **Protect engine & build state:** Confirm the change does not require modifying `ProjectSettings/`, `Packages/`, or `.unity` scenes unless the user explicitly asked for it.
6. **Check baseline health:** After edits, ensure `Core/` compiles cleanly without Unity references, `Core/` sanity/edit-mode tests stay green, and the Unity Console has zero red errors.

---

## 3. Build Only What Match3PvP Needs (6-Rung Gate)

Before adding a class, package, service, or abstraction, stop at the **first rung that holds**:

- **Rung 0 — Delete or simplify first:** Remove dead, redundant, or superseded code instead of preserving parallel code paths or feature-flagged legacy loops.
- **Rung 1 — Scope & slice gate:** Does this directly advance Slice 0 or an approved `MASTER_PLAN.md` milestone? If it belongs to `POST_MVP_FEATURES.md` (Wilds, special pieces, boosters, bots, live UGS, ads/IAP), do not build it or pre-wire speculative hooks for it.
- **Rung 2 — Reuse existing seams:** Place logic inside the existing `Core/`, `View/`, `UI/`, or `Network/` boundaries rather than inventing new top-level folders, managers, or service locators.
- **Rung 3 — Prefer platform & installed primitives:** Use standard C# collections, `System.Random`, Unity 6 built-ins, and PrimeTween 1.5.2 directly. Do not build custom tween wrappers, custom event buses, or DI containers.
- **Rung 4 — Smallest direct change:** Write concrete, readable code first. No ScriptableObject config layers, reflection, generic factories, or plugin registries until a second concrete consumer exists.
- **Rung 5 — Verify on the real target constraints:** Confirm the change is WebGL-safe (no threads/blocking waits), IL2CPP/iOS-safe (no runtime codegen/reflection), and lightweight on a 16 GB RAM Linux dev machine.

---

## 4. Failure Modes, Edge Cases & Architectural Invariants

These invariants prevent the highest-cost bugs in a deterministic, turn-based, shared-board Match-3 game:

### 4.1 Headless `Core/` Isolation
- **Invariant:** `Assets/Scripts/Core/` is 100% pure C#. Zero `MonoBehaviour` inheritance and zero `using UnityEngine`, `using UnityEngine.UI`, or `using PrimeTween`.
- **Failure mode prevented:** Coupling match resolution to Unity frame ticks, `Transform` positions, or coroutine timing makes headless testing impossible and causes 1v1 client desync when frame rates differ between Android, WebGL, and iOS.

### 4.2 Deterministic RNG & Cross-Platform Replay Safety
- **Invariant:** All board generation, refills, and reshuffles in `Core/` consume a single seeded `System.Random(seed)` in a **strictly deterministic traversal order** (e.g., column `x = 0..7`, row `y = 0..7`).
- **Forbidden in `Core/`:** `UnityEngine.Random`, `Guid.NewGuid()`, `DateTime.UtcNow`, or iterating unordered `HashSet<T>` / `Dictionary<K,V>` to consume RNG or emit events.
- **Failure mode prevented:** Two players sharing the same match seed diverging on turn 3 because refill order depended on hash-bucket iteration or framerate-driven RNG calls.

### 4.3 PvP Fairness Wall
- **Invariant:** When `IsPvP == true`, refills and board generation must be strictly uniform and un-rigged. Weighted drops, pity curves, or bot rubber-banding are strictly forbidden in ranked 1v1 PvP and may only exist behind an explicit `IsPvP == false` gate in future non-PvP modes.
- **Failure mode prevented:** Accidental leakage of solo/bot tuning into competitive PvP, violating player trust and breaking symmetric replay verification.

### 4.4 Shared-Board & Cascade Correctness
- **Initial spawn:** Board must initialize with **zero** pre-existing 3-in-a-row matches and **at least one** legal swap.
- **Atomic cascade steps:** Overlapping horizontal/vertical matches (L, T, or cross shapes) must be deduplicated into a single `ClearEvent` per cascade step so cells are never double-scored or double-cleared.
- **Stable tile identity (`tileId`):** Gravity collapse and new tile spawns in `GravityDropEvent` must preserve unique `tileId`s so `View/` tweens existing tile GameObjects cleanly without visual teleportation or leaked/orphaned instances.
- **Turn & move accounting:** `MovesPerTurn = 5` decrements **only** on valid swaps. Invalid swaps emit `InvalidSwapEvent`, leave board state unchanged, and never consume a move. `TurnChangedEvent` is emitted only after the entire cascade chain settles.
- **Deadlock safety:** If a cascade settles with zero legal swaps remaining, `Core/` must detect it and resolve deterministically via seeded reshuffle rather than soft-locking the match.

### 4.5 Event-Queue Playback & Input/Animation Race Conditions
- **Invariant:** `Core/` resolves a swap and its full cascade synchronously into an ordered `List<BoardEvent>`. `View/` has zero rule authority; it consumes that list sequentially via PrimeTween.
- **Input lock:** `View/` sets `_isAnimating = true` **before** starting playback (blocking all pointer-down, drag, and swipe dispatch) and guarantees `_isAnimating = false` on completion or early exit (including `InvalidSwapEvent` and scene teardown).
- **PrimeTween & lifecycle hygiene:**
  - Use `Sequence.Create()` for multi-step beats; never overlap conflicting position/scale tweens on the same tile without stopping/completing the active tween handle first.
  - Guard all tween callbacks against destroyed targets (`if (this == null)` / alive checks) so scene transitions never throw `MissingReferenceException` or leave `_isAnimating` permanently stuck `true`.
  - Avoid `async void` fire-and-forget playback loops that cannot be cancelled on `OnDestroy`.
- **Failure mode prevented:** Double-swapping mid-cascade, visual grid diverging from `Core/` grid, phantom tiles stuck between cells, or permanent input deadlock on WebGL/mobile touch.

### 4.6 Engine, Platform & Security Boundaries
- **No unrequested engine edits:** Never modify `ProjectSettings/`, `Packages/`, or create/overwrite `.unity` scene files unless explicitly instructed.
- **WebGL & mobile hygiene:** No blocking sleeps (`Thread.Sleep`), no per-frame LINQ/allocations or `FindFirstObjectByType` in hot paths, and prefer pooling/reusing tile views over `Instantiate`/`Destroy` churn.
- **Trust & logging boundaries (post-Slice 0):** Never trust client-reported match outcomes, currencies, or IAP receipts once `Network/` / Cloud Save is wired; never log auth tokens, receipt payloads, or private player identifiers.

---

## 5. Slice 0 Scope Gate (Frozen — Day 1 Playable Loop)

| Area | In Scope (Slice 0) | Out of Scope (Deferred — Do Not Build Yet) |
|---|---|---|
| **Board & Tokens** | `8x8` shared grid; `6` base colors (`Blue=0`, `Red=1`, `Green=2`, `Yellow=3`, `Purple=4`, `Orange=5`) with distinct silhouettes | Wild / Prismatic tokens, Line Sweepers, Cross Bursts, Jam Blocks, Conveyor Rows, Directional Arrows |
| **Core Loop** | Adjacent swap → invalid swap bounce-back OR match-3+ clear → gravity drop → seeded refill → cascade chain → score tally | Bonus-move forging (4+/5+ extra moves), boosters, power-up meters, combo perks |
| **Turn Structure** | `5` moves/turn, local turn swap (`Player 0` ↔ `Player 1`), score tally & move pips HUD | Turn timers, live UGS Relay/Matchmaker networking, reconnect/resync, trophy-scaled bots |
| **Visuals & Feel** | Low-glare Timber Camp palette (`#1F282B` slate, `#2D241E` tray, `#7D5432` wood, `#B88B4A` brass, `#DFD3BC` cards), PrimeTween swap/clear/drop sequences, crisp click/pop audio | Arena 2/3 reskins, animated mascots, cosmetic skins, particle-heavy VFX overhauls |
| **Modes & Meta** | Local pass-and-play / single-board playable loop proving the `Core/` → `View/` contract | Single-Player Track progression, trophies/leagues, Cloud Save, player profiles |
| **Monetization** | None | Rewarded ads (opt-in), starter bundle, Battle Pass, IAP store, economy validation |
| **Build & Test** | Headless `Core/` unit/sanity tests, zero red Unity Console errors, WebGL share build (and/or Android USB debug build) | iOS Cloud Build / TestFlight pipeline, store submission assets, analytics SDKs |
