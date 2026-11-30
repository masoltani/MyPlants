-- ============================================================================================
-- ANNULATION de supabase/proposals/ajouter_is_outdoor.sql : retire la colonne plants.is_outdoor.
--
-- Donnée perdue : le choix intérieur/extérieur des plantes. Pour le consulter avant (lecture seule) :
--   select id, name, is_outdoor from public.plants where is_outdoor is not null;
-- L'application reconnaît l'absence de la colonne et continue à fonctionner sans elle.
-- ============================================================================================

begin;

alter table public.plants
    drop column if exists is_outdoor;

commit;
