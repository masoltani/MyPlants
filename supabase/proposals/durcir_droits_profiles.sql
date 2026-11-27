-- ============================================================================================
-- PROPOSITION, NON APPLIQUÉE. À relire, puis à relancer supabase/tests/rls_isolation.sql avant et après.
-- RÉVERSIBLE : l'annulation exacte est dans supabase/proposals/annuler_durcissement_profiles.sql (elle redonne
-- les droits relevés dans supabase/reference/grants_reels.csv). Pas de base de test : c'est la règle du projet.
-- Cette proposition ne modifie que des droits : aucune donnée, aucune politique, aucune table.
--
-- Règle du projet (mainteneur) : ni lecture ni écriture sans compte connecté. Or « anon » a tous les droits sur
-- profiles : même si la RLS les neutralise peut-être, ce n'est pas conforme à la règle au niveau des droits.
--
-- Constat (supabase/reference/grants_reels.csv, requête 7 de exporter_le_reste.sql) :
--   * plants et waterings : seul « authenticated » a INSERT, SELECT et UPDATE ; ni DELETE (l'application ne
--     supprime que logiquement, par deleted_at), ni droit pour « anon ». Restrictif, cohérent avec l'application.
--   * profiles : « anon » ET « authenticated » ont TOUS les droits (DELETE, INSERT, REFERENCES, SELECT,
--     TRIGGER, TRUNCATE, UPDATE). Ce sont les droits par défaut de Supabase pour une table créée dans
--     le schéma public : ils n'ont apparemment pas été retirés, contrairement aux deux autres tables.
--
-- Pourquoi c'est important : seule la sécurité par ligne (RLS) empêche alors un visiteur ou un compte non
-- approuvé de modifier profiles.is_approved, c'est-à-dire de s'approuver lui-même. Si une politique
-- d'écriture trop large existe sur profiles, ou si la RLS y est désactivée, la validation manuelle des
-- comptes est contournable. On ne peut pas le savoir sans les politiques (requêtes 1 et 2 de exporter_le_reste.sql).
-- Même si la RLS est correcte, ces droits excédentaires n'ont aucune utilité : le code client ne fait que LIRE
-- profiles.is_approved (wwwroot/js/supabaseAuth.js) ; la création du profil se fait côté base (trigger).
--
-- Correctif proposé : ne laisser que la lecture à un compte connecté. Un trigger « security definer », le
-- rôle postgres et la clé service_role (console, SQL Editor) n'ont pas besoin de ces droits : ils ne sont pas touchés.
-- ============================================================================================

begin;

revoke all on table public.profiles from anon;
revoke all on table public.profiles from authenticated;

-- Lecture de son propre profil (la politique RLS « lecture du sien » restreint aux lignes de l'utilisateur).
grant select on table public.profiles to authenticated;

commit;

-- Optionnel, à décider à part : empêcher que les FUTURES tables du schéma public reçoivent à nouveau tous les
-- droits par défaut. Chaque nouvelle table devrait alors recevoir ses « grant » explicitement.
--
--   alter default privileges in schema public revoke all on tables from anon, authenticated;
--   alter default privileges in schema public revoke all on sequences from anon, authenticated;
--   alter default privileges in schema public revoke all on functions from anon, authenticated;
--
-- À vérifier juste après application (si l'un de ces points échoue, lancer annuler_durcissement_profiles.sql) :
--   1. se connecter dans l'application avec un compte approuvé (la lecture de is_approved doit fonctionner) ;
--   2. créer un compte : son profil doit se créer (trigger) et le compte rester refusé ;
--   3. l'approuver depuis la console (table profiles), se reconnecter, puis synchroniser.
-- (l'étape 2 crée un vrai compte : utiliser une adresse jetable, supprimable ensuite depuis la console).
