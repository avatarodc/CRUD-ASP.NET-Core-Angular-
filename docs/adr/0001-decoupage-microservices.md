# ADR-0001 — Découpage en microservices

**Date** : 2026-08-07
**Statut** : Accepté
**Auteur** : GUEYE

## Contexte

GestionProduits.Api est un monolithe ASP.NET Core 10 exposant trois controllers :
`AuthController`, `ProduitsController`, `UsersController`. La Gateway YARP est en place
et route tous les appels du Front Angular. L'objectif est d'extraire chaque controller
dans son propre service déployable indépendamment.

## Décisions

### 1. Découpage retenu

| Service                       | Préfixe URL      | Port Docker |
|-------------------------------|------------------|-------------|
| GestionProduits.Auth.Api      | /api/auth/*      | 5010        |
| GestionProduits.Produits.Api  | /api/produits/*  | 5020        |
| GestionProduits.Users.Api     | /api/users/*     | 5030        |

### 2. Base de données — Option A (instance unique, schéma public partagé)

Instance PostgreSQL unique, schéma `public`. Tables inchangées :

- `users` — partagée entre Auth.Api et Users.Api via des DbContexts distincts
- `produits` — exclusive à Produits.Api

**Limitation documentée** : Auth.Api et Users.Api accèdent à la même table physique
`public.users`. La migration vers des schémas Postgres distincts (`auth.credentials` /
`users.profiles`) est une évolution future (ADR-0002 prévu).

**Pourquoi pas Option B (DB séparée par service)** : surcharge opérationnelle sans
valeur pédagogique supplémentaire pour ce périmètre.

### 3. Vérification d'identité — JWT-only

Produits.Api valide le JWT localement (clé secrète partagée via variable d'environnement).
Aucun appel HTTP inter-services n'est nécessaire pour les opérations courantes : le JWT
contient les claims `sub` (userId), `email`, `role`.

### 4. Exception — appel inter-services à l'inscription (register)

**Seul appel inter-services autorisé** : lors du `POST /api/auth/register`,
Auth.Api appelle Users.Api en HTTP interne :

```
Auth.Api → POST http://users-api:8080/internal/profiles
Payload  : { id, firstName, lastName, email, role, isActive, createdAt }
```

**Raison** : démonstration du pattern de communication inter-services. Dans une
architecture cible avec schémas séparés, Users.Api serait le seul propriétaire du
profil et devrait être notifié lors de toute création.

**Résilience** : si Users.Api est indisponible, la création de compte aboutit quand
même (l'échec est loggé en Warning, l'appel ne bloque pas la réponse).

**Ce n'est PAS** : un appel d'authentification, une vérification de session, ou un
pattern critique bloquant.

### 5. Pas de lib partagée

Chaque service définit ses propres DTOs et entités. Pas de projet `Shared/`.

## Conséquences

- Le monolithe GestionProduits.Api est retiré de docker-compose.yml
- La Gateway redirige selon le préfixe d'URL (3 clusters YARP distincts)
- Redis et Serilog/ELK restent branchés sur chaque service qui en a besoin
- La clé JWT (`Jwt__Key`) est identique dans tous les services qui valident les tokens
- Auth.Api et Produits.Api gèrent leurs migrations EF Core indépendamment
- Users.Api ne gère pas de migration (dépend de Auth.Api pour la création de la table)

## Alternatives écartées

| Alternative                          | Raison du rejet                                                       |
|--------------------------------------|-----------------------------------------------------------------------|
| DB séparée par service               | 3 instances Postgres en Docker, surcharge sans valeur démontrable     |
| Appel HTTP Users.Api sur chaque req  | Latence, couplage runtime — JWT suffit pour les claims d'autorisation |
| Projet Shared/ pour les DTOs         | Couplage de build entre services, contraire au principe microservices |
| Appels Users→Auth pour admin create  | Dépasse le périmètre de la migration 1:1 autorisée                   |
