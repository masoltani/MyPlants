-- ============================================================================================
-- Requêtes de LECTURE SEULE (aucune modification) pour exporter ce qui manque encore au dépôt :
-- politiques RLS, triggers, fonctions, index, contraintes et droits.
--
-- Comment : SQL Editor de Supabase (projet réel), exécuter chaque requête séparément et enregistrer
-- le résultat (bouton « Export » -> CSV, ou copier-coller) dans supabase/reference/.
-- Aucun secret n'y figure ; relire quand même avant de committer (dépôt public).
-- ============================================================================================

-- 1. La sécurité par ligne est-elle activée sur chaque table ?
select c.relname as table, c.relrowsecurity as rls_active, c.relforcerowsecurity as rls_forcee
from pg_class c
where c.relnamespace = 'public'::regnamespace and c.relkind = 'r'
order by c.relname;

-- 2. Politiques RLS
select tablename, policyname, permissive, roles, cmd, qual as using_clause, with_check
from pg_policies
where schemaname = 'public'
order by tablename, policyname;

-- 3. Fonctions du schéma public (keep_alive, contrôle « compte approuvé », création du profil...)
select p.proname as fonction, pg_get_functiondef(p.oid) as definition
from pg_proc p
where p.pronamespace = 'public'::regnamespace
order by p.proname;

-- 4. Triggers sur les tables de l'application ET sur auth.users (création du profil à l'inscription)
select t.tgrelid::regclass as table, t.tgname as trigger, pg_get_triggerdef(t.oid) as definition
from pg_trigger t
where not t.tgisinternal
  and t.tgrelid in ('public.plants'::regclass, 'public.waterings'::regclass,
                    'public.profiles'::regclass, 'auth.users'::regclass)
order by 1, 2;

-- 5. Index (dont l'index unique plants (id, user_id) qu'exige la clé étrangère composite des arrosages)
select tablename, indexname, indexdef
from pg_indexes
where schemaname = 'public'
order by tablename, indexname;

-- 6. Contraintes (clés étrangères exactes, vérifications, unicité)
select conrelid::regclass as table, conname as contrainte, pg_get_constraintdef(oid) as definition
from pg_constraint
where connamespace = 'public'::regnamespace
order by 1, 2;

-- 7. Droits accordés aux rôles de l'API
select table_name, grantee, privilege_type
from information_schema.role_table_grants
where table_schema = 'public' and grantee in ('anon', 'authenticated')
order by table_name, grantee, privilege_type;
