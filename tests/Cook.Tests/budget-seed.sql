-- Rows for the page budget test (PageBudgetTests): run once, before the pages are asked, with the id of the test person as $1.
-- Made-up data only (SEC-06). 10 000 household recipes, each with three ingredients and three steps. ONE statement (the script runs as a prepared command).
with r as (
  insert into recipes (id, name, description, servings, prep_min, cook_min, total_min, rating, favourite, created_by)
  select gen_random_uuid(), 'Recipe ' || g || ' & more', 'Description ' || g, 4, 10, 20, 30, g % 6, g % 7 = 0, $1 from generate_series(1, 10000) g
  returning id),
i as (
  insert into recipe_ingredients (recipe_id, position, amount, unit, food, original_text)
  select r.id, p, 200, 'g', 'Rice ' || p, '200 g Rice ' || p from r, generate_series(0, 2) p),
s as (
  insert into recipe_steps (recipe_id, position, text)
  select r.id, p, 'Step ' || p from r, generate_series(0, 2) p),
-- 10 000 things on the first shopping list
t as (
  insert into things (id, name, tracked, min_quantity)
  select gen_random_uuid(), 'Thing ' || g, true, case when g % 5 = 0 then 5 end from generate_series(1, 10000) g
  returning id),
-- each of them lies in the stock too, at a place, with a date
l as (
  insert into stock_lots (id, thing_id, place_id, quantity, unit, best_before)
  select gen_random_uuid(), t.id, (select id from places order by position limit 1), 3, '', current_date + 30 from t),
e as (
  insert into shopping_entries (id, list_id, thing_id, amount, added_by)
  select gen_random_uuid(), (select id from shopping_lists order by position limit 1), t.id, '200 g', $1 from t)
select 1;
