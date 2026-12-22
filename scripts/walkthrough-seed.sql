-- Rows for the walkthrough and the pictures of the README (tools/walkthrough.sh): run once in its throwaway database, after the test account exists.
-- Made-up data only (SEC-06). One name long enough to wrap on a phone, a favourite here and there.
insert into recipes (id, name, description, servings, prep_min, cook_min, total_min, rating, favourite, created_by)
select ('00000000-0000-7000-8000-0000000000' || lpad(n::text, 2, '0'))::uuid,
       (array['Lentil dal with rice', 'Roasted vegetables with feta', 'Pumpkin soup', 'Pancakes',
              'A long recipe name that has to wrap on a phone because it says rather more than a name usually does'])[1 + (n - 1) % 5],
       'A short description of the dish.', 4, 10, 10 + n * 3, 20 + n * 3, n % 6, n % 4 = 1, u.id
from generate_series(1, 10) as n, (select id from users order by created_at limit 1) as u;
insert into recipe_ingredients (recipe_id, position, amount, unit, food, note, original_text)
select r.id, i.position, i.amount, i.unit, i.food, i.note, i.line from recipes r, (values
  (0, 200, 'g', 'red lentils', '', '200 g red lentils'),
  (1, 1, '', 'onion', 'finely chopped', '1 onion, finely chopped'),
  (2, 400, 'ml', 'coconut milk', '', '400 ml coconut milk'),
  (3, 2, 'tsp', 'curry powder', '', '2 tsp curry powder'),
  (4, null, '', 'salt', '', 'salt')) as i(position, amount, unit, food, note, line);
insert into recipe_steps (recipe_id, position, text)
select r.id, s.position, s.text from recipes r, (values
  (0, 'Chop the onion and fry it in a little oil until soft.'),
  (1, 'Add the curry powder and stir for a minute.'),
  (2, 'Add the lentils and the coconut milk and simmer for 20 minutes.'),
  (3, 'Season with salt and serve with rice.')) as s(position, text);
-- the shopping list: a long second list name, an aisle for most things, a long thing name, a ticked group, one row that comes from a recipe
insert into shopping_lists (id, name, position)
values ('00000000-0000-7000-8000-000000000201', 'Hardware store and everything else that does not fit into the weekly shop', 2);
insert into things (id, name, aisle_id)
select ('00000000-0000-7000-8000-0000000003' || lpad(t.n::text, 2, '0'))::uuid, t.name, (select id from aisles where name = t.aisle)
from (values (1, 'Milk', 'Kühlregal'), (2, 'Feta', 'Kühlregal'), (3, 'Onions', 'Obst & Gemüse'), (4, 'Bread', 'Brot & Backwaren'),
             (5, 'Washing powder for the delicate things that shrink when they are looked at', 'Haushalt & Putzmittel'), (6, 'Toothpaste', 'Drogerie'),
             (7, 'Batteries', null), (8, 'Red lentils', 'Vorratsschrank')) as t(n, name, aisle);
insert into shopping_entries (id, list_id, thing_id, amount, note, source_kind, source_id, added_by, ticked_at, ticked_by)
select ('00000000-0000-7000-8000-0000000004' || lpad(t.n::text, 2, '0'))::uuid, (select id from shopping_lists where position = 1),
       ('00000000-0000-7000-8000-0000000003' || lpad(t.n::text, 2, '0'))::uuid, t.amount, t.note, t.kind,
       case when t.kind = 'recipe' then '00000000-0000-7000-8000-000000000001'::uuid end, u.id,
       case when t.ticked then now() end, case when t.ticked then u.id end
from (values (1, '3', '', '', false), (2, '200 g', '', '', false), (3, '2', '', '', false), (4, '1', 'the dark one, sliced', '', true),
             (5, '1 Pck', '', '', false), (6, '', '', '', true), (7, '4', '', '', false), (8, '200 g', '', 'recipe', false)) as t(n, amount, note, kind, ticked),
     (select id from users order by created_at limit 1) as u;
