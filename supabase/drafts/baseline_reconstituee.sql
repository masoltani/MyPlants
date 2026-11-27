-- ============================================================================================
-- BROUILLON. Les TABLES sont alignées sur le schéma réel (supabase/reference/schema_tables_console.sql,
-- fourni par le mainteneur le 2026-11-27). Tout le reste (politiques RLS, triggers, fonctions, index,
-- droits) est encore RECONSTITUÉ à partir du code client et NON VÉRIFIÉ.
--
-- À NE PAS APPLIQUER TEL QUEL À LA BASE DE PRODUCTION.
--
-- Il sert de point de comparaison et de base au test supabase/tests/rls_isolation.sql. Le vrai fichier de
-- référence sera construit une fois exportés les éléments listés dans supabase/reference/exporter_le_reste.sql.
-- Il est volontairement hors de supabase/migrations/ pour que la CLI Supabase ne l'applique jamais.
--
-- Origine de chaque élément :
--   plants        wwwroot/js/supabasePlants.js (COLUMNS, upsert) et Dtos/SupabasePlantDto.cs
--   waterings     wwwroot/js/supabaseWaterings.js (select, toRow)
--   profiles      wwwroot/js/supabaseAuth.js (colonne is_approved lue après la connexion)
--   keep_alive    .github/workflows/keep-alive.yml (POST /rest/v1/rpc/keep_alive, attend HTTP 200)
--   triggers      « updated_at : heure du serveur, posée par le trigger » (SupabasePlantDto.cs)
--
-- Confirmé par le schéma réel : types (date_planted et last_watered sont des timestamptz), colonnes de
-- profiles (email, created_at, approved_at), client_updated_at NOT NULL, clés étrangères sans « on delete cascade »,
-- clé étrangère composite des arrosages vers (plants.id, plants.user_id).
--
-- Confirmé aussi (supabase/reference/grants_reels.csv) : droits de plants et waterings limités à
-- INSERT, SELECT, UPDATE pour « authenticated » (pas de DELETE, rien pour « anon »). En revanche profiles a gardé
-- TOUS les droits pour anon et authenticated : voir supabase/proposals/durcir_droits_profiles.sql.
--
-- Points encore à confirmer (marqués « À CONFIRMER » plus bas) :
--   - les politiques RLS exigent-elles que le compte soit approuvé ? (supabaseAuth.js l'affirme :
--     « La base de données l'impose déjà (voir lot10-comptes.sql) ») ;
--   - la création du profil à l'inscription (trigger sur auth.users), et qui renseigne profiles.email ;
--   - qui renseigne profiles.approved_at (à la main, ou un trigger sur is_approved) ;
--   - le trigger d'horodatage updated_at, et les index.
-- ============================================================================================

-- ---------------------------------------------------------------------------------- Tables

create table if not exists public.profiles (
    id          uuid primary key references auth.users (id),
    email       text,
    is_approved boolean not null default false,
    created_at  timestamptz not null default now(),
    approved_at timestamptz
);

create table if not exists public.plants (
    id                uuid primary key default gen_random_uuid(),
    user_id           uuid not null references auth.users (id),
    name              text,
    species           text,
    date_planted      timestamptz,
    last_watered      timestamptz,
    is_archived       boolean not null default false,
    watering_interval integer,
    updated_at        timestamptz not null default now(),   -- heure du serveur, posée par le trigger (À CONFIRMER)
    deleted_at        timestamptz,
    client_updated_at timestamptz not null default now()    -- instant de la dernière modification faite par l'utilisateur
);

-- À CONFIRMER : exigé par la clé étrangère composite ci-dessous ; absent de l'export de la console.
create unique index if not exists plants_id_user_id_key on public.plants (id, user_id);

create table if not exists public.waterings (
    id         uuid primary key default gen_random_uuid(),
    user_id    uuid not null references auth.users (id),
    plant_id   uuid not null,
    date       timestamptz not null default now(),
    note       text,
    updated_at timestamptz not null default now(),   -- heure du serveur, posée par le trigger (À CONFIRMER)
    deleted_at timestamptz,
    -- Un arrosage ne peut être rattaché qu'à une plante du même utilisateur.
    -- Interprétation de l'export (deux lignes de même nom) : une seule clé composite.
    constraint waterings_plant_owner_fk foreign key (plant_id, user_id) references public.plants (id, user_id)
);

-- La synchronisation lit par pages triées sur (updated_at, id) pour un utilisateur donné. À CONFIRMER : index réels.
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
    insert into public.profiles (id, email) values (new.id, new.email) on conflict (id) do nothing;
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

-- Droits réels de plants et waterings (confirmés) : pas de DELETE, rien pour anon.
revoke all on table public.plants    from anon, authenticated;
revoke all on table public.waterings from anon, authenticated;
grant select, insert, update on table public.plants    to authenticated;
grant select, insert, update on table public.waterings to authenticated;

-- À CONFIRMER : la condition is_approved() fait-elle partie des politiques réelles ?
-- (le droit DELETE n'existant pas, des politiques « for all » ou « for delete » seraient sans effet)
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
