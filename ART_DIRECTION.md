# Match3PvP — Art Direction & Visual Asset Standards

> **Scope:** Binding visual, color, silhouette, HUD, and Unity 6 sprite-import rules for `Match3PvP`. Complements `GAME_DESIGN_DOCUMENT.md` (vision) and never overrides `MASTER_PLAN.md` constants or `ENGINEERING_STANDARDS.md` architecture law.

---

## 1. Visual Pillars & Hard Anti-Goals

### Visual Pillars
1. **Calm Tabletop Utility ("Timber Camp"):** Grounded outdoor craft-table materials—matte slate, dark walnut tray, warm brushed wood frame, muted brass accents, and parchment HUD cards. Built for long, comfortable sessions in dim rooms or bright commutes.
2. **Instant 200 ms Readability:** Every token on the `8x8` grid must be identifiable by **silhouette alone** (100% playable in grayscale) and by **value/hue contrast** against the recessed `#2D241E` tray.
3. **Restrained Tactile Depth:** Tokens are physical machined/carved game pieces—not flat MS-Paint cutouts and not noisy 3D renders. Depth comes strictly from three disciplined layers: a crisp dark outer stroke, a soft top-lit edge sheen, and a restrained inner bottom bevel/shadow.

### Hard Anti-Goals (Strictly Forbidden)
- **Zero Fantasy Props:** No shields, swords, acorns, runes, glowing magic gems, heraldic crests, scrolls, or ornate filigree borders.
- **Zero Casino / Neon Clutter:** No hot-pink/cyan neon bloom, no pulsing rainbow gradients, no glossy candy specular blobs, and no screen-filling particle spam.
- **Zero Muddy Low-Contrast Gradients:** Never use dark-on-dark gradients or heavy drop shadows that blur token boundaries into the `#2D241E` tray.

---

## 2. Color & Surface Tokens

| Surface / Role | Hex | Usage & Contrast Rule |
|---|---|---|
| **Backdrop / Slate** | `#1F282B` | Full-screen low-glare matte background (OLED-friendly, zero visual noise). |
| **Recessed 8×8 Tray** | `#2D241E` | Primary board well; checkerboard cells alternate `±4%` (`#271F1A` / `#332922`) so grid lanes read without competing with tokens. |
| **Timber Frame** | `#7D5432` | Simple beveled wooden border around the 8×8 well—clean straight edges and subtle rounded corners, zero ornate carving. |
| **Muted Brass Trim** | `#B88B4A` | Thin inner frame bezel, corner rivets, turn indicator border, and lit move pips. |
| **UI Cards / Parchment** | `#DFD3BC` | Player 1/2 score cards and modal panels, paired with high-contrast dark slate ink (`#1F282B`) for instant numeric legibility. |
| **Primary Accent (Amber)** | `#F2B84B` | Active turn highlight, combo `+pts` popups, selection ring. |
| **Secondary Accent (River)** | `#4EA3E8` | Secondary HUD highlights, neutral/info cues. |

---

## 3. 6-Color Token Geometry & Polish Spec (Slice 0)

All 6 Slice 0 base tokens use **pure, unmistakable geometric silhouettes**—zero fantasy iconography—with identical tactile craft rules so the board reads as one cohesive physical set:

| `TokenColor` | ID | Base Fill Hex | Geometric Silhouette | Peripheral Readability Cue |
|---|---|---|---|---|
| **Blue** | `0` | `#4EA3E8` | **Circle** | Pure round disc; zero corners. |
| **Red** | `1` | `#D94B4B` | **Rounded Square** | Full-width 4-corner block. |
| **Green** | `2` | `#4EA864` | **Upright Triangle** | 3-point silhouette; wide flat base, single top apex. |
| **Yellow** | `3` | `#F2B84B` | **Hexagon** | 6-sided flat-top geometric tile. |
| **Purple** | `4` | `#9B6BD1` | **Diamond** | 45° rotated rhombus; sharp vertical/horizontal peaks. |
| **Orange** | `5` | `#E67E3A` | **Rounded Plus (`+`)** | Concave 4-arm geometric cross; instantly distinct from all convex polygons. |

### Shared Tactile Polish Spec (Mandatory Across All 6 Tokens)
- **Canvas & Padding:** `256 × 256 px` lossless PNG (authored at `4×` / `1024 × 1024` and downsampled with Lanczos), centered with **`12%` safe padding** (`~30 px` per side) so tokens never collide visually with adjacent cell borders or clip during `1.08×` selection lift.
- **Outer Stroke:** Consistent `8–9 px` (at `256 px` output) dark charcoal-walnut outline (`#1A1512`) to separate every color crisply from `#2D241E`.
- **Top-Edge Rim / Sheen:** Consistent 12-o'clock directional light—subtle `20–28%` warm-tinted top inner rim highlight (`1–2 px` crisp edge + soft upper inner plane). Never use blobby white candy ovals.
- **Inner Bevel / Bottom Shadow:** Soft `25–30%` darkened lower bevel edge + subtle `4–6 px` downward contact shadow (`rgba(15, 11, 9, 0.35)`) so pieces sit physically inside the recessed tray.
- **Value Separation:** Keep midtone luminance balanced across all 6 fills (`Yellow` slightly brighter, `Purple` and `Blue` never so dark they sink into `#2D241E`).

---

## 4. HUD & Turn Clarity

- **Player 1 / Player 2 Cards:** Compact warm parchment (`#DFD3BC`) cards in the top safe-area band (below notch/Dynamic Island) with dark slate `#1F282B` tabular numerals so scores never jitter horizontally as digits increment.
- **Active Turn Indicator:** Crisp muted brass / amber gold (`#B88B4A` → `#F2B84B`) border highlight on the active player's card; inactive card subtly dimmed (`80%` opacity).
- **5 Move Pips:** Five tactile circular/square brass slots grouped cleanly between or directly beneath the score cards—lit Amber Gold (`#F2B84B`) for remaining moves, recessed Dark Walnut (`#2D241E`) for spent moves.
- **Compact `+pts` Popups:** Short crisp numerals (`+30`, `+60 ×2`) in `#F2B84B` with dark `#1F282B` outline, anchored near the cleared cluster's centroid and **clamped away from the dead-center 2×2 board cells** so players always have an unobstructed view of incoming gravity refills.
- **Edge-Swipe Safe Margins:** Maintain `≥ 16–20 pt` left/right slate margin outside the timber frame on portrait phones so outer-column swipes (`x = 0`, `x = 7`) never trigger OS back gestures.

---

## 5. Unity 6 Import & Asset Pipeline Rules

- **Lossless PNG Source Only:** Author and commit all 2D sprites as lossless `.png` files under `Assets/Art/Tokens/` and `Assets/Art/Arenas/TimberCamp/`. **Never** commit `.webp` or lossy `.jpg` sprites into the source pipeline.
- **Runtime Compression (Unity 6 Importer):** Let Unity handle platform compression on build:
  - **Android & iOS:** `ASTC 6x6` (or `ASTC 4x4` for small high-contrast token atlases) with mipmaps **disabled** (`Generate Mip Maps = false`) for crisp 2D UI/board sprites.
  - **WebGL / Desktop:** Crunch-free `DXT5` / `ETC2` / `RGBA32` (for small atlases) keeping compressed WebGL total download `< 25 MB`.
- **Sprite Atlas Packing:** Pack all Slice 0 tokens, board cells, frame, and selection ring into a single `SpriteAtlas` (`TimberCamp_Slice0.spriteatlasv2`) so the entire 64-tile board batches cleanly with minimal draw calls.
- **Consistent Pivot & PPU:** Every token and cell sprite uses **Center `(0.5, 0.5)` pivot** and identical **Pixels Per Unit (`PPU = 256` for 256 px tokens, `128` for 128 px cells)** so swapping placeholder art for final art never shifts board layout or tween math.
- **Zero `Core/` Coupling:** Replacing or upgrading sprites happens strictly in `Assets/Art/` and `BoardView` / `TileView` inspector bindings—never touching `Assets/Scripts/Core/`.
