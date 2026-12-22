# cook: plan (2026-12-11)

> **2026-12-22:** the cookbook and the stock app become one app, **Haushalt**: recipes, week plan, one shopping list and the stock of everything stored at home (food and more). Where this file says pantry owns list and stock, they are now parts of this app, built in later steps; the recipe details below stay valid.
>
> **Shopping list (built):** `things` is the one table of everything bought, stored or cooked with; an entry without an aisle is under "Other". The same open thing is merged only with entries of the same source (written by hand, or one recipe), so taking a recipe's things off again never removes what somebody wrote.

Status: **plan and mockup only.** Nothing is built and there is no repository. Building starts only after the owner's yes. The open questions of `SCOPE-QUESTIONS.md` are answered here as far as the owner decided them (section "The owner's decisions").

## What the app is for

cook is **the household's cookbook**: the recipes the household likes, found again in two seconds, cooked from on the phone, and planned into the week. The handover's words: "Recipes and cooking". It works on its own (own sign-in, one household per installation, everybody in it sees the same recipes); opened in JulOS it is signed in at once, comes from the JulOS store with one click and uses the shared PostgreSQL.

Three promises:

1. **Find and cook.** A short list of the household's own recipes with photo, time and rating; search by name or ingredient; one tap to a clear cooking view.
2. **Get recipes in without typing.** Paste a link and cook reads the recipe from the page; the AI (through the JulOS gateway) helps only where the page has no recipe data. Typing by hand stays simple.
3. **Plan the week and shop once.** Put recipes on days; cook asks pantry what is at home and sends only what is missing onto pantry's shopping list.

Out: the shopping list and the stock (`pantry`), nutrition and calories (`health`), online ordering, offers, a public recipe community.

## What exists today: Mealie (looked at read-only on 2026-12-11)

One Mealie container with its own SQLite database. Counted in the database (read-only, counts only):

| What | Count | What it says |
|---|---|---|
| people / households | 2 / 1 | one household of two |
| recipes | 8 (first 2025-03, last 2026-03) | small, typed by hand: **none** has a source link |
| ingredient lines | 77, of which 67 free text, 10 tied to a food | ingredients are mostly free text |
| images | 3 of 8 recipes | |
| ratings / comments | 4 / 4 | used a little |
| "last cooked" set | 5 recipes | cooked from it |
| meal plan | 7 entries, one week in 2025-04 | tried once, not kept up |
| shopping list | 1 list, 0 items | never used |
| foods / labels | 222 / 21 | Mealie's default seed, not his data |

**Conclusion:** Mealie holds 8 recipes worth keeping and nothing else in use. Taking them over is small; Mealie can be switched off afterwards (the owner's yes, see decisions).

## Neighbours

| App | Boundary (agreed with pantry's plan of 2026-12-11) |
|---|---|
| `pantry` | owns the shopping list and the stock; the food names and products come from the new app "Produkte" (decision 9). cook **reads** the stock ("da / fehlt" per ingredient, "what can I cook"), **delivers** missing ingredients onto the list with a source ("für Linsen-Dal"), and after cooking may **report** what was used. Through connect (CONTRACT-03) with pantry's scopes `list.add`, `stock.read`, `stock.use`. Without pantry, cook works: no "da/fehlt", the button "auf die Einkaufsliste" is hidden. |
| `life` | reads meals from `health` (the meal log is health's); from cook at most "new recipes added". life owns no cook data. |
| `calendar` | cook may deliver the planned meals as dates into calendar's door (later, a choice in the settings). |
| `Produkte` (new app, 2026-12-13) | owns `foods` (generic: "Zwiebel") and `products` (a pack with barcode). cook's `food_id` points to `foods.id`, never to a product; cook's text stays as the fallback. Through connect with `catalog.read` (search, batch by ids up to 200, nutrition per 100 g, grams per piece/EL/TL and per ml) and `catalog.add` (a new food, marked "neu"); later `prices.read` (median price per food) for price per serving. cook computes nutrition and price per serving itself and keeps no copy of them; Produkte keeps nothing about recipes. Its plan: the products folder's `docs/PLAN.md`. |
| `health` | **owns the meal log** (the owner's decision of 2026-12-13). When a person presses "Gegessen" in cook, cook writes that entry (day, meal, recipe name, servings) to health through health's door; cook keeps no log of its own. Without health connected the button is hidden. |
| `pages` | public recipe pages only if the owner ever wants sharing outside the household (not planned). |

## Main screens (mockups `docs/mockup-*.png`, sources in `docs/mockup/`)

1. **Rezepte** (home). Search on top, filter chips (Lieblinge, Alles da, Unter 30 Min, the household's categories), a grid of recipe cards: photo, name, time, category, stars, and the pantry state ("Alles da" / "2 fehlen"). Wide: the grid fills the screen; phone: two columns. "+" opens *Neues Rezept* (by hand or from a link).
2. **Rezept**. Photo, time, rating, "9× gekocht", servings with − / + (scales every quantity, works without script as `?portionen=6`), "Jetzt kochen", "In die Woche". Ingredients with "da" or "fehlt" from pantry and one button "2 fehlende auf die Einkaufsliste". Steps numbered, with timer chips where the text names a time ("20 Min"). Notes of the household. Wide: ingredients beside the steps.
3. **Kochen** (no mockup yet, phone first). One step at a time in large type, swipe or tap to the next, the ingredients of this step under it, a timer from the chip, the screen stays on. "Gegessen" sends the meal to health's log (see Neighbours) and marks the recipe cooked (date, history, pantry report if wanted).
4. **Woche**. Seven days, each with its meals (Mittag / Abend, any recipe or a free line like "Reste"), today marked, "+ Essen" per day. On top: "Für diese Woche fehlen 7 Zutaten" with one button to pantry. Below: "Vorschlag für die leeren Tage" (AI, later slice). Wide: seven columns; phone: one row per day.
5. **Neues Rezept / Von Webseite** (a wizard, base template): step 1 a link or the text; step 2 the review (name, servings, ingredients split into amount, unit, food, steps, photo) with every field editable; step 3 saved.
6. ~~Gekocht~~ (dropped: the meal log is health's). cook shows only "zuletzt gekocht" and the count on a recipe.
7. **Settings** (base frame): categories, the pantry and calendar connections, the AI key, the Mealie import (once).

## Data (plain SQL, PostgreSQL, one household per installation, all rows shared)

| Table | Columns (short) |
|---|---|
| `recipes` | id, name, description, owner (null = household, else the person: private recipe), servings, prep_min, cook_min, total_min, source_url, rating (household, 0–5), favourite, last_cooked_on, times_cooked, image_file_id (base files), created_by/at, updated_at, version |
| `recipe_ingredients` | recipe_id, position, amount (decimal, null), unit, food (text), food_id (null, the Produkte catalogue), note, section ("Für die Soße"), original_text |
| `recipe_steps` | recipe_id, position, text, section |
| `categories`, `recipe_categories` | the household's own categories (Hauptgericht, Suppe, Backen, ...) |
| `recipe_notes` | recipe_id, text, by, at (household notes and Mealie's comments) |
| (no log) | no `cooked` table: the meal log is health's. `recipes` keeps only `last_cooked_on` and `times_cooked`, updated when "Gegessen" is pressed. |
| `plan_entries` | id, day, meal (breakfast/lunch/dinner/other), recipe_id or free text, servings, cooked_on (the day it is cooked; meal prep: one cooking covers several days), by, version |
| `tastes` | person, food or tag, like/dislike/avoid (likes and dislikes per person) |
| `imports` | one row per import (source mealie/url/text, at, count), for the history and so a Mealie import runs once |

Quantities are kept parsed (amount, unit, food) **and** the original line, so scaling and pantry work and nothing typed is lost. `food_id` links a food to the Produkte catalogue once it is connected; until then `food` is plain text.

## Taking over from Mealie (how the data moves)

One time, through the base's wizard: the owner makes a backup in Mealie (its own "Backups" page, a zip with the database as JSON and the images), uploads it in cook's settings, sees the 8 recipes with their images, ratings, comments and "last cooked" in a review, ticks what to keep, and cook writes them in one transaction. No key, no network door to Mealie. The meal plan of 2025 and the empty shopping list are not taken. Afterwards Mealie runs on unchanged until the owner has looked at his recipes in cook; then he decides to switch it off (a change of the stack, his yes; the docker app does it).

## Base parts it uses (catalogue `base/docs/MAP.md`, `GUIDE-CONTENTS.md`)

- Page templates (decision 412): **list** (Rezepte; as a grid of `Card`s with `Badge`, chips, search form, `EmptyState`), **detail** (Rezept: `Card`, facts, `Attachments`), **form** dialog pages (edit, delete, `Confirm`), **wizard** (`FlowSteps`, import from link, text and Mealie), **timeline** (`DayList`, `PeriodStepper` for Woche; `wstrip` for the phone week strip), **settings** (`SettingsAreas`, `AppearanceCard`, `AiCard`), **overview** later (`NumberStrip`, `Chart` for "cooked per week").
- **Files** (FILE-01 to FILE-06): the recipe photo with thumbnails made by the base; `Share: false`.
- `ActionBar` pill, `Tabs`, `Capsule`, `Badge` with kinds, `Hint`, `Deferred` (the pantry state arrives late and never slows the page).
- **Connect** (CONTRACT-03), asking half: to pantry; asking half to health (its door for the meal log). `HubMessages` for a push ("Heute: Linsen-Dal, Ingwer fehlt") later.
- **AI through the hub** (`HubAi`, AI-01): import fallback, ingredient parsing, week proposals. **Tool door** with freed tools and undo (TOOL-01 to TOOL-06): "add a recipe", "plan Thursday".
- `Widget` for the desk (SHELL-04): "Heute gibt es …".
- Installed by JulOS (`install.json`, shared PostgreSQL), `Pwa` installable.

## What base or JulOS lacks (C-14: built directly in base on its own branch, checked by the base chief, used through a base dev tag)

1. **Reading a web page the person names** (for the link import). Base has an SSRF guard only for push endpoints (`PushEndpoint`). Needed: a guarded outbound GET (only https/http on public addresses, no private or local ranges after DNS, size cap about 2 MB, 10 s, no cookies) that returns the page's `application/ld+json`. Security-relevant: built in base with its tests and a light review.
2. **Cooking view script**: keep the screen on (the browser's Wake Lock API) and a timer that survives a locked phone (a notification when done). The timer and wake lock as a small base part; the step view itself stays in cook.
3. **Photos to the AI** (a photo of a cookbook page): the JulOS gateway's Codex bridge takes no images; needs an image-capable provider in the gateway (JulOS chief). Not in 1.0.
4. **health's door for meals**: the health plan must name the call ("a meal eaten: day, meal, name, servings"); cook asks through connect.
5. **pantry's calls for cook** (sent to the pantry chief 2026-12-13): `state(foods[])` in batches up to ~200, `add(items[] with amount, unit, source_ref, label, needed_by)` with merging, `withdraw(source_ref)` for not-yet-ticked items when the plan changes, `report_used(items[], source_ref)` as a proposal. Foods by Produkte `food_id` or text.

## Slices of building (after the owner's yes; Sonnet builds, Opus checks)

Each slice is small, ends checked at 375 px and wide, light and dark (C-10), and goes to `dev`.

1. **App from base**: `new-app.sh`, name "Kochbuch", places Rezepte / Woche, settings frame, install.json. Empty state.
2. **Recipes by hand**: list as card grid with search and chips, detail, new/edit/delete, categories, photo (files), rating and favourite. Ingredient lines parsed by a small own parser ("200 g Reis", "1 Zwiebel", "2 EL Öl"), the original kept.
3. **Mealie import** (wizard from the backup zip), then the owner checks his 8 recipes.
4. **Cooking view**: servings scaling, the step view with timers and wake lock, "Gegessen" updates the recipe's count and (once health's door exists) writes the meal to health.
5. **Link import**: the guarded fetch (in base, light review), schema.org `Recipe` from JSON-LD, review step; the AI as fallback when the page has none.
6. **Woche**: plan entries, the week page, "In die Woche" from a recipe.
7. **pantry link**: connect, "da / fehlt" per ingredient (deferred), "fehlende auf die Einkaufsliste" from a recipe and from the week, report after cooking (if chosen).
8. **Doors and extras**: tool door tools, desk widget, AI week proposal, calendar delivery.

## The owner's decisions (2026-12-13, three forms in this chat)

Features of other apps: `docs/FEATURES.md`. His answers, with his words where he added some:

1. **Mealie:** take the 8 recipes over, then switch Mealie off. Export of all recipes as a file. Chefkoch and other sites come in through the link import (their pages carry recipe data).
2. **Getting recipes in:** link, pasted text (AI splits it), **photo of a cookbook page** (AI; needs an image-capable provider in the JulOS gateway). No video import.
3. **Ordering:** categories, favourites and stars; search by ingredients on hand (with pantry); collections ("Kochbücher"); bulk edit.
4. **In the recipe:** scale servings, print as a recipe card, AI substitutes, **nutrition and price per serving** (values from the shared product catalogue, see 9).
5. **Cooking:** one step at a time, screen stays on, timers from the text; read steps aloud; voice commands (later slice).
6. **Week:** plan by day and meal; AI proposals for empty days. The rhythm: **meal prep**: two dishes cover Monday to Friday lunch, one dish the weekend; the plan puts one cooked dish over several days and counts portions.
7. **Healthier with AI:** likes and dislikes per person (proposals and recipes respect them); a "healthier version" button (the person decides whether to keep it); goals from `health`; "Worauf habe ich Lust?" (a sentence, the AI searches own recipes or proposes new ones).
8. **pantry:** missing items onto the list (recipe and whole week), "da / fehlt" per ingredient, stock deducted after cooking. His note: pantry is run by people, often corrected and not always booked exactly; so "da / fehlt" is a hint, never a block, and the deduction is a proposal that is easy to correct.
9. **Product catalogue:** one shared catalogue of foods and products (barcode, nutrition, sub-ingredients, photo read by AI) used by cook, pantry, receipts, health and life, **in a new app of its own, "Produkte"**. cook reads foods and nutrition from it and adds new foods through its door; cook keeps only the link (`food_id`) and its own text when the app is absent. This changes pantry's plan (pantry no longer owns the food names): to be agreed with the pantry, receipts and health chiefs through the coordinator.
10. **Sharing:** one household collection, **plus private recipes per person**; a read-only link for guests (a door without an account, SEC-07); public recipe pages through `pages`.
11. **Family:** the JulOS assistant may add recipes, plan the week and put missing items on the list (tool door, with undo); a desk widget "Heute gibt es …" and a push the day before ("Morgen Linsen-Dal, Ingwer fehlt", "Auftauen"); the week in `calendar`; quests in `life`. The meal log stays in `health` ("Gegessen" writes there, decided 2026-12-13).

Left out (not chosen or belongs elsewhere): video import; expense splitting (`finance`); shop-location lists, aisle order, barcode stock (`pantry`); watch and Alexa apps.

**Order:** 1.0 stays slices 1 to 7 (recipes, Mealie, cooking, link and text import, week with meal prep, pantry). Then, each its own slice: likes and dislikes, AI proposals and "healthier", the Produkte link with nutrition and price, photo import, collections, print, guest link and public pages, read aloud and voice, calendar, widget and push, life.

Building starts after his yes to this plan (asked next).
