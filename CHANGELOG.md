# Changelog

Versions follow SemVer. The version stands in `Directory.Build.props`.

## Unreleased

Version 0.1.0-dev.1.

- Units: mg, g and kg convert into each other, and ml, cl, dl and l; 1 kg at home covers 500 g in a recipe, in the week, in "low in stock" and when using up.
- Week: a page "Woche" with lunch and dinner for each day (breakfast and other when used), a free line or a recipe, one cooking for several days, move and take off with Undo, "Into the week" from a recipe.
- "Missing onto the list": the ingredients of the shown week from today on, summed, less what the stock has, ticked in one dialog; doing it again adds nothing.
- AI tools for the week: read the week, what is missing, plan, move and take off a meal.
- Installable: the release publishes an image, a stack file and a store description; the app has its own icon.
- Stock table on a phone: a row shows quantity, place and state; minimum and date on a wide screen.
- Stock: a page "Vorrat" (table with search, place and state filters; cards by place), a page per thing with its lots, add, use up, throw away, edit and delete with Undo; places in the settings.
- "Low in stock" on top of the shopping list; "Shopping done" offers what was bought for the stock; a recipe says which ingredients are at home.
- AI tools for the stock: read the stock, what runs out, what is low, the places; put in, use, remove a lot, set a minimum, manage places.
- Shopping list: a page "Liste" to write things down (one line, or several at once), aisles, the cart, "Shopping done" with Undo, several lists, live updates between phones; "ingredients to the list" from a recipe; settings for aisles and lists; AI tools for the list.
- The app is called Household (Haushalt): one app for recipes, the shopping list, the stock and, later, the week plan.
- Recipes: add, read, change, delete with Undo (bin, 30 days), search by name or ingredient, favourites and time filter, sort by name or time, rating, private recipes; black and white look.
- The example list of the start template is gone.
- Base 2.0.1-dev.68.

## 0.1.0

- Made from base 2.0.1-dev.9 with `new-app.sh`.
