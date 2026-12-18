# Match3PvP — Post-MVP Features & Expansion Gates

> **Authority:** Rank 5 deferred backlog for `Match3PvP`. Everything in this document is **strictly out of bounds during Slice 0** and may not be implemented, stubbed, or pre-wired until promoted into `MASTER_PLAN.md` (Rank 1).
> **Purpose:** Capture the exact rules, edge cases, architectural seams, and release gates for post-Slice-0 expansions so AI sessions never pull deferred complexity into the MVP early—and when a feature *is* promoted, its hardest failure modes are already solved on paper.

---

## 1. Expansion Rules & Scope-Freeze Discipline

### 1.1 Mandatory Entry Criteria (Before Touching Any Item Here)
No feature in this document may begin until **all three** conditions hold:
1. **Prior Phase Exit Gate Green:** All 7 Slice 0 Smoke Gate checks (`SG-1` through `SG-7` in `MASTER_PLAN.md`) and any prerequisite phase exit criteria pass with zero red Console errors.
2. **Explicit Promotion:** The developer explicitly promotes the feature into `MASTER_PLAN.md` (defining any new `BoardEvent` subtypes and incrementing `schemaVersion`).
3. **Single-Engine Invariant Preserved:** The expansion extends `Assets/Scripts/Core/` additively—never forking a second "special mode" match engine or leaking `UnityEngine` / `PrimeTween` into `Core/`.

### 1.2 Retiring Superseded Slice 0 Scaffolding (Rung 0)
- When a promoted feature replaces a simpler Slice 0 mechanism (e.g., replacing fixed pass-and-play turn switching with `MatchSessionController` routing), **delete the superseded path immediately** rather than leaving feature-flagged legacy loops behind.
- Any rule change that alters board resolution **must** bump `schemaVersion` in replay/network payloads so historical match logs never silently diverge.

---

## 2. Special Pieces, Wilds & Bonus-Move Forging *(Target: Phase 3)*

### 2.1 Mechanics Scope
- **Line Sweeper (Match-4):** Clears its entire row or column when matched or triggered.
- **Cross / Blast Piece (L- or T-Match):** Clears a 3×3 neighborhood or intersecting row + column.
- **Wild / Prismatic Token (Match-5):** Swapping with any base color clears all tiles of that color on the `8x8` board.
- **Bonus-Move Forging:** Forming a 4+ or 5+ match awards `+1` bonus move on the active player's turn (emitted via additive `BonusMoveGrantedEvent`).

### 2.2 Critical Edge Cases & Deterministic Guards
- **Spawn-Origin Protection:** A forged special spawns at the player's swap destination cell (or canonical lowest `(x, y)` for cascade-formed 4+/5+ matches) and is immune from clearing during the same cascade step that forged it.
- **Special-on-Special & Double-Wild Rules:**
  - *Wild + Wild:* Clears the entire `8x8` board once in a single atomic `ClearEvent` (no double-scoring).
  - *Wild + Line Sweeper:* Picks the highest-count base color on the board (tie-broken deterministically by lowest `TokenColor` enum value `0..5`), converts those cells to Line Sweepers, and detonates in canonical `(x, y)` order.
- **Chain-Reaction Cycle Guard:** When one special detonates another, track `visitedTileIds` in a deterministic BFS queue so mutually overlapping specials can **never** trigger an infinite recursion or double-score any cell.
- **Per-Turn Bonus-Move Cap (Anti-Lockout Rule):** Cap forged bonus moves at **`+3` per turn** (hard ceiling of `8` total moves in a single turn) so an extraordinary cascade chain never traps the opponent as a passive spectator for minutes.

### 2.3 Release Gate
- All existing Slice 0 `Tests/Core/` tests remain green.
- Dedicated NUnit tests verify: Wild+Wild full clear, Wild+Sweeper deterministic tie-break, multi-sweeper chain reaction without double-scoring, bonus-move cap enforcement, and dual-instance deterministic replay with specials enabled.

---

## 3. Boosters & Trophy-Scaled Bot System *(Target: Phase 2–3)*

### 3.1 Booster Charge Loop *(Phase 3)*
- Clearing a designated booster color fills an integer charge meter (`0..MaxCharge`) owned by `TurnState` and projected via additive `BoosterChargeEvent`.
- Activating a charged booster submits a standard `BoosterCommand(moveSeq, playerIndex, boosterId, targetX, targetY)` through `Core/` (returning a normal `List<BoardEvent>`). `UI/` never mutates board tiles directly.

### 3.2 Trophy-Scaled Bot Opponent *(Phase 2 & Phase 4 Fallback)*
- **Read-Only Evaluation (`IBoardQuery`):** The bot inspects only the visible `8x8` grid and scores legal swaps deterministically—it **never** peeks at `System.Random` or upcoming refills.
- **Trophy Difficulty Knobs (Skill-Based, Never Rigged):** Scale bot strength via transparent decision-quality parameters (top-1 vs. top-3 swap selection probability, special-forging awareness, denial weight on Move 5, and simulated human think delay).
- **Strict PvP Fairness Isolation:**
  - Any gentle solo-mode refill weighting or rubber-banding is permitted **only** in offline Single-Player Track (`IsPvP == false`) behind an explicit `if (!IsPvP)` guard.
  - Trophy-bearing PvP queue-fallback bots **must** run with `IsPvP == true` (100% uniform, un-rigged RNG).

### 3.3 Release Gate
- Automated fairness test proves `IsPvP == true` produces identical uniform color distributions regardless of bot difficulty or score deficit.
- Bot plays 50 full headless games to completion without throwing, stalling, or issuing illegal swaps.

---

## 4. Arena Reskins & Board Modifiers *(Target: Phase 5)*

### 4.1 Low-Glare Arena Themes
- **Arena 2 (*Dusk Observatory / Stone Hearth*)** and **Arena 3 (*Lantern Pier / River Dock*)** must preserve the Timber Camp readability contract: dark/muted low-glare canvas, recessed high-contrast board well, and colorblind-safe token silhouettes.
- **Asset Budget Trigger:** Adopt Unity Addressables only if added arena art pushes WebGL compressed download above `25 MB` or Android APK above target store size.

### 4.2 Deterministic Board Modifiers
- **Conveyor Rows:** Shift designated rows by 1 cell per tick, emitting `ConveyorShiftEvent`.
- **Jam / Blocker Cells:** Multi-HP cells damaged by adjacent clears, emitting `BlockerDamagedEvent`.
- **Directional Arrows:** Restrict swap axes or alter per-column gravity flow direction.

### 4.3 Migration & Rollback Safety
- Active modifiers are immutable fields in `MatchConfig` (serialized with `schemaVersion` in the match start/replay payload).
- Fixed deterministic resolution order: `Swap → Match/Clear → Gravity/Refill → Modifier Tick → Cascade Check → Deadlock Check`.
- Hard cascade/modifier ceiling (`MaxResolutionSteps = 32`) guarantees conveyor/directional interactions can never infinite-loop.

---

## 5. Live 1v1 Multiplayer & Recovery *(Target: Phase 4)*

### 5.1 Scope
- **UGS Matchmaker:** Trophy-bracket matchmaking with gradual bracket expansion and transparent queue-timeout fallback (e.g., 12–15s) to an un-rigged (`IsPvP == true`) bot.
- **UGS Relay Transport:** Lightweight `SwapCommand` (~24 bytes) + `postBoardHash` exchange; `MatchStartPayload { schemaVersion, matchSeed, isPvP: true, startingPlayerIndex }` locked before Turn 0.
- **Timers & Recovery:** Animation-fair turn timers (30s active clock + cascade playback grace), 20s disconnect grace window, reconnect catch-up via `< 2 ms` headless replay of `(matchSeed, moves[])`, and immediate `postBoardHash` desync detection.

### 5.2 Release Gate
- Two physical devices (Android USB + WebGL/Editor) complete 10 consecutive duels—including forced airplane-mode disconnect/reconnect and mid-cascade app backgrounding—with zero board desyncs, zero stuck `_isAnimating` locks, and zero leaked auth tokens in logs.

---

## 6. Hybrid Monetization, Meta & iOS Cloud Build *(Target: Phase 5)*

### 6.1 Ethical Hybrid Monetization (Server-Validated)
- **Opt-In Rewarded Ads:** Strictly player-initiated, capped at 4–5/day, verified via Ad Mediation S2S webhooks + unique `transactionId` idempotency keys. **Zero forced interstitials.**
- **Starter Bundle & IAP:** Google Play Billing + Apple StoreKit receipt verification inside UGS Cloud Code; one-time starter bundle flag enforced server-side.
- **30-Tier Seasonal Camp Pass (Battle Pass) & Cosmetics:** Free + Premium cosmetic-only tracks (board frames, token materials, mascots, victory flourishes). **Zero pay-to-win stats, extra PvP moves, or rigged refills.**
- **Cloud Save Profiles:** Trophies, Single-Player Track progress, and inventory stored as versioned JSON in UGS Cloud Save, mutated exclusively via Cloud Code.

### 6.2 iOS Cloud Build / TestFlight Pipeline *(No Local Xcode)*
- Automated `.ipa` builds via Unity Build Automation (or macOS CI) directly from Git.
- Strict IL2CPP/AOT readiness: zero runtime reflection, maintained `Assets/link.xml`, Apple `PrivacyInfo.xcprivacy` compliance manifest, and `.p12` / provisioning profiles / App Store Connect keys stored exclusively in CI secrets.

### 6.3 Release Gate
- Sandbox IAP purchase, restore-purchases, and duplicate-receipt idempotency tests pass end-to-end.
- Daily rewarded-ad cap enforced server-side across app reinstalls/logins.
- Signed TestFlight build installs on physical iOS hardware and completes a full 1v1 duel cleanly.
