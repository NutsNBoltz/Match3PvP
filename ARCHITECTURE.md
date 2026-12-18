# Match3PvP — System Architecture & Technical Topology

> **Authority:** Rank 3 architectural specification for `Match3PvP`. Subordinate to `MASTER_PLAN.md` (Rank 1) and `ENGINEERING_STANDARDS.md` (Rank 2), and enforced operationally by `GEMINI.md`.
> **Scope Note:** Slice 0 implements the **Client Core → View → UI** loop only. `Network/`, UGS services, and server-validated economy/IAP boundaries are specified here so Slice 0 seams stay cleanly extensible without pre-building Phase 4–5 infrastructure.

---

## 1. System Topology & Trust Boundaries

```text
+================================================================================+
|                   UNTRUSTED CLIENT PROCESS (Unity 6 · 2D URP)                  |
|                     Android (IL2CPP) · WebGL (WASM) · iOS                      |
|                                                                                |
|  +-----------------------+      +-----------------------+                      |
|  | Assets/Scripts/UI/    |      | Assets/Scripts/View/  |                      |
|  | MatchHudView          |<---->| BoardView, TileView   |  <-- PrimeTween 1.5.2|
|  | PlayerCardView        |      | AnimationQueue        |      _isAnimating    |
|  | MovePipsView          |      | EffectsView, Input    |      input lock      |
|  +-----------+-----------+      +-----------+-----------+                      |
|              | read-only                    | renders List<BoardEvent>         |
|              | projections                  | submits SwapCommand              |
|              v                              v                                  |
|  +------------------------------------------------------+                      |
|  |       MatchSessionController (Thin Coordinator)      |                      |
|  +-----------+------------------------------+-----------+                      |
|              |                              |                                  |
|              v                              v                                  |
|  +-----------------------+      +-----------------------+                      |
|  | Assets/Scripts/Core/  |      | Assets/Scripts/       |  (Phase 2: Bot       |
|  | (Pure C# asmdef,      |      |  Network/ (Phase 4+)  |   reads IBoardQuery, |
|  |  noEngineReferences)  |      | UGS Matchmaker/Relay  |   submits standard   |
|  | BoardState, TurnState |      | SeedSync, MoveLog     |   SwapCommands)      |
|  | MatchDetector, RNG    |      +-----------+-----------+                      |
|  +-----------------------+                  |                                  |
+=============================================|==================================+
                                              |
================ NETWORK / TRUST BOUNDARY ====|==== (Client NEVER trusted) =======
                                              |
+=============================================v==================================+
|                AUTHORITATIVE SERVICES (Phase 4–5 · UGS Backend)                |
|                                                                                |
|  +------------------------+     +-------------------------------------------+  |
|  | UGS Matchmaker & Relay |     | UGS Cloud Code + Cloud Save + Economy     |  |
|  | - Queue pairing        |     | - Authoritative match seed / audit replay |  |
|  | - Low-latency move     |     | - Trophy, currency & cosmetic mutations   |  |
|  |   relay (SwapCommand)  |     | - Idempotent IAP & rewarded-ad validation |  |
|  +------------------------+     +---------------------+---------------------+  |
|                                                       | S2S Verification       |
|                                                       v                        |
|                                 +-------------------------------------------+  |
|                                 | Apple App Store · Google Play · Ad S2S    |  |
|                                 +-------------------------------------------+  |
+================================================================================+
```

### Hard Boundary Rules (What Never Crosses)
1. **Engine → `Core/`:** `UnityEngine`, `UnityEngine.UI`, `PrimeTween`, `PlayerPrefs`, JSON serializers, and UGS SDKs **never** enter `Assets/Scripts/Core/`.
2. **`View/` / `UI/` → `Core/` Mutation:** `View/` and `UI/` never mutate `BoardState` or `TurnState` directly; they only dispatch `SwapCommand`s and consume immutable snapshots / `List<BoardEvent>`.
3. **Client → Backend Authority:** Client-reported final scores, currency deltas, trophy gains, or unverified IAP/ad claims **never** cross the trust boundary as authoritative writes.
4. **Secrets → Logs:** UGS auth tokens, session tickets, player PII, and raw store receipt payloads **never** appear in client logs or crash reports.

---

## 2. Deterministic Turn & Event-Queue Execution Flow

Every match mode (Slice 0 local pass-and-play, Phase 2 Solo/Bot, Phase 4 UGS 1v1) executes the exact same pipeline:

1. **Input Capture (`View/InputHandler`):**
   - Captures pointer-down + drag threshold (in DPI-independent physical units) or two-tap adjacent selection.
   - Immediately rejects input if `_isAnimating == true`, the local player does not own `activePlayerIndex`, or coordinates fall outside `[0, 7]`.
2. **Command Dispatch (`MatchSessionController`):**
   - Wraps coordinates in a `SwapCommand(int moveSeq, int playerIndex, int x1, int y1, int x2, int y2)`.
   - In Slice 0 / Solo: passes directly to `Core/`.
   - In Phase 4 PvP: assigns the next monotonic `moveSeq`, transmits over UGS Relay, and applies deterministically.
3. **Synchronous Headless Resolution (`Core/`):**
   - Validates `moveSeq`, active player, bounds, and Manhattan adjacency (`|dx| + |dy| == 1`).
   - Executes swap → deduplicated match-3+ detection → `ClearEvent` → gravity collapse (preserving `tileId`) & seeded refill (`x = 0..7`, `y = 0..7`) → `GravityDropEvent` → cascade loop → deadlock check (`BoardReshuffledEvent` if 0 legal swaps) → `TurnChangedEvent`.
   - Computes a lightweight 32-bit deterministic `boardHash` (FNV-1a over `(x, y, tileId, color)` + `p1Score`, `p2Score`, `activePlayerIndex`, `movesRemaining`).
4. **Sequential PrimeTween Playback (`View/AnimationQueue`):**
   - Sets `_isAnimating = true` synchronously **before** starting the first tween.
   - Builds a tracked PrimeTween `Sequence` playing each `BoardEvent` in order (`SwapEvent` / `InvalidSwapEvent` → `ClearEvent` → `GravityDropEvent` → optional `BoardReshuffledEvent` → `TurnChangedEvent` HUD update).
   - Guarantees `_isAnimating = false` on completion, error, or `OnDisable()`/`OnDestroy()`.

### Out-of-Order, Duplicate & Reconnect Handling *(Phase 4)*
- **Idempotent Deduplication:** Every `SwapCommand` carries a 0-based monotonic `moveSeq`. If `moveSeq <= lastAppliedSeq`, discard silently.
- **Gap Buffering:** If `moveSeq > lastAppliedSeq + 1`, hold the packet in a small pending buffer and request missing indices `(lastAppliedSeq + 1 .. moveSeq - 1)` from the session peer/host.
- **Desync Detection:** Every relayed `SwapCommand` carries the sender's `postBoardHash`. If local `Core/` computes a different `postBoardHash` after applying the same move, flag a hard desync immediately and trigger full log-replay recovery (or abort/report in ranked PvP).
- **Reconnect via Log Replay (Not Raw Grid Snapshots):** Rather than serializing mutable board state over the wire, a reconnecting client receives `(schemaVersion, matchSeed, isPvP, moves[])`, replays all moves headlessly in a fresh `Core/` instance (`< 2 ms`, zero animations), and snaps `BoardView` directly to the resulting `BoardSnapshot`.

---

## 3. 1v1 Multiplayer, Seed Sync & Bot Fallback Architecture

### 3.1 Deterministic Seed Sync *(Phase 4)*
- **Handshake:** Once UGS Matchmaker pairs two players and allocates a Relay join code, the match authority (Cloud Code match-init or designated host) emits an immutable `MatchStartPayload { schemaVersion, matchSeed, isPvP: true, startingPlayerIndex }`.
- **Anti-Reroll Rule:** Neither client may propose or alter `matchSeed` after inspecting Turn 0.
- **Minimal Wire Payload:** Only compact `SwapCommand` structs (~24 bytes) cross Relay—never full board arrays or client-calculated point totals.

### 3.2 Turn Timers & Animation-Fair Grace Windows
- Turn timers run on wall-clock time (e.g., 30 seconds per 5-move turn), **paused or extended during cascade playback** via a deterministic animation-budget cap so a player on a slower mid-tier Android phone is never timed out while watching a long cascade settle.
- Disconnects open a fixed reconnect grace window (e.g., 20 seconds); if the player fails to reconnect and replay-sync before expiry, the opponent wins cleanly.

### 3.3 Bot Fallback & the PvP Fairness Wall *(Phase 2 & Phase 4)*
- **Queue Timeout Fallback:** If UGS Matchmaker exceeds a target wait threshold (e.g., 12–15 seconds), the session can transparently fall back to a bot opponent so matchmaking never stalls.
- **Strict Fairness Wall:**
  - Any trophy-bearing PvP match (including PvP queue fallback) keeps `IsPvP == true`—**100% uniform, un-rigged RNG**.
  - Weighted refills or gentle difficulty curves are permitted **only** when `IsPvP == false` (Single-Player Track / offline practice) behind an explicit `if (!IsPvP)` gate in `Core/`.
- **Bot Isolation:** The bot move selector reads the board strictly through a read-only `IBoardQuery` interface (visible grid only—never peeking at `System.Random` or upcoming refills) and submits normal `SwapCommand`s through `MatchSessionController`.

---

## 4. Platform & Build Pipeline Architecture

### 4.1 Linux Dev Workstation (16 GB RAM)
- **Editor & Renderer:** Run Unity 6 2D URP with a minimal 2D Renderer Data asset (disable unused HDR, MSAA, and heavy post-processing—Timber Camp is a crisp, low-glare 2D board). Use Vulkan by default; fall back to `-force-glcore` only if Linux GPU driver/Wayland compositor artifacts appear.
- **RAM Protection during Builds:** WebGL Emscripten linking (`wasm-ld`) and IL2CPP Android compilation can temporarily spike 4–6 GB RAM. Keep build output outside RAM-backed `/tmp` (use disk-backed `Builds/` ignored by Git) and close memory-heavy apps before triggering full release links.

### 4.2 Android USB Daily Test Loop
- **Fast Iteration:** Connect via `adb` for daily tactile/touch testing. Use ARM64 IL2CPP for release/profiling checks; keep touch swipe thresholds defined in physical inches/cm (`Screen.dpi` with safe fallback) rather than raw pixels so small and high-DPI phones feel equally responsive.
- **Frame Pacing:** Lock `Application.targetFrameRate = 60` and disable `vSyncCount` overrides that conflict with mobile frame pacing.

### 4.3 WebGL Friend-Test Share Link *(Slice 0 Target)*
- **Hosting & Compression:** Deploy static builds (itch.io, GitHub Pages, or Cloudflare Pages) with Brotli/Gzip compression and **Decompression Fallback** enabled so hosts without custom `Content-Encoding` headers still boot cleanly.
- **Browser Constraints:**
  - Single-threaded WASM (avoid `SharedArrayBuffer` / COOP+COEP header requirements).
  - **Audio Autoplay Gate:** Web browsers suspend `AudioContext` until the first user gesture—unlock/resume audio cleanly on the first pointer-down event.
  - Zero `Thread.Sleep` or synchronous `Task.Wait()`.

### 4.4 iOS Cloud Build / TestFlight *(Phase 5 — No Local Xcode)*
- **Automated Pipeline:** Build `.ipa` artifacts via Unity Cloud Build (or a macOS CI runner) directly from Git.
- **AOT & Stripping Readiness:** Zero runtime reflection/`dynamic`/`Expression.Compile` across the codebase; maintain an explicit `Assets/link.xml` if Managed Stripping Level is raised so PrimeTween/UGS types are never stripped on IL2CPP.
- **Signing & Compliance:** Store Apple distribution certs (`.p12`), provisioning profiles, and App Store Connect API keys strictly in CI/Cloud Build secrets—never in the repository.

---

## 5. Data, Persistence & Economy Boundaries

- **`Core/` Stays Pure:** Zero persistence, analytics, or economy SDKs inside `Assets/Scripts/Core/`.
- **Versioned Schemas:** Every persisted JSON document and network payload includes an integer `schemaVersion` (starting at `1`) for safe forward migration.
- **Cloud Save & Profile Projections *(Phase 5)*:** Trophies, Single-Player Track progress, unlocked cosmetics, and Battle Pass tiers live in UGS Cloud Save and are mutated exclusively by UGS Cloud Code functions; the client receives read-only JSON projections.
- **Economy, IAP & Rewarded Ads *(Phase 5)*:**
  - Google Play Billing / Apple StoreKit receipts and rewarded-ad S2S callbacks are validated server-side with unique idempotency keys (`transactionId`) so retries never double-credit or lose purchases.
  - Zero pay-to-win stats, zero forced interstitial ads.
- **Post-MVP Mechanics Isolation *(Phase 3+)*:** Wild/Prismatic tokens, Line Sweepers, Cross Bursts, boosters, and Arena 2/3 board modifiers (Conveyor Rows, Jam Blocks, Directional Arrows) extend `Core/` via additive types (`TokenKind`, `BoardModifier`, additive `BoardEvent` subclasses) without touching `Network/` transport or economy schemas.

---

## 6. Operational Budgets & Migration Triggers

### 6.1 Solo-Dev Cost, Quota & Performance Watchpoints

| Resource | Target Budget / Watchpoint | Mitigation |
|---|---|---|
| **WebGL Download & RAM** | `< 25 MB` compressed build; `< 256 MB` WASM heap | Sprite atlasing, compressed OGG/AAC audio, `TileView`/FX pooling, minimal URP assets. |
| **Mobile Frame Budget** | Locked `60 FPS` (`< 8 ms` CPU/frame during cascades) | Zero per-frame LINQ/allocations, pooled tiles/FX, zero `FindFirstObjectByType` in hot paths. |
| **UGS Relay Bandwidth** | `< 2 KB` per full 1v1 match | Relay only `SwapCommand` structs (~24 bytes/move), never board state arrays. |
| **UGS Cloud Save / Cloud Code** | Stay well inside free-tier MAU & request quotas | Batch profile reads on boot; write only on match end or purchase/claim (never per move). |

### 6.2 When to Refactor vs. Ship
- **Keep concrete until a second consumer exists:** Do not introduce DI containers, ScriptableObject databases, or multi-backend network abstractions during Slice 0–2.
- **Migration Trigger — Relay Peer-Relayed → Authoritative Cloud Turn Validation:** Start Phase 4 with deterministic seed + `postBoardHash` verification over UGS Relay + post-match Cloud Code replay audit for ranked rewards. Migrate to per-turn server-authoritative move execution **only** if live telemetry shows ranked tampering/desync abuse that post-match replay auditing cannot deter.
- **Migration Trigger — Single Scene → Addressables:** Keep Slice 0–2 assets in standard `Resources`/direct prefab references. Adopt Addressables **only** when Arena 2/3 + cosmetic bundles push WebGL download size above `25 MB` or Android APK size above target store budgets.
