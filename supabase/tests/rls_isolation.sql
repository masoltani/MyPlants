-- ============================================================================================
-- Test d'isolation des données (RLS) : un utilisateur ne voit ni ne modifie les données d'un autre,
-- et un compte non approuvé ne peut rien écrire.
--
-- NON EXÉCUTÉ À LA RÉDACTION (aucun serveur PostgreSQL disponible).
--
-- Le projet n'a pas de base de test (voir supabase/README.md, « Règles du projet ») : ce script est donc
-- conçu pour pouvoir tourner sur la base RÉELLE sans la modifier :
--   1. tout s'exécute dans une transaction, annulée à la fin (ROLLBACK) : rien n'est conservé ;
--   2. il ne crée et ne touche QUE ses propres lignes (identifiants aaaaaaaa-..., bbbbbbbb-..., cccccccc-...,
--      adresses « @test.invalid ») : jamais un vrai compte, une vraie plante ni un vrai profil.
--      Même si une faille existait, les « attaques » du test ne pourraient atteindre que ces lignes.
--
-- Précautions : le lancer EN ENTIER, d'un seul coup (SQL Editor de Supabase, rôle postgres). Ne jamais en exécuter
-- une partie seulement. Après coup, vérifier que rien ne reste :
--     select count(*) from auth.users where email like '%@test.invalid';     -- doit renvoyer 0
-- Si ce n'est pas 0, voir « Annuler » dans supabase/README.md.
-- Alternative gratuite sans toucher à la vraie base : `supabase start` (CLI + Docker, sur votre ordinateur),
-- puis psql sur l'adresse « DB URL » affichée par `supabase status`.
--
-- Le test s'arrête avec un message « FAILLE : ... » à la première vérification qui échoue, et affiche
-- « OK » à la fin sinon.
--
-- Les tables sont celles du schéma réel (supabase/reference/schema_tables_console.sql). Il suppose en plus
-- les politiques et triggers décrits dans supabase/drafts/baseline_reconstituee.sql, NON ENCORE VÉRIFIÉS sur
-- la vraie base (en particulier : une politique RLS qui exige un compte approuvé, un trigger qui crée le profil).
-- Un échec ici peut donc venir d'une hypothèse fausse du brouillon autant que d'une vraie faille : le comprendre
-- avant de conclure (comparer avec les politiques exportées par reference/exporter_le_reste.sql).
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

-- Photographie des profils avant les tentatives de triche : la base de test peut déjà contenir d'autres comptes,
-- les vérifications finales comparent donc avec cet état de départ plutôt qu'avec des nombres fixes.
select set_config('test.profiles_total',    (select count(*) from public.profiles)::text, true);
select set_config('test.profiles_approved', (select count(*) from public.profiles where is_approved)::text, true);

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

    -- (sur la vraie base, le droit DELETE n'est pas accordé : un refus de privilège est aussi un résultat correct)
    begin
        delete from public.plants where id = 'bbbbbbbb-1111-0000-0000-000000000001';
        get diagnostics n = row_count;
        if n <> 0 then raise exception 'FAILLE : A a supprimé la plante de B'; end if;
    exception when insufficient_privilege then
        null; -- attendu aussi
    end;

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

    -- Modifier son propre profil doit être impossible (0 ligne, ou droit refusé une fois les droits durcis).
    begin
        update public.profiles set is_approved = true where id = auth.uid();
        get diagnostics n = row_count;
        if n <> 0 then raise exception 'FAILLE : A a pu modifier son propre profil'; end if;
    exception when insufficient_privilege then
        null; -- attendu aussi
    end;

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

    -- Tentative réelle de contourner la validation manuelle : C essaie de s'approuver lui-même.
    -- Le résultat n'est vérifié qu'après coup, sur l'état final (voir plus bas), quel que soit le mécanisme du refus.
    begin
        update public.profiles set is_approved = true where id = auth.uid();
    exception when insufficient_privilege then
        null;
    end;

    -- Et de modifier le profil d'un autre compte (de test).
    begin
        update public.profiles set is_approved = true where id in ('aaaaaaaa-0000-0000-0000-00000000000a', 'bbbbbbbb-0000-0000-0000-00000000000b');
    exception when insufficient_privilege then
        null;
    end;
end
$$;

reset role;

-- État final côté administrateur : C n'est toujours pas approuvé, et le nombre de comptes approuvés n'a pas changé.
do $$
begin
    if (select is_approved from public.profiles where id = 'cccccccc-0000-0000-0000-00000000000c') then
        raise exception 'FAILLE : un compte non approuvé a pu s''approuver lui-même';
    end if;
    if (select count(*) from public.profiles where is_approved) <> current_setting('test.profiles_approved')::int then
        raise exception 'FAILLE : l''état d''approbation des comptes a été modifié par un utilisateur';
    end if;
end
$$;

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

    -- Les profils (adresses e-mail, état d'approbation) ne doivent pas être lisibles sans compte.
    begin
        select count(*) into n from public.profiles;
        if n <> 0 then raise exception 'FAILLE : un visiteur anonyme voit % profil(s)', n; end if;
    exception when insufficient_privilege then
        null; -- attendu aussi
    end;

    -- Ni modifiables, ni supprimables.
    begin
        update public.profiles set is_approved = true where id in ('aaaaaaaa-0000-0000-0000-00000000000a', 'bbbbbbbb-0000-0000-0000-00000000000b', 'cccccccc-0000-0000-0000-00000000000c');
    exception when insufficient_privilege then
        null;
    end;

    begin
        delete from public.profiles where id in ('aaaaaaaa-0000-0000-0000-00000000000a', 'bbbbbbbb-0000-0000-0000-00000000000b', 'cccccccc-0000-0000-0000-00000000000c');
    exception when insufficient_privilege then
        null;
    end;
end
$$;

reset role;

-- État final : un visiteur anonyme n'a rien pu modifier ni supprimer.
do $$
begin
    if (select count(*) from public.profiles) <> current_setting('test.profiles_total')::int then
        raise exception 'FAILLE : un visiteur anonyme a supprimé des profils';
    end if;
    if (select count(*) from public.profiles where is_approved) <> current_setting('test.profiles_approved')::int then
        raise exception 'FAILLE : un visiteur anonyme a modifié l''approbation de comptes';
    end if;
end
$$;

do $$ begin raise notice 'OK : isolation des données vérifiée'; end $$;

rollback;
