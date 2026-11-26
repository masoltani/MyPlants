-- ============================================================================================
-- BROUILLON reconstitué à partir du code client. NON VÉRIFIÉ.
--
-- À NE PAS APPLIQUER TEL QUEL À LA BASE DE PRODUCTION.
--
-- Ce fichier décrit ce que l'application ATTEND de Supabase (colonnes lues et écrites, appels de
-- fonction, comptes validés à la main). Il ne dit pas ce que la base contient réellement.
-- Il sert à relire le schéma réel en connaissance de cause : le vrai fichier de référence est
-- celui qui sera extrait de la console ou des scripts « lot*.sql » (voir supabase/README.md).
-- Il est volontairement hors de supabase/migrations/ pour que la CLI Supabase ne l'applique jamais.
--
-- Origine de chaque élément :
--   plants        wwwroot/js/supabasePlants.js (COLUMNS, upsert) et Dtos/SupabasePlantDto.cs
--   waterings     wwwroot/js/supabaseWaterings.js (select, toRow)
--   profiles      wwwroot/js/supabaseAuth.js (colonne is_approved lue après la connexion)
--   keep_alive    .github/workflows/keep-alive.yml (POST /rest/v1/rpc/keep_alive, attend HTTP 200)
--   triggers      « updated_at : heure du serveur, posée par le trigger » (SupabasePlantDto.cs)
--
-- Points à confirmer sur la vraie base (marqués « À CONFIRMER » plus bas) :
--   - types de date_planted et last_watered (date ou timestamptz) ;
--   - les politiques RLS exigent-elles que le compte soit approuvé ? (supabaseAuth.js l'affirme :
--     « La base de données l'impose déjà (voir lot10-comptes.sql) ») ;
--   - la création du profil à l'inscription (trigger sur auth.users) ;
--   - les suppressions définitives (delete) : l'application n'en fait aucune, seulement des deleted_at.
-- ============================================================================================

-- ---------------------------------------------------------------------------------- Tables

create table if not exists public.profiles (
    id          uuid primary key references auth.users (id) on delete cascade,
    is_approved boolean not null default false
);

create table if not exists public.plants (
    id                uuid primary key,
    user_id           uuid not null references auth.users (id) on delete cascade,
    name              text,
    species           text,
    date_planted      timestamptz,   -- À CONFIRMER : date ou timestamptz
    last_watered      timestamptz,   -- À CONFIRMER : date ou timestamptz
    is_archived       boolean not null default false,
    watering_interval integer,
    client_updated_at timestamptz,   -- instant de la dernière modification faite par l'utilisateur
    updated_at        timestamptz not null default now(),   -- heure du serveur, posée par le trigger
    deleted_at        timestamptz
);

create table if not exists public.waterings (
    id         uuid primary key,
    user_id    uuid not null references auth.users (id) on delete cascade,
    plant_id   uuid not null references public.plants (id) on delete cascade,
    date       timestamptz not null,
    note       text,
    updated_at timestamptz not null default now(),   -- heure du serveur, posée par le trigger
    deleted_at timestamptz
);

-- La synchronisation lit par pages triées sur (updated_at, id) pour un utilisateur donné.
create index if not exists plants_user_updated_idx    on public.plants    (user_id, updated_at, id);
create index if not exists waterings_user_updated_idx on public.waterings (user_id, updated_at, id);
create index if not exists waterings_plant_idx        on public.waterings (plant_id);

-- ------------------------------------------------------------------ Horodatage côté serveur

create or replace function public.set_updated_at()
returns trigger
language plpgsql
as $$
begin
    new.updated_at := now();
    return new;
end;
$$;

drop trigger if exists plants_set_updated_at on public.plants;
create trigger plants_set_updated_at
    before insert or update on public.plants
    for each row execute function public.set_updated_at();

drop trigger if exists waterings_set_updated_at on public.waterings;
create trigger waterings_set_updated_at
    before insert or update on public.waterings
    for each row execute function public.set_updated_at();

-- ------------------------------------------------------------------------ Comptes à valider

-- À CONFIRMER : création automatique du profil (non approuvé) à l'inscription.
create or replace function public.handle_new_user()
returns trigger
language plpgsql
security definer
set search_path = public
as $$
begin
    insert into public.profiles (id) values (new.id) on conflict (id) do nothing;
    return new;
end;
$$;

drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created
    after insert on auth.users
    for each row execute function public.handle_new_user();

create or replace function public.is_approved()
returns boolean
language sql
stable
security definer
set search_path = public
as $$
    select coalesce((select p.is_approved from public.profiles p where p.id = auth.uid()), false);
$$;

-- ----------------------------------------------------------------------------- Sécurité RLS

alter table public.profiles  enable row level security;
alter table public.plants    enable row level security;
alter table public.waterings enable row level security;

-- Un utilisateur lit son propre profil ; personne ne s'approuve lui-même (aucune politique d'écriture).
drop policy if exists "profiles: lecture du sien" on public.profiles;
create policy "profiles: lecture du sien" on public.profiles
    for select to authenticated
    using (id = (select auth.uid()));

-- À CONFIRMER : la condition is_approved() fait-elle partie des politiques réelles ?
drop policy if exists "plants: ses propres plantes" on public.plants;
create policy "plants: ses propres plantes" on public.plants
    for all to authenticated
    using      (user_id = (select auth.uid()) and public.is_approved())
    with check (user_id = (select auth.uid()) and public.is_approved());

drop policy if exists "waterings: ses propres arrosages" on public.waterings;
create policy "waterings: ses propres arrosages" on public.waterings
    for all to authenticated
    using      (user_id = (select auth.uid()) and public.is_approved())
    with check (user_id = (select auth.uid()) and public.is_approved());

-- --------------------------------------------------------------------------------- keep_alive

-- Appelée tous les 2 jours par .github/workflows/keep-alive.yml avec la clé publique :
-- elle ne lit ni ne modifie aucune donnée. Elle renvoie un entier pour que PostgREST réponde HTTP 200.
create or replace function public.keep_alive()
returns integer
language sql
stable
as $$
    select 1;
$$;

grant execute on function public.keep_alive() to anon, authenticated;
