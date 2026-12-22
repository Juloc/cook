# cook: state (2026-12-22)

**Shopping list** (branch `feat/einkaufsliste`, not merged into `dev`): migration 005 (things, aisles, lists, entries with a row version), page Liste with live rows, ingredients from a recipe, settings for aisles and lists, list tools. Tick and untick set a state on a row version (done, already, outdated): the offline part of base will use these services. Not built: stock, "low in stock", shop mode, offline, barcode, prices. Base parts missing: a field where Enter sends and a pasted list keeps its lines (so several lines are a dialog of their own); a SortableList without the switch and with a link on the name (the settings use ListRow with up and down); a row group with a title of data (coming with the base); a Table without its header row; page actions that a swap or the live region can change ("shopping done" appears for another person's tick only after a reload).
**Phase:** building. The app is now **Haushalt** (Household): one app for recipes, shopping list, stock and week; the repository, project and namespaces stay `Cook`. Base 2.0.1-dev.68.

- Plan: the planning notes outside the repository; in the repository `docs/PLAN.md` (recipes, decisions 1-11 of 2026-12-13) with a note on top, `docs/FEATURES.md`.
- Branch `feat/haushalt-recipes`: recipes by hand (table with filter bar and sort, detail, new, edit, delete with Undo, private recipes) on the current base, nothing left of the start template. Not merged into `dev`.
- Next: merge into `dev`, then step 1 (photo, stars and favourite toggles, categories, servings, cards/table switch), step 2 (things and the shopping list), step 3 (stock).
- Wanted from base: an app name per language; a row of five stars (the rating is a badge until then). The list is the base table; the switch to cards comes with the photos.
- Not now: release, deploy, switching Mealie off (the owner's yes).
