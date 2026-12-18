# Match3PvP — Complete End-to-End Phase Plan (Slice 0 → Full Launch)

> **Purpose:** Complete, un-shortened roadmap of every system required to take `Match3PvP` from an empty Unity 6 project to a polished, fair, multi-platform 1v1 & Single-Player Match-3 release.
> **Governing Rules:** Subordinate to `MASTER_PLAN.md` (Rank 1), `ENGINEERING_STANDARDS.md` (Rank 2), and `ARCHITECTURE.md` (Rank 3). Every phase enforces pure C# `Core/`, `List<BoardEvent>` PrimeTween playback with `_isAnimating` input lock, the `IsPvP == true` un-rigged fairness wall, zero forced interstitials, and zero pay-to-win stats.

---

## Roadmap Overview

```text
Phase 0 (Slice 0: Core 8x8 Loop + Android USB / Mobile Web Link)
  └─▶ Phase 1 (Tactile Juice, Timber Camp Art, Audio & Mobile Ergonomics)
        └─▶ Phase 2 (Match Depth: Special Pieces, Wilds & Bonus-Move Forging)
              └─▶ Phase 3 (Boosters, Tactical Perks & Pre-Match Loadout)
                    └─▶ Phase 4 (Single-Player Track, Fair Bot AI & Onboarding)
                          └─▶ Phase 5 (Live 1v1 PvP: UGS Queue, Friend Invite & Recovery)
                                └─▶ Phase 6 (Meta: Cloud Save, Trophy Road & Daily Quests)
                                      └─▶ Phase 7 (Fair Shop, Rewarded Ads & 30-Tier Camp Pass)
                                            └─▶ Phase 8 (Extra Arenas, Compliance & iOS TestFlight)
```

---

## Phase 0: Slice 0 — Frozen Core Playable Loop (Day 1 Foundation)

**Goal:** Prove the entire `Core/` → `List<BoardEvent>` → `View/` → `UI/` architecture end-to-end with a clean, playable local pass-and-play loop.

### 0.1 Headless `Core/` (`Match3PvP.Core.asmdef`, `noEngineReferences: true`)
- `BoardConstants.cs` — `BoardWidth = 8`, `BoardHeight = 8`, `ColorCount = 6`, `MovesPerTurn = 5`, `BasePointsPerTile = 10`, `TokenColor` enum (`Blue=0..Orange=5`).
- `BoardEvents.cs` — Immutable event hierarchy: `BoardEvent`, `SwapEvent`, `InvalidSwapEvent`, `ClearEvent`, `GravityDropEvent`, `BoardReshuffledEvent`, `TurnChangedEvent`.
- `BoardState.cs` & `MatchDetector.cs` — Seeded `System.Random(seed)` in canonical `x = 0..7, y = 0..7` order:
  - Clean initial spawn (0 pre-existing 3-matches, ≥ 1 legal swap).
  - Out-of-bounds & non-adjacent swap guards (safe no-op, zero exceptions).
  - Invalid swap bounce-back (state unchanged, zero move decrement).
  - Deduplicated L/T/cross match-3+ clearing, integer cascade scoring (`cells.Count * 10 * cascadeStep`).
  - Gravity collapse preserving `tileId`, new refills spawning from `fromY >= 8` with monotonic `tileId`.
  - Deadlock detection + deterministic seeded reshuffle (`BoardReshuffledEvent`).
  - Deterministic 32-bit FNV-1a `boardHash` computation.
- `TurnState.cs` — Tracks `activePlayerIndex` (`0 ↔ 1`), `movesRemaining` (`5 → 0`), `p1Score`, `p2Score`, `IsPvP` flag.

### 0.2 Playback `View/` & `UI/`
- `MatchSessionController.cs` — Thin coordinator bridging `InputHandler`, `Core/`, `AnimationQueue`, and `MatchHudView`.
- `BoardView.cs` & pooled `TileView.cs` (64 active + refill pool, zero `Instantiate`/`Destroy` mid-match).
- `AnimationQueue.cs` — PrimeTween 1.5.2 sequential playback with synchronous `_isAnimating = true` lock, target-bound callbacks, and guaranteed unlock on completion/error/`OnDestroy`.
- `InputHandler.cs` — Physical-DPI swipe threshold + tap-then-tap adjacent selection.
- `MatchHudView.cs`, `PlayerCardView.cs`, `MovePipsView.cs` — Basic Timber Camp palette (`#1F282B`, `#2D241E`, `#7D5432`, `#B88B4A`, `#DFD3BC`), P1/P2 scores, active turn highlight, 5 move pips.

### 0.3 Exit Gate (Smoke Gate `SG-1`–`SG-7`)
- `Assets/Tests/Core/` NUnit suite passes: 100-seed spawn sweep, dual-instance deterministic replay, L/T/cross deduplication, deadlock reshuffle, 5-move turn switch.
- Zero red Unity Console errors; playable **Android USB** APK (shareable to Android testers via free **Firebase App Distribution** invite link) and optional **Cloudflare Pages** mobile-touch WebGL link exported from Linux (16 GB RAM).

---

## Phase 1: Tactile Juice, Audio Choreography & Mobile Ergonomics

**Goal:** Make the basic 8×8 board feel "buttery", crisp, and unmistakably crafted—before adding any complex rules.

### 1.1 Timber Camp Visuals & Readability
- Finalize low-glare Timber Camp board art: recessed walnut tray, carved wood frame, brass corner hardware, warm parchment HUD cards.
- 6 distinct colorblind-safe carved token silhouettes (`Blue` River Teardrop, `Red` Ember Diamond, `Green` Pine Leaf, `Yellow` Sun Hexagon, `Purple` Dusk Crescent, `Orange` Hearth Shield).
- Portrait mobile safe-area layout: top HUD below notch/Dynamic Island, bottom resting space above home indicator, and **`≥ 16–20 pt` left/right board margins** so edge-column swipes never trigger Android/iOS OS back gestures.

### 1.2 PrimeTween Motion & VFX Choreography
- **Valid swap (`0.13–0.16s`):** `Ease.OutQuad`, dragged tile lifts (`1.0 → 1.08 → 1.0`) and sorts above neighbor.
- **Invalid swap (`0.20s` total):** Quick resistance nudge + recoil back with damped micro-shake.
- **Clear pop (`0.13–0.16s`):** `0.02s` micro-stagger, brief anticipation swell (`1.0 → 1.12`) into pop + pooled wood/spark dust burst.
- **Gravity drop (`0.16–0.24s`):** Distance-scaled fall + `0.02s` column ripple + crisp micro-settle (no rubbery jelly).
- **Turn handoff (`0.30–0.40s`):** Brass active-frame glide + pip refill wave.
- **Deadlock reshuffle (`0.45s`):** Transparent *"No Moves — Reshuffling"* brass banner + tile flip ripple.
- **Floating `+pts` popups (pooled):** Anchored near match centroid, clamped away from dead-center focal tiles so incoming refills stay readable.

### 1.3 Audio & Settings
- Crisp organic foley: wooden slide-click, muted low wood "tok" (invalid), percussive pop, cascading timber clatter, brass turn chime.
- Musical cascade pitch escalation (`+1`–`+2` semitones per `cascadeStep`, capped at step 6).
- Browser WebGL `AudioContext` unlock on first pointer-down.
- **Settings Modal:** SFX volume, Music volume, Haptics toggle, Reduced Motion toggle, High-Contrast Silhouette toggle (stored via versioned local prefs adapter—never in `Core/`).

### 1.4 Exit Gate
- Locked 60 FPS (`< 8 ms` CPU/frame during 4-step cascades) on mid-tier Android USB device and mobile WebGL; zero GC spikes or overlapping tween glitches under rapid-tap stress tests.

---

## Phase 2: Match Depth — Special Pieces, Wilds & Bonus-Move Forging

**Goal:** Introduce the high-excitement Match-3 combo layer while keeping `Core/` 100% deterministic.

### 2.1 Additive `Core/` Rules (Bump `schemaVersion` → `2`)
- Extend `Tile` with `TokenKind`: `Normal`, `LineHorizontal`, `LineVertical`, `CrossBlast`, `WildPrismatic`.
- **Forging rules:**
  - **Match-4 (straight):** Forges a **Line Sweeper** (orientation perpendicular or aligned to swap direction).
  - **Match-L / Match-T (5+ intersecting):** Forges a **Cross / Blast Piece** (clears 3×3 or intersecting row + column).
  - **Match-5 (straight):** Forges a **Wild / Prismatic Token** (swapping with any color clears all tiles of that color).
  - **Bonus-Move Forging:** 4+ or 5+ matches award `+1` move (`BonusMoveGrantedEvent`), **hard-capped at `+3` bonus moves per turn (`8` total moves max)** so one lucky cascade can never lock out the opponent.
- **Deterministic Edge-Case Laws:**
  - Spawn-origin cell is immune from clearing on the step that forged it.
  - *Wild + Wild:* Clears entire `8x8` board once in a single atomic `ClearEvent`.
  - *Wild + Line Sweeper:* Selects highest-count base color (tie-broken by lowest `TokenColor` enum `0..5`), converts those cells to Line Sweepers, detonates in canonical `(x, y)` BFS order.
  - *Chain-Reaction Cycle Guard:* `visitedTileIds` set prevents mutually triggering specials from infinite-looping or double-scoring.
- Additive events: `SpecialForgedEvent`, `SpecialTriggeredEvent`, `BonusMoveGrantedEvent`.

### 2.2 Visuals & Audio
- Distinct forged token silhouettes & subtle brass/ember shimmer (no blinding neon).
- Pooled Line Sweep beam, Cross Blast shockwave, and Prismatic arc VFX + distinct heavy impact SFX.
- "+1 MOVE!" golden pip pop animation on the Move Pips HUD.

### 2.3 Exit Gate
- All Slice 0 tests stay green; new NUnit tests pass for every special combination, chain-reaction cycle guard, bonus-move cap, and 100-seed deterministic replay with specials enabled.

---

## Phase 3: Boosters, Perks & Pre-Match Loadout

**Goal:** Add the signature *Match Masters*-style tactical booster & perk layer—fair, readable, and fully deterministic.

### 3.1 Booster Charge System (Active Abilities)
- **Charge Meter (`TurnState`):** Clearing a designated charge color (e.g., `Blue`) adds integer charge points (`0..MaxCharge`), emitted via `BoosterChargeEvent`.
- **Command-Driven Activation:** Tapping a charged booster enters targeting mode (if needed) and submits `BoosterCommand(moveSeq, playerIndex, boosterId, targetX, targetY)` through `Core/` → returns normal `List<BoardEvent>`. Canceling targeting refunds cleanly with zero state mutation.
- **MVP Booster Roster (6 distinct, readable tools):**
  1. *Timber Mallet* — Smashes 1 chosen tile (low charge cost; surgical combo setup).
  2. *Campfire Row* — Clears a full chosen row.
  3. *Column Saw* — Clears a full chosen column.
  4. *Cross Axe* — Clears a 3×3 zone around the chosen tile.
  5. *Color Magnet* — Clears all tiles of a chosen base color.
  6. *Shuffle Wind* — Deterministically reshuffles the board + awards small bonus points.

### 3.2 Perks (Once-Per-Match Tactical Utilities)
- Up to **2 equippable Perk slots** per match (e.g., *Free Swap*, *Mini Hammer*, *Board Reshuffle*, *Move Hint Compass*, plus future tactical utilities like *Add Stars/Charge to Board*).
- **Strict Fairness Rule:** Perks are tactical utilities earnable with standard gameplay coins—**zero raw score-multiplier or pay-to-win stat perks**.
- Consumed via `PerkCommand` through `Core/` (tracked in `TurnState` so they can only be used once per match and replay deterministically).

### 3.3 Pre-Match Loadout UI
- Clean Timber Camp loadout drawer before pressing **Play**: pick **1 Booster** + up to **2 Perks**, with concise 1-line descriptions and charge cost badges.

### 3.4 Exit Gate
- Full headless tests for all 6 boosters + perks, cancel-targeting safety, charge-overflow clamping, and deterministic replay of matches using `SwapCommand`, `BoosterCommand`, and `PerkCommand`.

---

## Phase 4: Single-Player Track, Fair Bot AI & Onboarding

**Goal:** Give players a stress-free offline mode, a smooth first-60-seconds onboarding flow, and a fair bot opponent that doubles as the future PvP queue fallback.

### 4.1 Zero-Modal Onboarding
- First launch drops straight onto a live playable board.
- Subtle brass shimmer highlights one legal swap; no wall-of-text tutorial popups.
- Contextual 1-line tooltips trigger only the first time a player sees: (1) a Match-4 special, (2) a full Booster charge, and (3) a 5-move turn switch.

### 4.2 Deterministic Bot Opponent (`IBoardQuery`)
- Reads **only** the visible `8x8` grid via read-only `IBoardQuery`—never peeks at `System.Random` or upcoming refills.
- Evaluates legal swaps using weighted heuristics: match length, special forging, booster-color charging, cascade potential, and **Move-5 opponent denial** (breaking up obvious 4+ matches before handing off the board).
- Scales across difficulty tiers via **decision-quality knobs** (top-1 vs. top-3 move pick, slight mistake rate at beginner tiers, human-like `0.6–1.2s` think cadence)—**never by rigging drops**.
- **Fairness Wall:** Gentle solo onboarding curves live strictly behind `if (!IsPvP)`; PvP practice/fallback bots run with `IsPvP == true`.

### 4.3 Single-Player Track ("Campfire Trail")
- 20–30 handcrafted, bite-sized offline stages grouped into scenic chapters:
  - *Score Target* ("Score 800 in 15 moves")
  - *Cascade Challenge* ("Trigger 3 cascades")
  - *Forge Challenge* ("Create 2 Line Sweepers")
  - *Camp Bot Duels* (full 3-round or 5-round 1v1 matches against progressively smarter bots)
- **Zero energy-timer punishment:** Players can replay or practice anytime without waiting on heart timers.

### 4.4 Exit Gate
- Automated test runs 50 full Bot vs. Bot headless games to completion with zero illegal moves or stalls.
- Automated fairness test proves `IsPvP == true` RNG distribution is 100% uniform regardless of bot difficulty or score deficit.

---

## Phase 5: Live 1v1 Multiplayer, Match Queue & Recovery (UGS)

**Goal:** Ship fast, fair, cheat-resistant online 1v1 duels using Unity Gaming Services (Authentication, Matchmaker, Relay, Cloud Code).

### 5.1 Identity, Matchmaking Queue & Friend Invites
- **UGS Authentication:** Anonymous quick-start on Day 1 + optional account linking (Google Play Games on Android, Sign in with Apple on iOS) so progress never gets lost. Zero auth tokens logged.
- **UGS Matchmaker Queue (Main "Play" Button):** Trophy-bracket matchmaking with gradual bracket widening.
- **Queue UI:** Clean Timber Camp *"Searching for Opponent…"* card showing your loadout, elapsed wait, cancel button, and **transparent bot fallback after 12–15s** (running with `IsPvP == true`, un-rigged RNG) so players never sit in dead queues.
- **Play With Friends (Invite Link + Room Code):** Tap *Invite Friend* to spin up a UGS Relay room code and open the phone's native share sheet (WhatsApp / iMessage / Discord) with a clickable invite deep link (Android App Links / iOS Universal Links) plus a short manual fallback code.

### 5.2 Deterministic Sync, Turn Timers & Recovery
- **Seed Handshake:** Authoritative `MatchStartPayload { schemaVersion, matchSeed, isPvP: true, startingPlayerIndex, p1Loadout, p2Loadout }` locked before Turn 0.
- **Wire Protocol:** Only tiny `SwapCommand` / `BoosterCommand` / `PerkCommand` structs (~24 bytes) + 32-bit `postBoardHash` cross UGS Relay.
- **Animation-Fair Turn Timer:** 30s active turn clock with visual brass ring + 5s warning tick, paused/extended gracefully during cascade playback so slower phones are never unfairly timed out.
- **Reconnect & Desync Recovery:**
  - 20s disconnect grace window (shows *"Opponent Reconnecting…"*).
  - Reconnecting client fetches `(matchSeed, moves[])`, replays headlessly in `< 2 ms`, and snaps `BoardView` cleanly.
  - `postBoardHash` mismatch triggers immediate desync recovery/audit.
- **Post-Match Screen & Safe Social:** Parchment Win/Loss summary, score breakdown, trophy & coin delta, **Rematch** button, and 4–6 friendly Campfire quick-emotes (no free-text chat).

### 5.3 Exit Gate
- Two physical devices (Android USB + WebGL/Editor) complete 10 consecutive live duels—including forced airplane-mode disconnect/reconnect and mid-cascade app backgrounding—with zero desyncs and zero stuck `_isAnimating` locks.

---

## Phase 6: Meta Progression, Cloud Save, Trophy Road & Daily Loop

**Goal:** Give players clear long-term goals and persistent progression secured on the backend.

### 6.1 Authoritative Cloud Save (`UGS Cloud Save` + `Cloud Code`)
- Versioned player profile (`schemaVersion`, trophies, league tier, coins, gems, unlocked boosters/perks, equipped cosmetics, Solo stage progress, lifetime stats).
- **Zero client-trusted writes:** Match rewards, trophy deltas, and unlocks are granted exclusively by Cloud Code after verifying the match result/replay.

### 6.2 Trophy Road, Leagues & Daily Loop
- **Trophy Road:** Visual milestone ladder unlocking new Boosters, Perks, Cosmetics, and Arenas as players climb.
- **Weekly Leagues:** Low-pressure tiered brackets (Woodland → River → Summit → Hearthmaster) awarding cosmetic badges & coins.
- **Daily Quests & Campfire Chest:** 3 quick daily goals achievable in **either** Single-Player or 1v1 PvP (e.g., *"Clear 40 Green tiles"*, *"Use a Booster twice"*, *"Finish 2 matches"*)—respecting player time.
- **Profile & Stats Screen:** Avatar/mascot frame, win streak, highest cascade, favorite booster, match history.

### 6.3 Exit Gate
- Account recovery across reinstalls works cleanly via linked auth; tampered client score submissions are rejected by Cloud Code.

---

## Phase 7: Fair Shop, Hybrid Monetization & 30-Tier Camp Pass

**Goal:** Sustainable, player-respecting revenue with zero pay-to-win and zero casino clutter.

### 7.1 Timber Camp Trading Post (Shop UI)
- Clean, calm layout—**zero fake countdown timers, zero aggressive pop-up spam, zero persistent red-dot badge traps**.
- **Daily Freebie & Opt-In Rewarded Ad Chest:** Strictly player-initiated, capped at **4–5 rewarded ads/day**, showing exact rewards upfront, verified via Ad Mediation S2S webhooks + unique `transactionId` idempotency keys. **Zero forced interstitial ads.**
- **Starter Bundle:** One-time, fair-value pack (exclusive Lantern board frame + mascot portrait + coins), tracked via server-side one-time entitlement flag.
- **Cosmetic Showcase:** Carved board frames, token material sets (e.g., Cedar, River Stone, Burnished Brass), mascot portraits, and victory flourishes.
- **Currency Packs:** Transparent coin/gem bundles with Apple/Google "Restore Purchases" support.

### 7.2 30-Tier Seasonal Camp Pass (Battle Pass)
- Free Track + Premium Track progressing smoothly from both Solo and 1v1 matches.
- Rewards cosmetics, coins, emotes, and standard booster/perk unlocks—**never extra PvP moves, higher drop rates, or score multipliers**.

### 7.3 Server-Validated IAP & Idempotency
- Google Play Billing & Apple StoreKit 2 receipts validated inside UGS Cloud Code with strict idempotency keys so dropped mobile connections never double-grant or lose a purchase.

### 7.4 Exit Gate
- End-to-end sandbox IAP purchase, duplicate-receipt replay test, Restore Purchases test, and server-enforced daily rewarded-ad cap all pass.

---

## Phase 8: Extra Arenas, Store Compliance & Multi-Platform Launch

**Goal:** Polish content variety, clear Apple/Google compliance gates, and ship cleanly to Android, WebGL, and iOS TestFlight (without a local Mac).

### 8.1 Arena 2 & Arena 3 + Optional Board Modifiers
- **Arena 2 (*Dusk Observatory*):** Low-glare slate/indigo stone board + optional deterministic modifier (e.g., **Jam / Blocker Cells** damaged by adjacent matches).
- **Arena 3 (*Lantern Pier*):** Warm twilight wood-and-water board + optional deterministic modifier (e.g., **Conveyor Rows** shifting via `ConveyorShiftEvent` or **Directional Arrows**).
- Hard `MaxResolutionSteps = 32` guard ensures modifier interactions can never infinite-loop.
- Evaluate **Unity Addressables** only if extra arena assets push WebGL compressed download above `25 MB`.

### 8.2 Privacy, Telemetry & Store Compliance
- Lightweight, privacy-safe crash & performance telemetry (zero PII, zero tokens).
- GDPR/UMP & Apple ATT consent flows (only surfaced if ads/attribution are active).
- Apple `PrivacyInfo.xcprivacy` manifest, in-app **Delete Account** flow (required by Apple & Google Play), privacy policy link, store screenshots, and app icons.

### 8.3 Release Pipelines
- **Android:** Signed `.aab` (ARM64 IL2CPP) verified on physical USB devices → Google Play Internal Testing → Production.
- **WebGL:** Production compressed build (`< 25 MB` download, `< 256 MB` WASM heap, Decompression Fallback enabled) hosted on Cloudflare Pages as instant mobile/desktop demo link.
- **iOS (No Local Xcode):** Unity Build Automation / macOS CI pipeline with verified `Assets/link.xml` AOT stripping and CI-secret-managed `.p12`/provisioning profiles → **TestFlight** external beta → App Store release.

### 8.4 Launch Exit Gate
- Full 10-duel live soak test across Android + iOS TestFlight + WebGL, 60 FPS profiling clean, zero critical crash/desync reports during closed beta.
