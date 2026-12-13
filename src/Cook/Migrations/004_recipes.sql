-- The household's recipes (slice 1). The example table sk_items of the start app goes: nothing of it is kept.
drop table if exists sk_items;
create table recipes (
  id             uuid primary key,
  name           text not null,
  description    text not null default '',
  servings       int not null default 4,
  prep_min       int not null default 0,
  cook_min       int not null default 0,
  total_min      int not null default 0,
  source_url     text not null default '',
  rating         int not null default 0 check (rating between 0 and 5),
  favourite      boolean not null default false,
  -- null = the household's recipe, every person sees it; else the person whose private recipe it is (AUTH-12: it goes with the person)
  owner          uuid references users (id) on delete cascade,
  image_file_id  uuid,
  last_cooked_on date,
  times_cooked   int not null default 0,
  created_by     uuid references users (id) on delete set null,
  created_at     timestamptz not null default now(),
  updated_at     timestamptz not null default now(),
  version        int not null default 1,
  -- the bin (decision 484): deleting moves a recipe here for 30 days
  deleted_at     timestamptz
);
-- the list reads by name and id, by cursor
create index recipes_name_idx on recipes (name, id) where deleted_at is null;
create index recipes_owner_idx on recipes (owner) where owner is not null;
create index recipes_bin_idx on recipes (deleted_at) where deleted_at is not null;

-- quantities are kept parsed (amount, unit, food) and the line as typed (original_text)
create table recipe_ingredients (
  recipe_id     uuid not null references recipes (id) on delete cascade,
  position      int not null,
  amount        numeric,
  unit          text not null default '',
  food          text not null,
  note          text not null default '',
  original_text text not null,
  primary key (recipe_id, position)
);

create table recipe_steps (
  recipe_id uuid not null references recipes (id) on delete cascade,
  position  int not null,
  text      text not null,
  primary key (recipe_id, position)
);
