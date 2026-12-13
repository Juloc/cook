# cook: state (2026-12-13, evening)

**Phase:** building. The owner's yes to build came through the coordinator on 2026-12-13 ("Kochen" may start). Repository private, branches `main` and `dev`, made from base 2.0.1-dev.9.

- Plan and decisions: `docs/PLAN.md` (owner's decisions 1-11 of 2026-12-13), features of other apps: `docs/FEATURES.md`, first handover: `docs/history/`.
- Mockups: `docs/mockup-*-phone.png` (375 px) and `-wide.png` (1440 px), light; sources `docs/mockup/*.html`. The week shows the owner's meal-prep rhythm.
- Slice 1 (recipes by hand, replaces the start app's Items) is built on branch `slice-1-recipes` (3 commits, pushed, **not merged**): migration 004, services with owner filter (private recipes), card grid, detail, new/edit/trash/undo, `/woche` placeholder, ingredient parser. Its own tests are green (parser, private recipe of A never visible to B, viewer cannot create, page budgets with 10 000 rows).
- **Next step:** on `slice-1-recipes` run `scripts/check-app.sh` (layout rule: `WriteRecipes.cs` holds several services, may need one file per service) and the full `base/tools/check.sh` through devq; look at it at 375 px and wide; then merge into `dev`. After that slice 2 (photo, stars and favourite toggles, categories, servings scaling) and slice 3 (Mealie import).
- Not now: release, deploy, switching Mealie off (owner's yes needed).
- Neighbours: pantry (calls sent 2026-12-13), Produkte (boundary agreed 2026-12-13), health (meal log; its door still to be named).
