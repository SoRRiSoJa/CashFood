select table_name, column_name, data_type,
       case when data_type = 'numeric' then numeric_precision || ',' || numeric_scale else character_maximum_length::text end, is_nullable
  from information_schema.columns where table_schema = 'public' order by table_name, ordinal_position;
