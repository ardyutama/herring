# Herring Brand Guide

Canonical brand identity, icon kit, lockups, and reference sketches for **Herring**, exported from Figma (`Herring Brand & Logo Exploration`, page `03 · Finalists — Dapper vs Signal (Green + Blue)`, finalized right-hand pair `22:366` and `22:295`).

> **Integration note:** The Herring identity and Spring Green Lead semantic status palette are integrated into `src/Herring.Client/src/style.css`, client favicons in `src/Herring.Client/public/{favicon.ico,favicon.svg,apple-touch-icon.png}`, and the amended [`docs/adr/0008-client-design-language.md`](../adr/0008-client-design-language.md).

---

## 1. Brand Essence

- **Brand Name:** Herring
- **Identity Direction:** Dapper Leap — Green + Blue Identity (`BLUE-LEAD TILE · BLUE SIDEBAR, GREEN ACCENT`)
- **Tagline:** *Sharply sorted. Swiftly shortlisted.*
- **Sample Line:** *A tidy school of CVs, shortlisted.*

---

## 2. Logo & Mark System

### Canonical Mark (`Dapper Leap` — 4-vector)

All standalone icons, favicons, and horizontal lockups standardize on the refined **4-vector Dapper Leap mark** (source node `22:297`):

- **Geometry:** 4 native vector paths (outer body + tail stroke, curved gill stroke, solid eye dot, solid necktie knot/pinch/blade) built on a `64×64` construction grid (`128×128` SVG viewBox) with an `8px` safe zone at 64px (`16px` safe zone at 128px).
- **Mark fill/stroke on Cobalt tile:** Warm off-white **`#FFFEF8`** (with `stroke-linecap="round"` and `stroke-linejoin="round"`).
- **Monochrome mark:** `icons/herring-mark-mono.svg` uses `currentColor` for single-color contexts (watermarks, monochrome print, tinted UI).
- **Tile proportions:** Rounded square filled with **Cobalt Marine `#1457D6`**, corner radius ~18.75%–25% by size (`r=24` at `128px`, `r=12` at `48px`, `r=9` at `36px`, `r=8` at `32px`, `r=4` at `16px`).
- **iOS Apple Touch Icon (`180×180`):** Full-bleed square `#1457D6` background with no transparent corners (iOS applies its own squircle mask).

### Horizontal Lockups

- **Composition:** `36×36` Cobalt Marine tile (`r=9`) paired horizontally with the `"Herring"` wordmark set in **Host Grotesk Bold** (outlined to vector paths in SVG for font-independent rendering).
- **Dark surface lockup (`lockups/herring-lockup-dark.*`):** `#FFFFFF` wordmark for **Deep Harbor `#111F31`** sidebars and dark surfaces.
- **Light surface lockup (`lockups/herring-lockup-light.*`):** `#111F31` wordmark for **Cool Canvas `#F2F7FB`** and `#FFFFFF` surfaces.

---

## 3. Core Color System

Core brand and surface colors are published in machine-readable form in [`tokens.json`](./tokens.json) and [`tokens.css`](./tokens.css).

| Token | Role | Hex | Notes |
| --- | --- | --- | --- |
| **Cobalt Marine** | Primary Brand & Tile | `#1457D6` | Sole primary blue; carries the `#FFFEF8` mark at >6:1 contrast |
| **Deep Harbor** | Secondary Blue / Dark Sidebar | `#111F31` | Dark navigation sidebar, cover panels, light-mode wordmark |
| **Spring Green** | Secondary Green Accent | `#25CE8A` | Active sidebar indicator and secondary accent (`#11161C` ink on green, ~8.9:1) |
| **Cool Canvas** | Primary Light Canvas | `#F2F7FB` | Primary light application background |
| **Elevated White** | Cards & Panels | `#FFFFFF` | Elevated containers on Cool Canvas; primary text on Dark surfaces |
| **Deep Ink** | Primary Text on Light | `#0C2340` | Primary foreground text on `#F2F7FB` and `#FFFFFF` |
| **Muted Slate** | Secondary Text on Light | `#475569` | Secondary labels and metadata on light surfaces |
| **On-Dark Muted** | Secondary Text on Dark | `#9BA9BD` | Secondary labels and metadata on Deep Harbor / dark cards |
| **Mark Warm White** | Tile Mark Color | `#FFFEF8` | Stroke and fill for the Dapper Leap mark inside Cobalt tiles |
| **Dark Green Pill** | Accent Pill Surface | `#0B2A24` | Dark accent pill background paired with mint ink `#6EE7C1` |

### App Semantic Mapping (Spring Green Lead)

Application semantic status tokens are locked by the amended [`docs/adr/0008-client-design-language.md`](../adr/0008-client-design-language.md), implemented in `src/Herring.Client/src/style.css`, and published in [`tokens.json`](./tokens.json) and [`tokens.css`](./tokens.css).

| Status | Background | Foreground | Solid Fill | Ink on Solid |
| --- | --- | --- | --- | --- |
| **Shortlisted** | `#D6F5E6` | `#05573A` | `#25CE8A` | `#11161C` |
| **Flagged** | `#FDECC4` | `#6A3A00` | `#F4B73F` | `#11161C` |
| **Rejected** | `#E6EBF2` | `#33425A` | `#475569` | `#FFFFFF` |
| **New** | `#E7EFFD` | `#0F3D9C` | | |
| **Hired** | `#1457D6` | `#FFFFFF` | | |
| **Filled** | `#D6F5E6` | `#05573A` | | |
| **Runaway / Error** | `#FBE4E2` | `#8C1D18` | `#B42318` | |
| **Open vacancy / round badge** | `#111F31` | `#25CE8A` | | |
| **Closed vacancy / round badge** | `#E6EBF2` | `#33425A` | | |

---

## 4. Typography

| Role | Typeface | Weights | Scope |
| --- | --- | --- | --- |
| **Display & Wordmark** | **Host Grotesk** | `600` SemiBold, `700` Bold | Brand wordmark, page/section display headings |
| **UI Body & Controls** | **Figtree** | `400` Regular, `500` Medium, `600` SemiBold, `700` Bold | Tables, candidate rows, chips, buttons, body copy |
| **Monospace Accent (Optional)** | **Geist Mono** | `400` Regular, `500` Medium, `600` SemiBold | Strictly scoped to tabular counters, keyboard shortcut chips (`kbd`), hex codes, and technical metadata |

---

## 5. Brand Guardrails

1. **No red or purple** in core brand identity or promotional surfaces.
2. **No AI sparkles** or generic star/wand iconography.
3. **No teal-only monotony** — preserve the deliberate Cobalt Marine + Deep Harbor blue structure with Spring Green reserved as a secondary accent.
4. **Legibility at 16px** — never add fine details to the mark that collapse at browser favicon scale.

---

## 6. Exported Asset Inventory

### Brand Specs & Tokens

| File | Description |
| --- | --- |
| `docs/brand/BRAND.md` | This brand guide |
| `docs/brand/tokens.json` | W3C DTCG design tokens (brand, colors, typography, radii) |
| `docs/brand/tokens.css` | CSS custom properties (`--herring-*`) |

### Reference Sketches (`docs/brand/sketches/`)

| File | Source Node | Dimensions / Format | Description |
| --- | --- | --- | --- |
| `herring-brandkit-board.png` | `22:366` | `3360×2240` PNG (`@2x`) | Full 6-panel Brandkit Board |
| `herring-brandkit-board.pdf` | `22:366` | `1680×1120` PDF | Vector/print-ready Brandkit Board |
| `herring-lockup-scale-sheet.png` | `22:295` | `1152×966` PNG (`@2x`) | Optical scale check (`128/48/32/16px`) & lockups |
| `herring-app-surface-card.png` | `22:414` | `1024×912` PNG (`@2x`) | Panel 03 (`03 · Product Application`) |
| `herring-app-surface-mockup.png` | `22:416` | `912×728` PNG (`@2x`) | Bare browser window app surface mockup crop |

> **Provenance note:** Both Figma source frames (`22:366` and `22:295`) are synchronized to the canonical palette (`#1457D6` Cobalt Marine, `#111F31` Deep Harbor, `#25CE8A` Spring Green, `#F2F7FB` Cool Canvas), and all standalone files in `icons/` and `lockups/` standardize on the 4-vector `#FFFEF8` Dapper Leap mark (`22:297`). The exported Figma board PNG retains early finalist copy (`Signal Herring` fallback note, `Prepared Replies` nav label, and footer stamp). `BRAND.md`, `CONTEXT.md`, and `docs/adr/0008-client-design-language.md` are authoritative.

### Icons & Favicons (`docs/brand/icons/`)

| File | Format / Size | Usage |
| --- | --- | --- |
| `herring-mark.svg` | SVG (`128×128`) | Standalone 4-vector mark (`#FFFEF8`, transparent background) |
| `herring-mark-mono.svg` | SVG (`128×128`) | Standalone 4-vector mark using `currentColor` |
| `herring-tile.svg` | SVG (`128×128`, `rx=24`) | Primary rounded Cobalt Marine (`#1457D6`) app tile |
| `favicon.svg` | SVG (`128×128`, `rx=24`) | Modern browser SVG favicon |
| `favicon.ico` | ICO (`16`, `32`, `48`px) | Multi-size legacy browser favicon |
| `herring-tile-16.png` | PNG (`16×16`) | Browser tab / dense UI icon |
| `herring-tile-32.png` | PNG (`32×32`) | Standard favicon / small tile |
| `herring-tile-48.png` | PNG (`48×48`) | Desktop / medium tile |
| `herring-tile-128.png` | PNG (`128×128`) | High-DPI tile / app listing |
| `apple-touch-icon-180.png` | PNG (`180×180`, opaque) | iOS home screen touch icon (full-bleed Cobalt square) |
| `herring-tile-192.png` | PNG (`192×192`) | Web manifest / Android icon |
| `herring-tile-512.png` | PNG (`512×512`) | High-resolution PWA / splash icon |

### Horizontal Lockups (`docs/brand/lockups/`)

| File | Format / Size | Usage |
| --- | --- | --- |
| `herring-lockup-dark.svg` | SVG (`128×36`, transparent) | Bare horizontal tile + white outlined `"Herring"` wordmark (for dark surfaces) |
| `herring-lockup-dark.png` | PNG (`256×72`, `@2x`, transparent) | Retina raster bare dark-surface lockup |
| `herring-lockup-dark-surface.svg` | SVG (`168×68`, `#111F31` card) | Padded Deep Harbor (`#111F31`) surface-backed dark lockup |
| `herring-lockup-dark-surface.png` | PNG (`336×136`, `@2x`) | Retina raster Deep Harbor surface-backed dark lockup |
| `herring-lockup-light.svg` | SVG (`128×36`, transparent) | Bare horizontal tile + `#111F31` outlined `"Herring"` wordmark (for light surfaces) |
| `herring-lockup-light.png` | PNG (`256×72`, `@2x`, transparent) | Retina raster bare light-surface lockup |
| `herring-lockup-light-surface.svg` | SVG (`168×68`, `#F2F7FB` card) | Padded Cool Canvas (`#F2F7FB`) surface-backed light lockup |
| `herring-lockup-light-surface.png` | PNG (`336×136`, `@2x`) | Retina raster Cool Canvas surface-backed light lockup |
