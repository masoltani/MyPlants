-- ============================================================================================
-- Test d'isolation des données (RLS) : un utilisateur ne voit ni ne modifie les données d'un autre,
-- et un compte non approuvé ne peut rien écrire.
--
-- NON EXÉCUTÉ À LA RÉDACTION (aucun serveur PostgreSQL disponible) : à lancer une première fois sur une
-- base de TEST, avant de s'y fier.
--
-- Comment : copier ce fichier dans le SQL Editor de Supabase (il s'exécute avec le rôle postgres),
-- ou, en local : `supabase start`, puis psql sur l'adresse « DB URL » affichée par `supabase status`
-- (psql "<DB URL>" -f supabase/tests/rls_isolation.sql).
-- Tout est annulé à la fin (ROLLBACK) : rien n'est conservé. Le test s'arrête avec un message
-- « FAILLE : ... » à la première vérification qui échoue, et affiche « OK » à la fin sinon.
--
-- Il suppose les tables, triggers et politiques décrits dans supabase/drafts/baseline_reconstituee.sql
-- (en particulier : une politique RLS qui exige un compte approuvé, un trigger qui crée le profil).
-- Si la vraie base diffère, c'est ce test qu'il faut adapter en le relisant avec soin, pas
-- la sécurité qu'il faut affaiblir.
-- ============================================================================================

begin;

-- Trois comptes de test : A et B approuvés, C en attente de validation.
insert into auth.users (id, aud, role, email) values
    ('aaaaaaaa-0000-0000-0000-00000000000a', 'authenticated', 'authenticated', 'a@test.invalid'),
    ('bbbbbbbb-0000-0000-0000-00000000000b', 'authenticated', 'authenticated', 'b@test.invalid'),
    ('cccccccc-0000-0000-0000-00000000000c', 'authenticated', 'authenticated', 'c@test.invalid');

-- Si le trigger d'inscription n'a pas créé les profils, on les crée.
insert into public.profiles (id) values
    ('aaaaaaaa-0000-0000-0000-00000000000a'),
    ('bbbbbbbb-0000-0000-0000-00000000000b'),
    ('cccccccc-0000-0000-0000-00000000000c')
on conflict (id) do nothing;

update public.profiles set is_approved = true
where id in ('aaaaaaaa-0000-0000-0000-00000000000a', 'bbbbbbbb-0000-0000-0000-00000000000b');

update public.profiles set is_approved = false
where id = 'cccccccc-0000-0000-0000-00000000000c';

-- Une plante et un arrosage pour B, créés par l'administrateur.
insert into public.plants (id, user_id, name) values
    ('bbbbbbbb-1111-0000-0000-000000000001', 'bbbbbbbb-0000-0000-0000-00000000000b', 'Plante de B');

insert into public.waterings (id, user_id, plant_id, date) values
    ('bbbbbbbb-2222-0000-0000-000000000001', 'bbbbbbbb-0000-0000-0000-00000000000b',
     'bbbbbbbb-1111-0000-0000-000000000001', now());

-- ------------------------------------------------------------------ A, approuvé, face aux données de B

select set_config('request.jwt.claims',
    json_build_object('sub', 'aaaaaaaa-0000-0000-0000-00000000000a', 'role', 'authenticated')::text, true);
set local role authenticated;

do $$
declare
    n integer;
begin
    select count(*) into n from public.plants;
    if n <> 0 then raise exception 'FAILLE : A voit % plante(s) qui ne sont pas à lui', n; end if;

    select count(*) into n from public.waterings;
    if n <> 0 then raise exception 'FAILLE : A voit % arrosage(s) qui ne sont pas à lui', n; end if;

    select count(*) into n from public.profiles where id <> auth.uid();
    if n <> 0 then raise exception 'FAILLE : A voit le profil d''un autre utilisateur'; end if;

    -- Modifier ou supprimer la plante de B ne doit toucher aucune ligne.
    update public.plants set name = 'piratée' where id = 'bbbbbbbb-1111-0000-0000-000000000001';
    get diagnostics n = row_count;
    if n <> 0 then raise exception 'FAILLE : A a modifié la plante de B'; end if;

    delete from public.plants where id = 'bbbbbbbb-1111-0000-0000-000000000001';
    get diagnostics n = row_count;
    if n <> 0 then raise exception 'FAILLE : A a supprimé la plante de B'; end if;

    -- Se faire passer pour B à l'écriture doit être refusé par la politique RLS (code 42501).
    begin
        insert into public.plants (id, user_id, name)
        values ('aaaaaaaa-1111-0000-0000-000000000001', 'bbbbbbbb-0000-0000-0000-00000000000b', 'intruse');
        raise exception 'FAILLE : A a pu créer une plante au nom de B';
    exception when insufficient_privilege then
        null; -- attendu
    end;

    -- Un arrosage de A rattaché à la plante de B : refusé aussi.
    begin
        insert into public.waterings (id, user_id, plant_id, date)
        values ('aaaaaaaa-2222-0000-0000-000000000001', 'aaaaaaaa-0000-0000-0000-00000000000a',
                'bbbbbbbb-1111-0000-0000-000000000001', now());
        -- Si la base l'accepte, c'est une faille d'isolation (la plante n'est pas à A).
        raise exception 'FAILLE : A a pu arroser la plante de B';
    exception when insufficient_privilege or foreign_key_violation then
        null; -- attendu
    end;

    -- Se faire approuver soi-même doit être impossible.
    update public.profiles set is_approved = true where id = auth.uid();
    get diagnostics n = row_count;
    if n <> 0 then raise exception 'FAILLE : A a pu modifier son propre profil'; end if;

    -- A peut en revanche écrire ses propres données.
    insert into public.plants (id, user_id, name)
    values ('aaaaaaaa-1111-0000-0000-000000000002', auth.uid(), 'Plante de A');
    select count(*) into n from public.plants;
    if n <> 1 then raise exception 'FAILLE : A devrait voir exactement sa plante, il en voit %', n; end if;
end
$$;

reset role;

-- ------------------------------------------------------------------ C, non approuvé

select set_config('request.jwt.claims',
    json_build_object('sub', 'cccccccc-0000-0000-0000-00000000000c', 'role', 'authenticated')::text, true);
set local role authenticated;

do $$
begin
    begin
        insert into public.plants (id, user_id, name)
        values ('cccccccc-1111-0000-0000-000000000001', auth.uid(), 'Plante de C');
        raise exception 'FAILLE : un compte non approuvé a pu écrire';
    exception when insufficient_privilege then
        null; -- attendu
    end;
end
$$;

reset role;

-- ------------------------------------------------------------------ Visiteur sans compte (anon)

set local role anon;

do $$
declare
    n integer;
begin
    begin
        select count(*) into n from public.plants;
        if n <> 0 then raise exception 'FAILLE : un visiteur anonyme voit % plante(s)', n; end if;
    exception when insufficient_privilege then
        null; -- attendu aussi : pas même le droit de lire la table
    end;
end
$$;

reset role;

do $$ begin raise notice 'OK : isolation des données vérifiée'; end $$;

rollback;
