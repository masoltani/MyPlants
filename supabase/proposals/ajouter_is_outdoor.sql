-- ============================================================================================
-- PROPOSITION (NON APPLIQUÉE) - G1 « Intérieur / extérieur » : colonne plants.is_outdoor
--
-- Facultatif : sans cette colonne, l'application fonctionne quand même (le choix reste sur l'appareil).
-- Avec elle, le choix se synchronise entre appareils.
--
-- Réversible : ajout seul, sans valeur par défaut (null = « non précisé », traité comme intérieur) ;
-- aucune donnée existante n'est touchée. Annulation : supabase/proposals/annuler_ajouter_is_outdoor.sql.
-- Aucune policy ni droit à modifier (les droits de « authenticated » sur plants couvrent la nouvelle colonne).
-- ============================================================================================

begin;

alter table public.plants
    add column if not exists is_outdoor boolean;

comment on column public.plants.is_outdoor is
    'G1 : plante d''exterieur. null = non precise (traite comme interieur).';

commit;

-- Vérification (lecture seule) :
--   select column_name, data_type from information_schema.columns
--   where table_schema = 'public' and table_name = 'plants' and column_name = 'is_outdoor';
