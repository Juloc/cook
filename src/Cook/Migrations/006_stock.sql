-- The household's stock: where things lie, how many there are and when they run out. Like the lists it belongs to the household: every person of the app sees it.

-- the places of the house, in the order the pages show them; a lot or a thing without one is no row here (so removing a place keeps its lots)
create table places (
  id         uuid primary key,
  name       text not null,
  position   int not null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);
create unique index places_name_idx on places (lower(name));

insert into places (id, name, position)
select gen_random_uuid(), name, ord from unnest(array['Kühlschrank', 'Gefrierschrank', 'Vorratsschrank', 'Keller', 'Bad', 'Abstellraum']) with ordinality as t(name, ord);

-- the thing's side of the stock: its usual place, the least quantity with its unit, and whether it is in the stock at all
alter table things
  add column place_id uuid references places (id) on delete set null,
  add column min_quantity numeric check (min_quantity > 0),
  add column min_unit text not null default '',
  add column tracked boolean not null default false,
  -- set when the thing was deleted from the stock, for the undo
  add column stock_deleted_at timestamptz;
create index things_tracked_idx on things (lower(name)) where tracked;

-- one lot is what was put somewhere at once; the stock of a thing is the sum of its lots of one unit (different units are never added)
create table stock_lots (
  id          uuid primary key,
  thing_id    uuid not null references things (id) on delete cascade,
  place_id    uuid references places (id) on delete set null,
  quantity    numeric not null check (quantity >= 0),
  unit        text not null default '',
  best_before date,
  opened_on   date,
  frozen_on   date,
  added_by    uuid references users (id) on delete set null,
  version     bigint not null default 1,
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now(),
  -- the bin (decision 484): used up or thrown away lots stay 30 days
  deleted_at  timestamptz
);
create index stock_lots_thing_idx on stock_lots (thing_id) where deleted_at is null;
create index stock_lots_place_idx on stock_lots (place_id) where deleted_at is null;
create index stock_lots_bin_idx on stock_lots (deleted_at) where deleted_at is not null;

create function stock_lot_changed() returns trigger language plpgsql as $$
begin
  new.version := old.version + 1;
  new.updated_at := now();
  return new;
end $$;
create trigger stock_lots_version before update on stock_lots for each row execute function stock_lot_changed();

-- set when what was bought went into the stock, so it is offered and taken only once
alter table shopping_entries add column stocked_at timestamptz;
