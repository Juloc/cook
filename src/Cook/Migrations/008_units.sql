-- Weight (mg, g, kg; counted in g) and volume (ml, cl, dl, l; counted in ml) convert, without case; every other unit counts only with itself.
-- The same table stands in Quantity (C#); a test holds both equal.
create function unit_base(unit text) returns text language sql immutable parallel safe as $$
  select case when lower(unit) in ('mg', 'g', 'kg') then 'g' when lower(unit) in ('ml', 'cl', 'dl', 'l') then 'ml' else lower(unit) end
$$;

create function unit_factor(unit text) returns numeric language sql immutable parallel safe as $$
  select case lower(unit) when 'mg' then 0.001 when 'kg' then 1000 when 'cl' then 10 when 'dl' then 100 when 'l' then 1000 else 1 end
$$;
