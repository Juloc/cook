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
