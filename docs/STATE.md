# cook: state (2026-12-13)

**Phase:** slice 1 (recipes by hand) built on branch `slice-1-recipes`, not yet checked with the full `base/tools/check.sh`; slices 2 to 8 of `docs/PLAN.md` follow.
- Slice 1: list (card grid, search by name or ingredient, favourites), detail, new/edit/bin, parsed ingredient lines, `/woche` placeholder; migration 004; the example Items are gone.

- `docs/PLAN.md`: purpose, Mealie stock-taking (read-only), boundary to pantry/life/calendar, screens, data, Mealie import, base parts, gaps, 8 slices.
- Mockups: `docs/mockup/*.html` (base `tokens.css` + `kit.css`, own `mockup.css`), pictures `docs/mockup-*-phone.png` (375 px) and `-wide.png` (1440 px), light.
- Owner decisions of 2026-12-13 are in `docs/PLAN.md`; open: his yes to the plan. New cross-app point: a shared product catalogue as its own app "Produkte" (affects pantry, receipts, health).
- Next after his yes: `git init` from base (`new-app.sh`), slice 1. Per C-14 the link-import fetch guard and a cooking timer are built in base on a branch, not in cook.
