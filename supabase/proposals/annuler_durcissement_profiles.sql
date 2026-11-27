-- ============================================================================================
-- ANNULATION de supabase/proposals/durcir_droits_profiles.sql : redonne à « anon » et « authenticated » exactement
-- les droits relevés avant le durcissement (supabase/reference/grants_reels.csv : DELETE, INSERT, REFERENCES,
-- SELECT, TRIGGER, TRUNCATE, UPDATE, soit « all privileges » pour une table).
-- À n'exécuter que si le durcissement a eu un effet indésirable. Ne touche à aucune donnée.
-- ============================================================================================

begin;

grant all on table public.profiles to anon;
grant all on table public.profiles to authenticated;

commit;

-- Si la variante optionnelle « alter default privileges » avait aussi été appliquée, l'annuler ainsi :
--
--   alter default privileges in schema public grant all on tables to anon, authenticated;
--   alter default privileges in schema public grant all on sequences to anon, authenticated;
--   alter default privileges in schema public grant all on functions to anon, authenticated;
