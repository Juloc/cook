-- The household's shopping lists. Lists, entries, things and aisles belong to the household: every person of the app sees them (no owner column).

-- the household's own aisles of a shop, in the order the list shows them; a thing without one stands under "other", which is no row (so removing an aisle keeps its things)
create table aisles (
  id         uuid primary key,
  name       text not null,
  position   int not null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);
create unique index aisles_name_idx on aisles (lower(name));

-- the ONE table of everything the household buys, stores or cooks with: a shopping entry and later the stock and ingredients point here
create table things (
  id         uuid primary key,
  name       text not null,
  edible     boolean not null default true,
  aisle_id   uuid references aisles (id) on delete set null,
  unit       text not null default '',
  created_by uuid references users (id) on delete set null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);
create unique index things_name_idx on things (lower(name));
create index things_aisle_idx on things (aisle_id) where aisle_id is not null;

create table shopping_lists (
  id         uuid primary key,
  name       text not null,
  position   int not null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now(),
  -- the bin (decision 484): a deleted list stays 30 days with its entries
  deleted_at timestamptz
);
create unique index shopping_lists_name_idx on shopping_lists (lower(name)) where deleted_at is null;
create index shopping_lists_bin_idx on shopping_lists (deleted_at) where deleted_at is not null;

create table shopping_entries (
  id          uuid primary key,
  list_id     uuid not null references shopping_lists (id) on delete cascade,
  thing_id    uuid not null references things (id),
  amount      text not null default '',
  note        text not null default '',
  -- where the entry comes from: '' written by a person, 'recipe' with the recipe's id (no foreign key: the recipe may go, the entry stays)
  source_kind text not null default '',
  source_id   uuid,
  added_by    uuid references users (id) on delete set null,
  ticked_by   uuid references users (id) on delete set null,
  ticked_at   timestamptz,
  -- grows with every change (trigger below): a tick made on an older version does not undo a newer change
  version     bigint not null default 1,
  -- the version at which the entry was last ticked or unticked (0: never): a tick or untick made on an older version than this is outdated, other changes do not matter
  tick_version bigint not null default 0,
  -- set when "shopping done" cleared the entry from the cart, for its undo
  run_id      uuid,
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now(),
  deleted_at  timestamptz
);
create index shopping_entries_list_idx on shopping_entries (list_id) where deleted_at is null;
create index shopping_entries_thing_idx on shopping_entries (thing_id);
create index shopping_entries_source_idx on shopping_entries (source_id) where source_id is not null;
create index shopping_entries_run_idx on shopping_entries (run_id) where run_id is not null;
create index shopping_entries_bin_idx on shopping_entries (deleted_at) where deleted_at is not null;

create function shopping_entry_changed() returns trigger language plpgsql as $$
begin
  new.version := old.version + 1;
  new.updated_at := now();
  if (old.ticked_at is null) <> (new.ticked_at is null) then
    new.tick_version := new.version;
  end if;
  return new;
end $$;
create trigger shopping_entries_version before update on shopping_entries for each row execute function shopping_entry_changed();

insert into aisles (id, name, position)
select gen_random_uuid(), name, ord from unnest(array[
  'Obst & Gemüse', 'Brot & Backwaren', 'Kühlregal', 'Fleisch & Fisch', 'Tiefkühl', 'Vorratsschrank', 'Gewürze, Essig & Öl', 'Frühstück & Süßes', 'Getränke', 'Drogerie', 'Haushalt & Putzmittel'
]) with ordinality as t(name, ord);

insert into shopping_lists (id, name, position) values (gen_random_uuid(), 'Wocheneinkauf', 1);
