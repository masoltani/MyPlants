-- ============================================================================================
-- ANNULATION de supabase/proposals/ajouter_postponed_until.sql : retire la colonne plants.postponed_until.
--
-- Seule donnée perdue : les reports d'arrosage en cours (3 jours au plus, sans effet sur l'historique).
-- Pour les voir avant de les perdre (lecture seule) :
--   select id, name, postponed_until from public.plants where postponed_until is not null;
-- L'application reconnaît l'absence de la colonne et continue à fonctionner sans elle.
-- ============================================================================================

begin;

alter table public.plants
    drop column if exists postponed_until;

commit;
