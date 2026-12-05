# Design system specification

Status: **specification only.** No web application or design tokens are implemented yet. This
document defines the system the frontend milestone will build, so screens are composed rather than
improvised.

## Principles

- Information density with breathing room; the data is the interface.
- Precision over decoration: no gradients as structure, no glassmorphism, no oversized type.
- One accent colour, used to mean "interactive" or "selected", never for ornament.
- Every state (loading, empty, error, success, disabled, focus) is designed, not left to defaults.
- WCAG 2.2 AA is the floor: 4.5:1 body text contrast, 3:1 large text and UI boundaries, visible
  focus rings, 24x24 minimum pointer targets, no colour-only meaning.

## Colour tokens

Semantic names only; components never reference raw hex values.

| Token | Light | Dark |
| --- | --- | --- |
| `surface.canvas` | `#FAFAF9` | `#0B0C0E` |
| `surface.raised` | `#FFFFFF` | `#141619` |
| `surface.sunken` | `#F2F2F0` | `#0F1114` |
| `border.subtle` | `#E5E5E1` | `#262A30` |
| `border.strong` | `#C9C9C2` | `#3A3F47` |
| `text.primary` | `#16181D` | `#F2F3F5` |
| `text.secondary` | `#5A5F68` | `#A2A8B3` |
| `text.muted` | `#7C828C` | `#787F8A` |
| `accent.default` | `#2F5DDE` | `#7FA0FF` |
| `accent.hover` | `#2549B8` | `#9AB4FF` |
| `accent.subtle` | `#EAF0FF` | `#1A2340` |
| `positive` | `#1E7A4B` | `#5FD39A` |
| `warning` | `#9A5B00` | `#F2B75C` |
| `critical` | `#B3261E` | `#FF8A80` |
| `info` | `#0E6478` | `#6FD0E4` |

Categorical chart series: an eight-colour sequence tuned for adjacent contrast and colour-vision
deficiency, paired with a secondary encoding (pattern or direct label) so series never rely on
colour alone. Sequential ramps are single-hue; diverging ramps are reserved for signed change.

## Typography

- Interface: Inter (or the system UI stack as fallback). Numerals: tabular in tables, KPIs and axes.
- Code and formulas: JetBrains Mono or system mono.
- Scale (rem): `11/0.6875` micro, `12/0.75` caption, `13/0.8125` label, `14/0.875` body,
  `16/1` body-lg, `20/1.25` h3, `24/1.5` h2, `30/1.875` h1, `38/2.375` display.
- Weights: 400 body, 500 labels and headings, 600 emphasis. No 700+ in dense UI.
- Line heights: 1.25 for headings, 1.5 for body, 1.2 for tabular numbers.

## Spacing, radius, elevation

- Spacing scale in 4px steps: 2, 4, 8, 12, 16, 20, 24, 32, 40, 48, 64. Components use tokens, not
  arbitrary values.
- Radii: 4px controls, 6px cards, 8px panels and popovers, 999px pills. Avoid large rounded cards.
- Elevation: `0` flat with 1px border (default), `1` `0 1px 2px rgba(16,18,22,.06)`,
  `2` `0 4px 12px rgba(16,18,22,.10)` for popovers, `3` for modals only.

## Layout

- Application shell: 240px sidebar (collapsible to 56px), 48px top bar, content max-width 1600px,
  24px gutters. Breadcrumbs and page actions share one header row.
- Dashboard grid: 12 columns, 16px gap, widget heights in 80px row units.
- Breakpoints: 640, 768, 1024, 1280, 1536. Sidebar collapses below 1024; tables switch to priority
  columns below 768.

## Components (inventory)

Buttons (primary, secondary, ghost, destructive; sm/md), inputs, selects, combobox, date-range
picker, numeric range, toggles, checkboxes, radio groups, tabs, breadcrumbs, command palette,
sidebar item, badge, tooltip, popover, dropdown menu, dialog, drawer, toast, inline alert, banner,
table (sortable, resizable, virtualized), empty state, skeleton, progress, stepper, KPI card, chart
frame with metric definition disclosure, filter bar, widget menu, version history list.

Every async component defines: loading skeleton (no spinners for content areas), empty state with
one primary action, error state with retry and correlation id, success feedback via toast, and
`aria-live` announcements for background completion.

## Motion

150ms ease-out for hover and focus, 200ms for popovers, 250ms for drawers. No parallax, no looping
animation. Respect `prefers-reduced-motion`. Charts animate once on first render only.

## Charts

- Titles state the question, subtitles state metric and filter context.
- Axes start at zero for bars; lines may use a non-zero baseline only with a visible note.
- Direct labels before legends; legends only when more than one series.
- Tooltips show the exact value, the aggregation, and the filter state.
- Every chart exposes its metric formula via an info affordance, and a table view for accessibility.

## Accessibility and keyboard

Full keyboard path for navigation, filters, widget configuration and the command palette;
`Cmd/Ctrl+K` for search; roving tabindex in grids; focus trapped only in modals; escape closes
overlays; screen-reader names on icons and charts; no time-limited interactions.
