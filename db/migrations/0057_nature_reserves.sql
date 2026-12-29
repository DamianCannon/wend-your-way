-- 0057: Nature reserves on the map (T207, #211): the reserves among the areas, indexed by where they are on
-- their own, as a view of a city holds hundreds of thousands of areas and a few hundred reserves. The import
-- makes this index on every map from now on (db/osm2pgsql/cutthrough.lua); this makes it on a map imported
-- before. None where there's no map data yet.
do $$
begin
  if to_regclass('osm.areas') is not null then
    create index if not exists areas_nature_reserves_idx on osm.areas using gist (geom)
     where tags->>'leisure' = 'nature_reserve';
  end if;
end $$;
