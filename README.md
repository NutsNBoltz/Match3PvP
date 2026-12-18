# Match3PvP

A fair, tactile, low-glare **1v1 turn-based shared-board Match-3 duel** mobile game (inspired by *Match Masters*), paired with a stress-free **Single-Player Track** and a calm **Timber Camp** tabletop aesthetic.

> **Core Promise:** Snappy "buttery" PrimeTween animations, colorblind-safe geometric tokens, transparent rules, **zero rigged PvP drops**, **zero pay-to-win stats**, and **zero forced interstitial ads**.

---

## Current Status (Slice 0 — Active Foundation)

- [x] Pure C# headless `Core/` assembly (`Match3PvP.Core.asmdef`, `noEngineReferences: true`)
- [x] Deterministic seeded `8×8` board generation (`6` base colors, `0` initial 3-matches, `≥ 1` legal swap, 32-bit FNV-1a board hash)
- [x] 6 lossless colorblind-safe geometric tactile token PNGs + slim Timber Camp board frame
- [x] Pooled `BoardView` / `TileView` + responsive `MobileViewportFrame` portrait screen container
- [x] Headless Edit-Mode NUnit spawn & determinism tests (`Assets/Tests/Core/`)
- [ ] Slice 0 gameplay loop: adjacent swap → match-3+ clear → gravity → seeded refill → cascades → 5-move turn switch & P1/P2 HUD

---

## Tech Stack & Build Pipeline

| Area | Choice |
|---|---|
| **Engine** | Unity 6 (2D URP) |
| **Language** | C# (strict pure-C# isolation in `Assets/Scripts/Core/`) |
| **Animation** | PrimeTween 1.5.2 (`Sequence.Create()`, zero-alloc target callbacks) |
| **Online Services *(Phase 5+)*** | Unity Gaming Services (Authentication, Matchmaker, Relay, Cloud Code, Cloud Save) |
| **Testing** | Unity Test Framework (NUnit Edit-Mode headless tests) |
| **Dev & Target Pipeline** | Linux laptop (16 GB RAM) → Android USB daily testing & Firebase App Distribution / Cloudflare Pages mobile-web link → iOS TestFlight via Unity Cloud Build (no local Xcode) |

---

## Architecture at a Glance

```text
Input (Touch/Swipe/Tap)
  └─▶ Assets/Scripts/Core/   (Pure C#, seeded System.Random, zero UnityEngine refs)
        │  returns ordered List<BoardEvent>
        ▼
      Assets/Scripts/View/   (BoardView, TileView, PrimeTween AnimationQueue)
        │  locks input (_isAnimating = true) during playback
        ▼
      Assets/Scripts/UI/     (Read-only P1/P2 score cards & 5 move pips)
```

- **Single Gameplay Pipeline:** Local pass-and-play (Slice 0), Single-Player/Bot (Phase 4), and live UGS 1v1 (Phase 5) all drive the exact same `Core/` → `List<BoardEvent>` → `View/` loop.
- **Deterministic Replay & Fairness:** Ranked 1v1 PvP (`IsPvP == true`) uses strictly uniform RNG consumed in canonical column-major order (`x = 0..7`, `y = 0..7`). Both clients share one seed and relay compact move commands (~24 bytes) with a 32-bit board hash.

---

## How to Run & Preview

### 1. Open in Unity 6
1. Clone the repository and open the `Match3PvP` folder in **Unity 6** (2D URP).
2. Let Unity import assets and packages (`PrimeTween` is included via `Packages/manifest.json`).
3. Confirm **0 red errors** in the Unity Console.

### 2. Preview the Timber Camp 8×8 Board
1. Open `Assets/Scenes/SampleScene.unity`.
2. Switch the Game/Simulator view to a standard portrait phone (e.g., **Google Pixel 5/6**, **Samsung Galaxy S21**, or **Apple iPhone 13/14**) and enable **Fit to Screen**.
3. In the top Unity menu bar, click:
   **`Match3PvP → Setup Timber Camp 8x8 Board in Current Scene`**
4. Press **Play**.

### 3. Run Headless `Core/` Tests
1. In Unity, open **`Window → General → Test Runner`**.
2. Select the **EditMode** tab.
3. Click **Run All** to execute `Match3PvP.Core.Tests` (`BoardStateSpawnTests`, etc.).

---

## Project Folder Layout

```text
Match3PvP/
├── Assets/
│   ├── Art/
│   │   ├── Tokens/              # 6 geometric lossless PNG tokens (256x256, PPU=256)
│   │   └── Arenas/TimberCamp/   # Slim wood/brass frame, walnut cell, highlight ring
│   ├── Scripts/
│   │   ├── Core/                # Pure C# ONLY (noEngineReferences: true)
│   │   ├── View/                # BoardView, TileView, MobileViewportFrame, PrimeTween
│   │   ├── UI/                  # HUD views (P1/P2 cards, move pips)
│   │   ├── Network/             # Phase 5+: UGS Matchmaker, Relay, SeedSync
│   │   └── Editor/              # One-click scene preview setup helper
│   └── Tests/
│       └── Core/                # Headless NUnit tests for Core/ invariants
├── MASTER_PLAN.md               # Rank 1: Frozen constants, BoardEvent contracts, smoke gate
├── ENGINEERING_STANDARDS.md     # Rank 2: Ownership map, SOLID seams, PrimeTween & fairness law
├── ARCHITECTURE.md              # Rank 3: System topology, seed sync, reconnect & budgets
├── GAME_DESIGN_DOCUMENT.md      # Rank 4: Vision, 5-move pacing, tactile feel & monetization
├── ART_DIRECTION.md             # Visual pillars, Timber Camp palette, anti-fantasy & PNG rules
├── PHASE_PLAN.md                # Full end-to-end roadmap (Phase 0 → Phase 8 / Launch)
├── POST_MVP_FEATURES.md         # Rank 5: Deferred backlog & promotion gates
└── GEMINI.md                    # AI agent session rules & 6-rung anti-overengineering gate
```

---

## Documentation Authority Order

If two documents ever conflict, higher-ranked specs win:
1. [`MASTER_PLAN.md`](./MASTER_PLAN.md) — Canonical constants, event contracts, and Slice 0 gate
2. [`ENGINEERING_STANDARDS.md`](./ENGINEERING_STANDARDS.md) — Engineering & verification law
3. [`ARCHITECTURE.md`](./ARCHITECTURE.md) — Topology, netcode, and build pipelines
4. [`GAME_DESIGN_DOCUMENT.md`](./GAME_DESIGN_DOCUMENT.md) & [`ART_DIRECTION.md`](./ART_DIRECTION.md) — Experience, feel, and visual standards
5. [`POST_MVP_FEATURES.md`](./POST_MVP_FEATURES.md) — Explicitly deferred scope
