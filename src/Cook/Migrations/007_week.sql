-- The week plan. It belongs to the household: every person of the app sees it. One row is one cooking; with days > 1 it feeds several days from its first day on (meal prep).
create table meals (
  cooking_id uuid primary key,
  day        date not null,
  days       int not null default 1 check (days between 1 and 7),
  slot       text not null check (slot in ('breakfast', 'lunch', 'dinner', 'other')),
  -- a recipe, or a free line ("leftovers"); exactly one of the two. A recipe that goes for good takes its meals with it.
  recipe_id  uuid references recipes (id) on delete cascade,
  line       text not null default '',
  servings   int not null check (servings between 1 and 1000),
  created_by uuid references users (id) on delete set null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now(),
  version    bigint not null default 1,
  -- the bin (decision 484): taken off the week, 30 days
  deleted_at timestamptz,
  check ((recipe_id is null) <> (line = ''))
);
create index meals_day_idx on meals (day) where deleted_at is null;
create index meals_recipe_idx on meals (recipe_id) where recipe_id is not null;
create index meals_bin_idx on meals (deleted_at) where deleted_at is not null;
