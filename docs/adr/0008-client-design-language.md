# ADR-0008: Client design language — Herring (Harbor/Cobalt/Spring, light-only)

## Status

Accepted (amended 2026-12-18 for the Herring redesign)

## Context

The client design was originally settled in a grill-with-docs session (2026-09-01) as a
warm-neutral light-only tool using Geist. On 2026-12-18, the client adopted the
**Herring** visual identity and layout redesign (prototyped and validated across desktop
and mobile viewports): a Harbor-dark chrome paired with a cool ice-canvas workspace,
Cobalt brand actions, and the Spring Green Lead semantic status palette. The product
remains a dense internal productivity tool, light-only (dual-mode doubles every color
decision and test surface). The design-taste frontend skill applies selectively:
anti-slop discipline, typography, color/shape consistency locks, and layout discipline —
not marketing hero/bento/marquee rules.

## Decision

1. **Brand identity & typography**: adopt **Herring** (Cobalt `#1457d6` rounded-square
   fish mark, favicon, tagline *"Sharply sorted. Swiftly shortlisted."*) and a three-voice
   bundled font system via `@fontsource`:
   - **Host Grotesk** (`@fontsource/host-grotesk`, weights 600–700) for display headings
     (`h1`–`h3`, vacancy titles, stat headlines) with tight `-0.01em` tracking.
   - **Figtree** (`@fontsource/figtree`, weights 400–700) for UI body copy (`14.5px / 1.45`).
   - **Geist Mono** (`@fontsource/geist-mono`, weights 400–600) for eyebrows, table headers,
     keyboard hints (`kbd`), and tabular numeric counters.
   No serif anywhere.
2. **Theme lock (light-only, Spring Green Lead palette)**:
   - Canvas & surfaces: app canvas `#f2f7fb`, cards `#ffffff` with `#e8eef5` hairline border
     and soft ink shadow, subtle surface `#f8fbfe`, segmented track `#e8eff6`, evidence
     canvas `#e4ebf3`, progress track `#e1e9f2`.
   - Chrome & brand: Harbor sidebar and PDF toolbar `#111f31` (active item `#2b3b50`, muted
     text `#9ba9bd`, Spring Green `#25ce8a` indicator dot), ink `#0c2340`, slate `#475569`,
     Cobalt primary `#1457d6` (hover `#0f47b0`, tint `#e7effd`).
   - Semantic review statuses (Spring Green Lead):
     - **Shortlisted**: `#d6f5e6` / `#05573a`, solid `#25ce8a` (`#11161c` ink on solid).
     - **Flagged**: `#fdecc4` / `#6a3a00`, solid `#f4b73f` (`#11161c` ink on solid).
     - **Rejected**: `#e6ebf2` / `#33425a`, solid `#475569` (white ink on solid).
     - **New**: `#e7effd` / `#0f3d9c`.
     - **Hired**: `#1457d6` / `#ffffff`; **Filled**: `#d6f5e6` / `#05573a`; **Runaway / Error**:
       `#fbe4e2` / `#8c1d18`, solid `#b42318`.
     - **Open vacancy/round**: `#111f31` pill with `#25ce8a` dot and text; **Closed**: `#e6ebf2`
       pill with lock icon.
3. **Density & layout grammar**: working-dense (5–6/10) with ≥40px review action targets,
   segmented filter bars (`.herring-seg`), a 4-card overview strip on Vacancy Detail
   (Progress, Hiring Plan, Form Layout, Screening Rules; collapsible on mobile), numbered
   Vacancy Requirements chips, and horizontal Intake Round tabs integrated atop the
   candidate list card.
4. **Shape lock**: 12px cards/modals, 10px primary buttons/segmented tracks/inputs,
   full-pill badges and phrase chips.
5. **Motion**: restrained (3–4/10): CSS transitions only; honor `prefers-reduced-motion`;
   no scroll-driven animation, no marquees, no perpetual loops.
6. **Design source of truth**: Nuxt UI v4 remains the component layer per ADR-0007; all
   theming flows through `@theme`, `:root` Nuxt UI CSS token overrides, and shared
   `.herring-*` semantic classes in `src/style.css`, plus `ui.colors` in `vite.config.ts`.
   No `App*` wrappers, no `src/shared/ui/`.
7. **Review workspace (S4) layout**: full-viewport edge-to-edge split with the Harbor
   sidebar auto-collapsed to its icon rail. The evidence pane (PDF viewer with a Harbor
   dark sticky toolbar on `#e4ebf3` canvas, or Form Answers header + answers cards) takes
   ~60% (`3fr`) and the supporting checklist/details/email/notes column takes ~40% (`2fr`).
   On narrow viewports (`< lg`), a header segmented control toggles between Evidence and
   Review panes.
8. **Review action bar**: mouse-first buttons (`Prev`, outlined/solid `Shortlist` / `Flag` /
   `Reject` with `S`/`F`/`R` mono kbd hints, `Hire outcome` dropdown, live `Triage Mode` /
   `Editing Mode` status pill, `Shortcuts ?`, `Next`). Hit targets ≥44px on desktop.
9. **Notes commit contract**: a review decision (Shortlist/Flag/Reject) silently saves
   pending notes; Prev/Next navigation auto-saves too. No explicit Save dependency, no
   unsaved-changes warnings. The backend slice must honor decision-as-commit.
10. **Tables are semantic**: both VacancyTable and CandidateList use semantic `<table>`
    markup with sticky `#f8fbfe` Geist Mono headers on desktop and responsive stacked card
    layouts below `md`.
11. **Decision verbs, status adjectives**: action-bar buttons use glossary verbs
    (**Shortlist / Flag / Reject**); status badges use glossary adjectives
    (Shortlisted / Flagged / Rejected).
12. **Review workspace is a route**: `/vacancies/:id/rounds/:roundId/review/:candidateId` —
    deep-linkable, browser back returns to the candidate list, Prev/Next and keyboard
    shortcuts map to router navigation.
13. **Review left panel**: Requirements checklist and Candidate Details pinned and always
    visible; Source Email collapsed by default with an explicit "Open" affordance; Notes
    and phrase chips visible at the bottom.
14. **State language**: shape-matched skeletons for tables and review panes; errors render
    inline in the region that failed, never toast-only; empty states are one sentence plus
    one action button; settled-round, screened-out, and prior-application notices render
    as full-width flat banners above the split body.
15. **No dead UI**: upcoming nav items live as tickets, not placeholders; comparison
    switches from design prototypes are excluded from production builds.
16. **Design-taste skill scope**: full state cycles (loading/empty/error per region),
    inline errors, one-sentence-plus-one-action empty states, WCAG AA contrast on every
    control, no dead UI, emoji-free UI, and the shape/color/density locks above.

## Consequences

- `package.json` bundles `@fontsource/figtree`, `@fontsource/host-grotesk`, and
  `@fontsource/geist-mono` (replacing `@fontsource/geist`) so typography works offline on
  internal office PCs.
- All Nuxt UI semantic variables (`--ui-primary`, `--ui-text-*`, `--ui-bg-*`, `--ui-border*`)
  resolve to the Herring Spring Green Lead palette in `src/style.css`, keeping all dialogs,
  buttons, inputs, and badges visually unified without custom wrapper components.
