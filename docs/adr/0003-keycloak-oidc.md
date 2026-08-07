# ADR-0003 — Keycloak comme Identity Provider (migration JWT interne)

**Date** : 2026-08-07
**Statut** : Accepté (feature/keycloak-migration)
**Auteur** : GUEYE

## Contexte

Auth.Api implémente actuellement un JWT HS256 interne (TokenService + BCrypt).
Ce système fonctionne mais ne délègue pas la gestion des identités à un standard
reconnu. Keycloak est l'Identity Provider OpenID Connect de référence dans les
architectures microservices académiques et industrielles.

**Contrainte** : migration sur branche isolée (`feature/keycloak-migration`).
La branche `feature/jwt-auth` reste stable et livrable. Merge vers main uniquement
après validation bout-en-bout complète.

## Décisions

### 1. Base de données Keycloak : H2 embarqué

Keycloak démarre en mode `start-dev` avec H2 en mémoire.
Le realm est importé au démarrage via `--import-realm` depuis
`./keycloak/realm-export.json`.

**Justification** : H2 évite tout risque sur le PostgreSQL applicatif, et
le `realm-export.json` versionné garantit un état reproductible. Le fait que
H2 perd les données au restart est neutre — le realm est re-importé à chaque fois.

### 2. Auth.Api : proxy OIDC mince (contrat API inchangé)

Auth.Api conserve ses endpoints (`/api/auth/login`, `/api/auth/register`,
`/api/auth/refresh`, `/api/auth/logout`) avec exactement la même structure
de réponse `AuthResponseDto { accessToken, refreshToken, user }`.

En interne, Auth.Api délègue à Keycloak :
- `login` → `POST /realms/{realm}/protocol/openid-connect/token` (ROPC)
- `register` → `POST /admin/realms/{realm}/users` (Admin REST API)
- `refresh` → `POST /realms/{realm}/protocol/openid-connect/token` (refresh_token grant)
- `logout` → `POST /realms/{realm}/protocol/openid-connect/logout`

`TokenService` (HS256) et `BCrypt` sont supprimés du code actif.
`AuthDbContext` est conservé uniquement pour la migration `CreateUsers` (crée
`public.users` — la table reste utilisée par Users.Api pour les profils).

### 3. Flow ROPC — dépréciation assumée

**Resource Owner Password Credentials (`grant_type=password`) est déprécié**
en OAuth 2.1 et désactivé par défaut dans les nouveaux clients Keycloak.

**Activation explicite** : `directAccessGrantsEnabled: true` dans le client
`gestionproduits-app` du `realm-export.json`.

**Justification du choix** :
- L'UX actuelle (formulaire Angular → API → token) ne change pas — zéro refactoring front
- Le projet est une démo académique, non une application OAuth exposée publiquement
- L'alternative (OIDC redirect flow + `keycloak-js`) nécessiterait de refactorer
  l'intégralité du flow de login Angular, avec un risque de régression majeur
- En production réelle, le ROPC serait remplacé par PKCE + Code Flow

Ce choix est documenté et délibéré, pas un oubli.

### 4. Validation des tokens dans les microservices

Produits.Api et Users.Api switchent de HS256 + clé symétrique partagée vers
RS256 + JWKS Keycloak :

```csharp
// Avant
IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))

// Après
options.Authority = "http://keycloak:8080/realms/gestionproduits";
options.RequireHttpsMetadata = false;
options.TokenValidationParameters.ValidateAudience = false;
```

La clé publique est récupérée automatiquement depuis
`http://keycloak:8080/realms/gestionproduits/.well-known/openid-configuration`
au premier appel authentifié (lazy — pas de dépendance stricte de démarrage).

### 5. Angular : zéro changement

Le format `AuthResponseDto` retourné par Auth.Api est identique (mêmes noms de
champs JSON). Angular stocke `res.user` depuis la réponse API, pas depuis le JWT —
donc le changement HS256 → RS256 est transparent.

### 6. Identifiant utilisateur partagé

Auth.Api génère un UUID avant la création Keycloak et le passe comme `id` dans
l'Admin API (`POST /admin/realms/{realm}/users` avec `"id": "uuid"`). Keycloak
utilise cet UUID comme `sub` claim. Users.Api crée le profil dans `public.users`
avec le même UUID. Toute la chaîne converge sur un identifiant unique. ✓

### 7. Rollback

La branche `feature/jwt-auth` reste intacte. Si Keycloak ne fonctionne pas en
soutenance, `git checkout feature/jwt-auth` + `docker compose up` = fallback
au système JWT interne en 2 minutes.

## Alternatives écartées

| Alternative | Rejet |
|---|---|
| PostgreSQL pour Keycloak | Setup plus complexe (init DB), risque sur la base existante |
| OIDC redirect flow (PKCE) | Refactoring total du front Angular — risque trop élevé à J-quelques |
| Keycloak inline dans Auth.Api | Keycloak est un serveur, pas une bibliothèque |
| Supprimer Auth.Api, services directs | Casse le contrat Gateway + Angular sans gain pour la démo |
| Garder JWT interne, ADR seulement | Rejeté par l'utilisateur après réflexion — migration souhaitée |
