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
  select r.id, p, 'Step ' || p from r, generate_series(0, 2) p)
select 1;
