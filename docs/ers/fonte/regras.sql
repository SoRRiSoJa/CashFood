select t.relname, c.contype, coalesce(a.attname, '-'), case when c.contype = 'f' then f.relname else '-' end, regexp_replace(pg_get_constraintdef(c.oid), '\s+', ' ', 'g')
  from pg_constraint c join pg_class t on t.oid = c.conrelid join pg_namespace n on n.oid = t.relnamespace
  left join pg_class f on f.oid = c.confrelid left join lateral unnest(c.conkey) k(num) on true left join pg_attribute a on a.attrelid = t.oid and a.attnum = k.num
 where n.nspname = 'public' and c.contype in ('p', 'f', 'c', 'u') order by 1, 2, c.conname, k.num;
