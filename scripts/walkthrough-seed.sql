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
-- the stock: food and other things in every state (ok, low, empty, running out, frozen), several units, a long name, lots that are opened; some low ones are on no list
insert into things (id, name, edible, aisle_id)
select ('00000000-0000-7000-8000-0000000006' || lpad(t.n::text, 2, '0'))::uuid, t.name, t.edible, (select id from aisles where name = t.aisle)
from (values (1, 'Eggs', true, 'Kühlregal'), (2, 'Coffee', true, null), (3, 'Yoghurt', true, 'Kühlregal'), (4, 'Peas', true, 'Tiefkühl'),
             (5, 'Refill pouches of the dishwashing liquid with a name that goes on for longer than a phone is wide', false, 'Haushalt & Putzmittel'), (6, 'Soap', false, 'Drogerie')) as t(n, name, edible, aisle);
update things set tracked = true where id in (select id from things where id::text like '00000000-0000-7000-8000-0000000006%')
  or id in (select id from things where name in ('Milk', 'Batteries', 'Red lentils', 'Washing powder for the delicate things that shrink when they are looked at'));
update things t set min_quantity = m.min, min_unit = m.unit from (values ('Eggs', 6, ''), ('Coffee', 1, 'Pck'), ('Milk', 2, 'l'), ('Red lentils', 500, 'g'), ('Soap', 2, '')) as m(name, min, unit) where t.name = m.name;
update things set place_id = (select id from places where name = 'Vorratsschrank') where name = 'Coffee';
insert into stock_lots (id, thing_id, place_id, quantity, unit, best_before, opened_on, frozen_on)
select ('00000000-0000-7000-8000-0000000007' || lpad(l.n::text, 2, '0'))::uuid, (select id from things where name = l.name), (select id from places where name = l.place),
       l.quantity, l.unit, current_date + l.due, case when l.opened then current_date end, case when l.frozen then current_date - 20 end
from (values (1, 'Eggs', 'Kühlschrank', 2, '', 13, false, false), (2, 'Milk', 'Kühlschrank', 2, 'l', 4, true, false), (3, 'Milk', 'Keller', 1, 'Pck', 60, false, false),
             (4, 'Yoghurt', 'Kühlschrank', 4, '', 1, false, false), (5, 'Peas', 'Gefrierschrank', 450, 'g', null, false, true), (6, 'Red lentils', 'Vorratsschrank', 800, 'g', 400, false, false),
             (7, 'Batteries', null, 8, '', null, false, false), (8, 'Washing powder for the delicate things that shrink when they are looked at', 'Abstellraum', 1, '', null, true, false)) as l(n, name, place, quantity, unit, due, opened, frozen);
insert into stock_lots (id, thing_id, place_id, quantity, unit)
select '00000000-0000-7000-8000-000000000720', id, (select id from places where name = 'Bad'), 3, 'Pck' from things where id = '00000000-0000-7000-8000-000000000605';
-- a finished shopping run whose things are still offered to the stock
insert into shopping_entries (id, list_id, thing_id, amount, run_id, deleted_at, ticked_at, ticked_by, added_by)
select ('00000000-0000-7000-8000-0000000008' || lpad(t.n::text, 2, '0'))::uuid, (select id from shopping_lists where position = 1), (select id from things where name = t.name),
       t.amount, '00000000-0000-7000-8000-000000000501', now(), now(), u.id, u.id
from (values (1, 'Milk', '2 l'), (2, 'Soap', ''), (3, 'Washing powder for the delicate things that shrink when they are looked at', '1 Pck')) as t(n, name, amount),
     (select id from users order by created_at limit 1) as u;
-- the week: one cooking over several days, a free line, breakfast once, another person's private dish is not part of the walk (one account)
insert into meals (cooking_id, day, days, slot, recipe_id, line, servings)
select ('00000000-0000-7000-8000-0000000009' || lpad(m.n::text, 2, '0'))::uuid, date_trunc('week', current_date)::date + m.day, m.days, m.slot,
       case when m.recipe > 0 then ('00000000-0000-7000-8000-0000000000' || lpad(m.recipe::text, 2, '0'))::uuid end, m.line, m.servings
from (values (1, 0, 5, 'lunch', 1, '', 5), (2, 0, 1, 'dinner', 0, 'Bread and salad', 2), (3, 1, 1, 'dinner', 3, '', 4), (4, 5, 2, 'dinner', 2, '', 4),
             (5, 6, 1, 'breakfast', 4, '', 2), (6, 3, 1, 'dinner', 5, '', 2), (7, 5, 1, 'lunch', 0, 'Leftovers', 2)) as m(n, day, days, slot, recipe, line, servings);
