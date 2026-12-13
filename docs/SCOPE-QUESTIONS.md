# cook: scope questions (first draft, 2026-11-27)

Status: **draft, not agreed.** Nothing is built and there is no repository. The answers go into `docs/SCOPE.md`.

## What cook is (working idea)

cook keeps **the household's recipes and what is cooked when**: collecting recipes (by hand, from a web page, from a photo), finding them again, cooking from them on the phone, and planning the week's meals. It works on its own (own sign-in, no other app needed); opened through JulOS it is signed in at once. It uses AI only through the JulOS gateway.

## What exists today: Mealie (first look, for `docs/INVENTORY.md`)

From the stack `mealie` in the private stack repository (read only):

- Mealie **v3.29.0**, one container, kept current by Renovate. Port 9925, on the shared proxy network.
- **One data volume, no PostgreSQL**: Mealie's default SQLite database with images and backups in `/app/data`.
- **Nothing else is set**: no mail, no OpenID/LDAP sign-in, no AI key (Mealie can use OpenAI for importing recipes and parsing ingredients), no extra settings beyond the time zone.
- Stack in the repository since 2025-10; no other stack or JulOS code refers to it.

What the repository **cannot** show, so the owner has to say: how many recipes there are, whether the meal plan, shopping list, cookbooks/tags, household sharing or the import from URLs are used, and who else signs in.

Mealie has a full export (zip with JSON and images) and a documented API. Taking recipes over is a solved problem, if wanted.

## Questions for the owner

### A. Mealie

1. **Does cook replace Mealie?** Yes, Mealie is switched off once cook has what he uses / both run side by side for a long time / undecided until cook is there.
2. **Do his recipes move over?** All of them with images (and tags, ratings, notes) / only the recipes, plans and lists start new / start empty.
3. **What does he use in Mealie?** Collecting recipes / import from web pages / week plan / shopping list / cooking view on the phone / sharing with the household / hardly anything.

### B. What it is for

4. **What comes first in 1.0?** The recipe collection with web import / the week plan / "what can I cook with what is here" (needs pantry) / cooking mode on the phone.
5. **Who uses it?** The owner and the second person as one household with one collection (assumed, as in pantry and calendar) / more of the family / each their own collection.
6. **Where do recipes come from?** Typed / web page (read the page's recipe data, the AI as fallback) / photo of a cookbook page or handwritten card (images need an API-key provider in the gateway, the Codex bridge takes none) / Instagram, YouTube and similar.

### C. Recipes

7. **How exact are ingredients?** Free text lines / parsed into quantity, unit and food (needed for scaling, the shopping list and pantry) / plus nutrition (that would rather be `health`).
8. **Scaling and units:** scale by servings / convert units / neither.
9. **Organising:** tags / categories (breakfast, main, baking) / cookbooks / ratings and "cooked it N times" / notes per cooking.

### D. Plan and cooking

10. **Week plan:** yes, by day and meal / a loose list "this week" / no.
11. **Into calendar?** The plan appears in `calendar` (cook delivers dates) / no.
12. **Cooking mode:** step by step, screen stays on, timers from the text / just the recipe page.

### E. The AI (through the JulOS gateway, a daily limit)

13. What may it do? Import a recipe from a page or photo / parse ingredients / propose the week plan (from taste, season, what is at home) / "what can I cook with what is here" / translate and convert.

### F. Sharing

14. **Outside the household:** never / a read-only link to one recipe (that is a door without an account, SEC-07, still open at base) / public recipe pages via `pages`.

## Open boundaries with other apps (not to be decided by cook alone)

| App | Boundary to settle | cook's proposal |
|---|---|---|
| `pantry` | Ingredients, the food list, the shopping list; Mealie has all three today. pantry's draft: pantry owns stock and the shopping list. | **pantry owns the shopping list and the stock.** cook owns recipes, the plan and the ingredient lines of a recipe. cook **delivers** missing ingredients of a recipe or plan onto pantry's list, **reads** the stock ("is it here?", "what can I cook"), and after cooking may **report** what was used. The shared food names (e.g. "Zwiebel", one id for list, stock and recipe) are best owned by pantry and read by cook; cook keeps its own text if pantry is not there. Sent to the pantry chief 2026-11-27. |
| `todo` | todo's inventory proposes pantry owns shopping | nothing for cook; cook never writes to todo. |
| `calendar` | meals on days | cook may deliver dates ("Lasagne, Sunday") into calendar's door. |
| `receipts` | what was bought | nothing directly; goes through pantry. |
| `health` | nutrition, calories | not in cook 1.0; at most a later read capability. |
| `life` | "cooked something new" as a quest | cook may offer a small read capability (meals cooked per day, no recipe names unless allowed). |
| `pages` | public recipe pages | only if the owner wants sharing outside the household. |

## Out (proposal)

Online ordering, offers and leaflets, a social recipe community, nutrition tracking, stock-keeping and the shopping list itself (pantry).
