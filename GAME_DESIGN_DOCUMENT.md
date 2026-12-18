# Match3PvP — Game Design Document (Vision, Feel & UX)

> **Working Title:** `Match3PvP` (display name and bundle ID changeable prior to store submission).
> **Core Fantasy:** A calm, tactile tabletop duel—like playing a crafted wooden puzzle game by a timber lodge fire—where every 5-move turn is a crisp battle of board-reading, cascade timing, and opponent denial.

---

## 1. Authority & Non-Canonical Boundary

`GAME_DESIGN_DOCUMENT.md` is a **Rank 4 vision and experience reference**:
- **What this document owns:** Player psychology, duel pacing intent, PrimeTween motion choreography, audio feel, Timber Camp visual direction, colorblind-safe silhouette design, Single-Player Track onboarding, and ethical monetization principles.
- **What this document NEVER overrides:**
  - Locked Slice 0 constants (`8x8`, `6` colors, `5` moves/turn, scoring formula), `BoardEvent` contracts, and phase gates belong strictly to **`MASTER_PLAN.md` (Rank 1)**.
  - State ownership, determinism, PrimeTween lifecycle law, and verification gates belong strictly to **`ENGINEERING_STANDARDS.md` (Rank 2)**.
  - Network topology, seed sync, and backend trust boundaries belong strictly to **`ARCHITECTURE.md` (Rank 3)**.
  - Wild/Prismatic tokens, special pieces, boosters, Arena 2/3 twists, and iOS TestFlight remain deferred in **`POST_MVP_FEATURES.md` (Rank 5)** until promoted.

---

## 2. Core 1v1 Duel Loop & Pacing

### 2.1 Why `8x8` + `6` Colors + `5` Moves/Turn Works
- **Board density (`8x8` = 64 tiles):** Large enough for meaningful spatial planning and multi-move setups, yet compact enough that every tile stays thumb-friendly (`≥ 44–48 pt`) on standard portrait phones and crisp in a WebGL browser window.
- **Color entropy (`6` base colors):** Hits the skill-vs-chaos sweet spot. Fewer colors (4–5) cause runaway luck cascades; more colors (7+) starve matches and cause frequent deadlocks. With 6 colors, intentional 2-step setups pay off while cascades stay exciting and earned.
- **The 5-Move Micro-Arc:** Five moves per turn creates a deliberate tactical rhythm:
  - **Moves 1–2 (Read & Open):** Harvest safe matches and uncover deeper columns.
  - **Moves 3–4 (Cash In):** Trigger planned 4+ clears or vertical drops that feed cascades.
  - **Move 5 (Denial / Handoff):** Because the board is **shared**, the final move forces a classic risk-reward choice—grab quick points now or break up an obvious high-value match before handing the board to the opponent.

### 2.2 Pacing Edge Cases
- **Invalid Swap (Zero-Match):** Must feel forgiving and instant—quick bounce-back + soft wooden thud, **zero** move consumed, and immediate return to input readiness so accidental thumb slips never feel punishing.
- **Deadlock Reshuffle (`BoardReshuffledEvent`):** If a cascade settles with zero legal swaps remaining, present a brief, transparent beat (~`0.45s`: subtle brass banner *"No Moves — Reshuffling"* + synchronized tile flip/ripple) so the player understands *why* the board changed rather than suspecting a visual bug.
- **Turn-End Handoff Beat:** After Move 5's final cascade settles, insert a clean `0.30–0.40s` cadence beat (brass frame glow shifts to the next player's parchment card + soft chime + 5 move pips refill) so both players register the score swing before the next turn begins.

---

## 3. Tactile "Juice" & Audio Choreography

All board motion is driven by **PrimeTween 1.5.2** consuming `List<BoardEvent>` sequentially while `_isAnimating == true`. Timings are tuned to feel **snappy and tactile**, never floaty or sluggish:

| Beat | Target Duration | Motion & Feel Spec | Audio Cue |
|---|---|---|---|
| **Valid Swap** | `0.13 – 0.16s` | `Ease.OutQuad`; dragged tile scales `1.0 → 1.08 → 1.0` and sorts briefly above its neighbor so it feels physically lifted. | Crisp wooden slide-click |
| **Invalid Swap Bounce** | `0.20s` total (`0.10s` out / `0.10s` back) | Short resistance curve + subtle damped recoil; zero move lost. | Muted low wood "tok" |
| **Clear Pop (`ClearEvent`)** | `0.13 – 0.16s` | `0.02s` micro-stagger across matched cells; brief `0.04s` anticipation swell (`1.0 → 1.12`) into crisp shrink/pop + subtle warm dust/spark puff. | Warm percussive pop |
| **Gravity Drop & Refill (`GravityDropEvent`)** | `0.16 – 0.24s` (scaled slightly by fall rows) | `0.02s` subtle column ripple; crisp landing settle (`OutQuad` into tiny 2–3 px impact squash, never rubbery jelly). | Soft cascading timber clatter |
| **Cascade Escalation** | Same beat timing per step | Slight punch-scale on the active player's score readout; keep total cascade speed brisk so long chains feel thrilling, not slow. | Musical pentatonic/major pitch ramp (`+1`–`+2` semitones per `cascadeStep`, capped at step 6) |

### Readability & Input-Lock UX Rules
- **Floating `+pts` Placement:** Anchor score popups near the cleared cluster's centroid, float upward `24–36 px`, and fade over `0.55–0.65s`. Clamp popups away from the dead-center focal tiles and use crisp dark-slate outlines on warm amber/parchment text so they **never obscure** incoming refills.
- **`_isAnimating` Input Lock Feel:** Because single-step swaps resolve in `~0.45–0.60s`, locking input during playback feels tight and responsive. Never flash a disruptive "Wait" popup—simply suppress hover/drag highlights until playback completes.

---

## 4. Visual Direction & Accessibility (Timber Camp Base)

### 4.1 Low-Glare Timber Camp Palette
Built for extended evening and commute play without casino glare or eye fatigue:
- **Canvas Backdrop:** Deep Slate (`#1F282B`) — reduces OLED power draw and eye strain.
- **Recessed Board Well:** Dark Walnut (`#2D241E`) — gives bright carved tokens effortless figure-ground separation.
- **Board Frame & Hardware:** Carved Timber (`#7D5432`) with Muted Brass (`#B88B4A`) turn indicators.
- **HUD Cards:** Warm Parchment (`#DFD3BC`) with high-contrast dark ink typography for instant score legibility.
- **Accents:** Amber Gold (`#F2B84B`) for active turn / combo highlights; River Blue (`#4EA3E8`) for secondary cues.

### 4.2 Color + Silhouette Pairing (Colorblind-Safe by Default)
Color is **never** the sole differentiator. Each Slice 0 base token pairs a distinct hue with an unmistakable carved silhouette:

| `TokenColor` | Value | Silhouette / Icon Concept | Visual Contrast Cue |
|---|---|---|---|
| **Blue** | `0` | River Teardrop | Tall pointed top, cool sheen |
| **Red** | `1` | Camp Ember / Faceted Diamond | Sharp 4-point angular outline |
| **Green** | `2` | Pine Leaf / Trefoil | Organic stepped/notched silhouette |
| **Yellow** | `3` | Sun Coin / Amber Hexagon | Broad geometric 6-sided medallion |
| **Purple** | `4` | Dusk Crescent / Star-Berry | Concave crescent / distinct notch |
| **Orange** | `5` | Hearth Shield / Acorn | Rounded cap with tapered base |

### 4.3 Portrait Mobile Framing & Ergonomics
- **Safe-Area Framing:**
  - **Top HUD Band** *(below notch / Dynamic Island)*: P1 & P2 parchment cards, brass active-turn border, and **5 tactile Move Pips** (lit amber brass → recessed empty slot).
  - **Center Board Band (~60% height):** Recessed `8x8` grid with **mandatory left/right edge padding (`≥ 16–20 pt`)** so swiping tiles in columns `x = 0` or `x = 7` never triggers Android/iOS OS edge-back gestures.
  - **Bottom Band** *(above home indicator)*: Clean resting space in Slice 0 (reserved for future Phase 3 booster/emote bar) so thumbs never collide with OS swipe-up bars.
- **Dual Input Ergonomics:** Support both **short physical-DPI swipe** (~22% of tile width) and **tap-then-tap adjacent selection**, making one-handed mobile play and WebGL mouse play equally effortless.

---

## 5. Single-Player Track & Onboarding *(Phase 2 Vision)*

Players should be able to enjoy `Match3PvP` without ranked anxiety and learn board-reading naturally:
1. **Zero-Modal First Minute:** Drop new players onto a live board immediately. Highlight one legal swap with a subtle brass pulse; let the tactile swap-and-cascade loop teach itself without multi-screen text popups.
2. **Campfire Trail (Single-Player Track):** Short, self-paced solo stages with clear, stress-free goals (e.g., *score target in 15 moves*, *trigger 2 cascades*, *win a 3-turn practice duel against the Camp Bot*). No punitive energy timers that lock players out after a loss.
3. **Seamless Bridge to 1v1 PvP:** Ranked 1v1 unlocks quickly once a player finishes the brief opener, while the Single-Player Track stays permanently available for offline or low-pressure play (and runs cleanly behind `IsPvP == false` when gentle solo pacing is used).

---

## 6. Fair Hybrid Monetization & Anti-Fatigue Rules *(Phase 5 Vision)*

Player trust is the primary retention engine for a competitive Match-3 game:
- **Zero Pay-to-Win:** No purchasable score multipliers, extra PvP moves, or rigged refill rates. Ranked PvP (`IsPvP == true`) stays strictly uniform and skill-driven.
- **Zero Forced Interstitials:** Never interrupt post-match flow with unprompted full-screen video ads.
- **Opt-In Rewarded Ads (Capped):** Strictly player-initiated (e.g., bonus daily Camp Chest or cosmetic currency), capped at **4–5 views/day** with exact rewards shown upfront.
- **Starter Bundle:** A single, fair-value one-time pack (signature Timber/Lantern frame, starter mascot portrait, cosmetic coins) surfaced cleanly in the shop—never shoved via aggressive pop-up loops.
- **Seasonal Camp Pass (Battle Pass) & Cosmetics:** Free + Premium cosmetic tracks offering crafted board frames, token material sets, mascot portraits, and subtle victory flourishes—giving long-term spenders pride of ownership without distorting PvP fairness.
- **Anti-Fatigue UI Law:** No fake urgency countdowns, no persistent red notification dot spam on store buttons, and no "pay to save your streak" dark patterns.
