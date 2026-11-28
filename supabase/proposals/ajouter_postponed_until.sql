-- ============================================================================================
-- PROPOSITION (NON APPLIQUÉE) - E3 « Reporter un arrosage » : colonne plants.postponed_until
--
-- Facultatif : sans cette colonne, l'application fonctionne quand même (le report reste sur l'appareil
-- où il a été fait). Avec elle, le report se synchronise entre appareils.
--
-- Réversible : ajout seul (aucune donnée existante touchée), annulation dans
-- supabase/proposals/annuler_ajouter_postponed_until.sql. Aucune policy ni droit à modifier :
-- les droits de « authenticated » sur plants (INSERT / SELECT / UPDATE) couvrent la nouvelle colonne.
-- ============================================================================================

begin;

alter table public.plants
    add column if not exists postponed_until timestamptz;

comment on column public.plants.postponed_until is
    'E3 : l''arrosage est reporté jusqu''à cette date (minuit local). Efface par l''application à l''arrosage suivant.';

commit;

-- Vérification (lecture seule) :
--   select column_name, data_type from information_schema.columns
--   where table_schema = 'public' and table_name = 'plants' and column_name = 'postponed_until';
