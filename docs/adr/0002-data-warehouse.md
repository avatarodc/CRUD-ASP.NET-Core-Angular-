# ADR-0002 — Data Warehouse analytique dans le schéma `dwh`

**Date** : 2026-08-07
**Statut** : Accepté
**Auteur** : GUEYE

## Contexte

Le système de production contient deux tables transactionnelles :
- `public.produits` (créée par Produits.Api) — catalogue avec prix, stock, image
- `public.users` (créée par Auth.Api) — comptes et profils utilisateurs

Objectif de soutenance : exposer des indicateurs analytiques (snapshot stock, créations
par jour, statistiques utilisateurs, top produits par valeur) sans infrastructure
OLAP dédiée ni outil externe supplémentaire.

## Décisions

### 1. Schéma `dwh` dans le même PostgreSQL

Le schéma `dwh` est créé dans la même instance PostgreSQL que le reste de l'application.
Les tables de destination :

| Table                      | Contenu                                              |
|----------------------------|------------------------------------------------------|
| `dwh.snapshot_stock`       | Agrégats instantanés du catalogue (1 ligne/refresh)  |
| `dwh.produits_par_jour`    | Créations de produits groupées par date              |
| `dwh.utilisateurs_stats`   | Compteurs utilisateurs (1 ligne/refresh)             |
| `dwh.top_valeur_stock`     | Top 10 produits par valeur (Prix × Quantité)         |

Les données brutes restent dans `public` et sont **uniquement lues** par le DWH.
Chaque refresh exécute un DELETE + INSERT dans une transaction.

### 2. Service dédié `GestionProduits.Dwh.Api` (port 5040)

Un service ASP.NET Core 10 isolé, sans cache Redis ni JWT, exposant :

| Endpoint                        | Description                          |
|---------------------------------|--------------------------------------|
| `POST /api/dwh/refresh`         | Déclenchement manuel du refresh       |
| `GET  /api/dwh/stock`           | Dernier snapshot stock               |
| `GET  /api/dwh/produits-par-jour` | Historique créations par date      |
| `GET  /api/dwh/utilisateurs`    | Derniers indicateurs utilisateurs    |
| `GET  /api/dwh/top-valeur`      | Top 10 produits par valeur stock     |

### 3. Refresh automatique toutes les 10 minutes

Un `BackgroundService` (.NET) déclenche le refresh périodiquement via un timer.
Le refresh manuel (POST) peut forcer un recalcul immédiat.

### 4. Migration EF Core `20260807000003_CreateDwhSchema`

La migration crée le schéma `dwh` et les 4 tables via `migrationBuilder.Sql()` (raw SQL
idempotent avec `IF NOT EXISTS`). La table de suivi des migrations EF Core est dans
`public.__dwh_migrations` pour éviter le problème de bootstrap (schéma `dwh` inexistant
avant la première migration).

### 5. Dépendances Docker — chaîne correcte

```
postgres → auth-api → users-api → dwh-api
                ↓
         produits-api → dwh-api
```

**Correction** : `dwh-api` dépend de `users-api` (et non directement de `auth-api`)
pour la garantie de disponibilité de la table `users` :

- `public.users` est **créée par Auth.Api** (migration `20260807000000_CreateUsers`)
- `users-api` a `depends_on: auth-api: condition: service_healthy`
- Donc : si `users-api` est `healthy` → `auth-api` était nécessairement `healthy`
  → la migration Auth.Api a été appliquée → `public.users` existe

De même, `dwh-api` dépend de `produits-api` pour garantir que `public.produits` existe.

## Alternatives écartées

| Alternative                              | Raison du rejet                                              |
|------------------------------------------|--------------------------------------------------------------|
| ClickHouse / TimescaleDB                 | Infra supplémentaire, hors périmètre académique              |
| Vues SQL seules (`CREATE VIEW`)          | Pas de persistance, recalcul à chaque GET, pas de snapshot   |
| Intégration dans Produits.Api            | Couplage fort, responsabilité mixte (CRUD + analytique)      |
| Kafka CDC + pipeline                     | Complexité excessive pour un projet de démonstration          |
| Prometheus / Grafana                     | Métriques opérationnelles, pas d'agrégats métier             |
