# cook: state (2026-12-22)

**Phase:** building. The app is now **Haushalt** (Household): one app for recipes, shopping list, stock and week; the repository, project and namespaces stay `Cook`. Base 2.0.1-dev.68.

- Plan: the planning notes outside the repository; in the repository `docs/PLAN.md` (recipes, decisions 1-11 of 2026-12-13) with a note on top, `docs/FEATURES.md`.
- Branch `feat/haushalt-recipes`: recipes by hand (table with filter bar and sort, detail, new, edit, delete with Undo, private recipes) on the current base, nothing left of the start template. Not merged into `dev`.
- Next: merge into `dev`, then step 1 (photo, stars and favourite toggles, categories, servings, cards/table switch), step 2 (things and the shopping list), step 3 (stock).
- Wanted from base: an app name per language; a row of five stars (the rating is a badge until then). The list is the base table; the switch to cards comes with the photos.
- Not now: release, deploy, switching Mealie off (the owner's yes).
