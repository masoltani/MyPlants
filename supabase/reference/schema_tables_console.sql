-- ============================================================================================
-- Tables du projet Supabase RÉEL, telles que fournies par le mainteneur le 2026-11-27
-- (export « schema for context only » de la console). Contenu reproduit tel quel, SANS le modifier.
--
-- À NE PAS EXÉCUTER : l'ordre des tables et les contraintes ne sont pas garantis valides pour l'exécution.
-- Ce fichier ne contient QUE les tables. Il manque encore : politiques RLS, triggers, fonctions,
-- index, contraintes uniques et droits. Voir supabase/reference/exporter_le_reste.sql.
--
-- Deux observations à vérifier :
--   * waterings_plant_owner_fk apparaît deux fois : c'est vraisemblablement UNE clé étrangère composite
--     (plant_id, user_id) -> plants (id, user_id), que l'export découpe en deux lignes. Elle exige un
--     index unique sur plants (id, user_id), absent de cet export.
--   * Aucune clé étrangère n'a « on delete cascade » : supprimer un compte (auth.users) qui a encore des
--     plantes, ou une plante qui a des arrosages, est refusé par la base.
-- ============================================================================================

CREATE TABLE public.plants (
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  name text,
  species text,
  date_planted timestamp with time zone,
  last_watered timestamp with time zone,
  is_archived boolean NOT NULL DEFAULT false,
  watering_interval integer,
  updated_at timestamp with time zone NOT NULL DEFAULT now(),
  deleted_at timestamp with time zone,
  client_updated_at timestamp with time zone NOT NULL DEFAULT now(),
  CONSTRAINT plants_pkey PRIMARY KEY (id),
  CONSTRAINT plants_user_id_fkey FOREIGN KEY (user_id) REFERENCES auth.users(id)
);
CREATE TABLE public.waterings (
  id uuid NOT NULL DEFAULT gen_random_uuid(),
  user_id uuid NOT NULL,
  plant_id uuid NOT NULL,
  date timestamp with time zone NOT NULL DEFAULT now(),
  note text,
  updated_at timestamp with time zone NOT NULL DEFAULT now(),
  deleted_at timestamp with time zone,
  CONSTRAINT waterings_pkey PRIMARY KEY (id),
  CONSTRAINT waterings_user_id_fkey FOREIGN KEY (user_id) REFERENCES auth.users(id),
  CONSTRAINT waterings_plant_owner_fk FOREIGN KEY (plant_id) REFERENCES public.plants(id),
  CONSTRAINT waterings_plant_owner_fk FOREIGN KEY (user_id) REFERENCES public.plants(user_id)
);
CREATE TABLE public.profiles (
  id uuid NOT NULL,
  email text,
  is_approved boolean NOT NULL DEFAULT false,
  created_at timestamp with time zone NOT NULL DEFAULT now(),
  approved_at timestamp with time zone,
  CONSTRAINT profiles_pkey PRIMARY KEY (id),
  CONSTRAINT profiles_id_fkey FOREIGN KEY (id) REFERENCES auth.users(id)
);
