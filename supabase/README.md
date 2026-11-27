# Backend Supabase

L'application s'appuie sur un projet Supabase (comptes, plantes, arrosages). **Le schéma réel n'est que partiellement
versionné dans ce dépôt** : les trois tables sont conservées à titre de référence (`reference/schema_tables_console.sql`,
export de la console du 2026-11-27), mais les politiques RLS, les triggers, les fonctions, les index et les droits restent
à exporter (voir ci-dessous). Ce dossier prépare leur arrivée.

## Règles du projet (décidées par le mainteneur)

1. **Validation manuelle des comptes.** Aucun nouveau compte ne peut utiliser l'application tant que le mainteneur ne
   l'a pas validé à la main dans la table `profiles` (`is_approved`). La base doit l'imposer, pas seulement le client.
2. **Ni lecture ni écriture sans compte connecté.** Le rôle `anon` ne doit avoir accès à rien (ni données, ni profils).
3. **Pas de base de test ni de version de développement sur Supabase** (coût). Toute manipulation de la base réelle doit
   donc être **réversible** : voir « Modifier la base sans environnement de test » plus bas.

## Dossiers

| Dossier | Contenu |
| --- | --- |
| `reference/schema_tables_console.sql` | Les trois tables **réelles** (export de la console, tel quel). Référence, **à ne pas exécuter**. |
| `reference/exporter_le_reste.sql` | Requêtes de lecture seule à lancer dans la console pour exporter politiques, triggers, fonctions, index, contraintes et droits. |
| `reference/grants_reels.csv` | Droits réels des rôles `anon` et `authenticated` sur les tables (résultat de la requête 7). |
| `proposals/durcir_droits_profiles.sql` | **Proposition non appliquée** : retirer les droits excédentaires de `profiles` (voir le fichier). |
| `migrations/` | Le schéma réel, appliqué par la CLI Supabase. **Vide pour l'instant** : à remplir (voir ci-dessous). |
| `drafts/baseline_reconstituee.sql` | Brouillon : tables alignées sur le schéma réel, le reste déduit du code client. **Non vérifié, à ne pas appliquer en production.** |
| `tests/rls_isolation.sql` | Test d'isolation des données (RLS), à lancer sur une base de test. Non encore exécuté. |

## 1. Versionner le schéma réel (à faire une fois)

**Prochaine étape : le reste du schéma.** Lancer les requêtes de `reference/exporter_le_reste.sql` dans le SQL Editor de
Supabase (elles ne modifient rien) et conserver les résultats dans `reference/`. Il manque surtout les **politiques RLS**
(est-ce bien la condition « compte approuvé » qui protège les écritures ?), le **trigger de création du profil** et le
**trigger d'horodatage `updated_at`**. Ensuite, l'une des deux méthodes ci-dessous produit le fichier de migration.

Le commentaire de `wwwroot/js/supabaseAuth.js` cite un script `lot10-comptes.sql` : les scripts `lot*.sql` qui ont
construit la base existent donc ailleurs qu'ici. Deux façons de les récupérer, au choix :

**A. À partir des scripts `lot*.sql`** : les copier dans `migrations/` dans l'ordre des lots, en les renommant
`AAAAMMJJhhmmss_nom.sql` (par exemple `20261126090000_lot01_tables.sql`). Vérifier qu'ils rejouent bien l'état
actuel de la base (un lot corrigé à la main dans la console doit l'être aussi dans le fichier).

**B. À partir de la base en ligne**, avec la [CLI Supabase](https://supabase.com/docs/guides/local-development/cli/getting-started) :

```bash
supabase init          # une seule fois, à la racine du dépôt : crée supabase/config.toml (à committer)
supabase login
supabase link --project-ref <référence-du-projet>
supabase db dump --schema public -f supabase/migrations/AAAAMMJJhhmmss_baseline.sql
```

Ce dump du schéma `public` peut ne pas contenir ce qui touche au schéma `auth` (par exemple un trigger qui crée le profil
à l'inscription) : à vérifier dans la console (Database → Triggers) et à ajouter dans une migration suivante.

Ensuite : relire le fichier obtenu en le comparant à `drafts/baseline_reconstituee.sql`, corriger ce brouillon ou
l'oublier, et supprimer le brouillon une fois la référence en place.

## 2. Recréer le backend dans un nouveau projet

1. Créer un projet sur supabase.com, puis `supabase link --project-ref <référence>`.
2. `supabase db push` applique les fichiers de `migrations/`.
3. Réglages qui ne sont pas du SQL (console, Authentication → URL Configuration) : l'adresse du site et `http://localhost:5000/`
   (ou le port utilisé en local) dans *Redirect URLs*, car les liens de confirmation et de réinitialisation du mot de
   passe y renvoient (`document.baseURI`).
4. Un compte est créé non approuvé. Pour l'approuver (SQL Editor) :
   `update public.profiles set is_approved = true where id = '<identifiant-de-l-utilisateur>';`
5. Renseigner l'adresse du projet et la clé `publishable` dans `MyPlants/wwwroot/appsettings.json`.
   La clé `publishable` est publique par conception ; **ne jamais committer la clé `service_role` ni une clé `secret`.**
6. Secrets du dépôt GitHub pour le workflow `keep-alive.yml` : `SUPABASE_URL` et `SUPABASE_PUBLISHABLE_KEY`.
7. Lancer `tests/rls_isolation.sql` (SQL Editor, ou `psql` en local) : il doit se terminer par `OK : isolation des données vérifiée`.
   Il est écrit pour la base réelle (transaction annulée, lignes de test uniquement) : lire son en-tête avant.

## Modifier la base sans environnement de test

Chaque modification de la base réelle suit les mêmes règles :

- **Une modification = un script d'application + un script d'annulation**, tous deux relus avant d'être lancés
  (exemple : `proposals/durcir_droits_profiles.sql` et `proposals/annuler_durcissement_profiles.sql`).
- **Avant toute modification d'un objet existant** (politique, fonction, trigger, droit), sauvegarder sa définition
  actuelle avec les requêtes de `reference/exporter_le_reste.sql` : l'annulation s'écrit à partir de cette sauvegarde.
  Jamais de `drop` sans cette sauvegarde.
- **Ajouts seulement** quand c'est possible : nouvelle colonne optionnelle (nullable ou avec valeur par défaut), nouvelle
  table. L'annulation d'un ajout est un `drop` de l'objet ajouté, tant qu'il est encore vide ou jamais utilisé.
  Pas de suppression ni de changement de type d'une colonne qui contient des données.
- **Dans une transaction** (`begin; ... commit;`), avec une vérification avant le `commit` ; en cas de doute, `rollback;`.
- **Un seul changement à la fois**, puis vérification dans l'application avant le suivant.
- **Sauvegarde des données avant tout changement de structure** : exporter les tables (console Supabase, ou
  `supabase db dump --data-only`). Vérifier ce que l'offre gratuite inclut comme sauvegardes automatiques.
- **Les tests de sécurité** (`tests/rls_isolation.sql`) ne touchent que leurs propres lignes et s'annulent seuls.
- Essai en local possible et gratuit : CLI Supabase + Docker (`supabase start`), sans toucher à la vraie base.

### Annuler

Si le test d'isolation a laissé des lignes (exécution partielle, session interrompue puis validée), les supprimer :

```sql
delete from public.plants    where user_id in (select id from auth.users where email like '%@test.invalid');
delete from public.waterings where user_id in (select id from auth.users where email like '%@test.invalid');
delete from public.profiles  where id      in (select id from auth.users where email like '%@test.invalid');
delete from auth.users       where email like '%@test.invalid';
```

(Ces `delete` ne visent que les adresses `@test.invalid`. Les droits de `authenticated` n'incluent pas DELETE : à lancer
depuis le SQL Editor, avec le rôle postgres.)

## 3. Ce que ce dossier ne couvre pas

Les réglages faits dans la console sans SQL (fournisseurs de connexion, modèles d'e-mail, durée des jetons) ne sont pas
versionnés : les noter ici au fur et à mesure.
