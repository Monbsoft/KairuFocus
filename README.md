# 🚀 KairuFocus

> Application de gestion d'activité quotidienne pour développeurs.

KairuFocus centralise en un seul endroit tout ce dont un développeur a besoin pour rester focus et organisé : todo list de micro-tâches, journal de bord, sessions Pomodoro, profil de focus, XP et concentration en groupe avec la communauté, et pilotage des tâches par une IA via MCP.

![Tableau de bord KairuFocus en thème sombre : tâche en cours, objectif de sprints du jour, temps et série de focus](docs/screenshots/tableau-de-bord-sombre.png)

---

## ✨ Fonctionnalités

| Module | Description |
|--------|-------------|
| ☑️ **Tasks** | Micro-tâches quotidiennes — ajout, modification, statut, tags, description Markdown |
| 🍅 **Pomodoro** | Sessions de focus (sprint / pause courte / pause longue) et sprint libre à durée variable, objectif quotidien et série |
| 📖 **Journal** | Timeline d'activité quotidienne générée automatiquement + commentaires personnels |
| 📊 **Profil** | Nom de profil, totaux, sprints faits ensemble, heatmap annuelle, et statistiques privées (temps de focus et sprints par semaine / mois, XP totale et de la semaine) |
| 🏆 **Communauté** | Classement (semaine, mois, général) sous nom de profil, sprints ouverts à rejoindre, présence et bilan collectif. Activation par le membre (opt-in), gérée dans les paramètres |
| 🤖 **MCP** | Serveur MCP (`/mcp`) : une IA crée, liste, modifie, complète et supprime les tâches, authentifiée par un token personnel |
| ⚙️ **Settings** | Thème clair/sombre/système, durées et objectif Pomodoro, sonnerie et volume, communauté, token MCP |
| 🔐 **Auth** | Connexion via GitHub OAuth 2.0, JWT HS256, multi-utilisateurs |
| 🎫 **Tickets** | Intégration Jira Cloud — conservée côté serveur, désactivée dans l'interface depuis l'itération #19 |

**XP** : +10 XP par sprint complété d'au moins 5 minutes. Seuls les membres ayant activé la communauté apparaissent, sous un nom de profil ; l'XP gagnée reste visible même sans participer.

---

## 🛠️ Stack technique

- **Runtime** : .NET 10
- **API** : ASP.NET Core Web API
- **Web** : Blazor WebAssembly
- **Mobile/Desktop** : .NET MAUI (Blazor Hybrid) — Windows, Android, iOS, macOS
- **Orchestration** : Aspire 17
- **Base de données** : SQL Server (LocalDB en local, Azure SQL en production) + EF Core 10
- **Auth** : GitHub OAuth 2.0 + JWT HS256 (Web), token personnel (MCP)
- **Tests** : xUnit — 804 tests (Domain, Application, Infrastructure, Api)

---

## 🏛️ Architecture

Clean Architecture (Uncle Bob) + DDD, avec CQRS via BrilliantMediator (handlers source-générés).

```
Domain          →  Entités, Value Objects, règles métier
Application     →  Commands / Queries / Handlers (CQRS)
Infrastructure  →  EF Core, SQL Server, Jira API client
Api             →  Controllers ASP.NET Core, Auth JWT, serveur MCP
Web / Maui      →  UI Blazor (WASM + Hybrid)
```

> 📐 **Règle fondamentale** : les dépendances ne pointent que vers l'intérieur. Le Domain ne connaît rien des couches externes.

```
src/
├── KairuFocus.Domain/          # 🧠 Bounded Contexts : Tasks, Pomodoro, Journal, Settings, Identity, Tickets, Gamification, Community
├── KairuFocus.Application/     # ⚡ 42 use cases CQRS
├── KairuFocus.Infrastructure/  # 🗄️ EF Core + migrations + repositories
├── KairuFocus.Api/             # 🌐 REST API + GitHub OAuth + JWT + MCP
├── KairuFocus.Web/             # 💻 Blazor WASM
├── KairuFocus.Maui/            # 📱 .NET MAUI Blazor Hybrid
├── KairuFocus.AppHost/         # 🔭 Aspire orchestration
└── KairuFocus.ServiceDefaults/ # 📊 OpenTelemetry, health checks
tests/
├── KairuFocus.Domain.Tests/
├── KairuFocus.Application.Tests/
├── KairuFocus.Infrastructure.Tests/
└── KairuFocus.Api.Tests/
docs/
└── screenshots/              # 🖼️ Captures de l'application
```

---

## ⚡ Démarrage rapide

### Prérequis

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [CLI Aspire 17](https://aspire.dev/get-started/install-cli/) pour l'option A : l'AppHost en tire l'orchestrateur et le dashboard (`aspire update --self` met à jour une CLI existante)
- SQL Server LocalDB (instance `(localdb)\mssqllocaldb`, base `kairufocus` : l'API applique les migrations au démarrage)
- Une [GitHub OAuth App](https://github.com/settings/developers) (voir ci-dessous)

### 1️⃣ Configurer GitHub OAuth

Crée une OAuth App sur [github.com/settings/developers](https://github.com/settings/developers) :

| Champ | Valeur |
|-------|--------|
| Homepage URL | `http://localhost:5010` |
| Authorization callback URL | `http://localhost:5205/signin-github` |

Utilise une OAuth App **dédiée au développement** (distincte de celle de production : une OAuth App n'accepte qu'une seule callback URL).

Puis renseigne les credentials dans les **secrets utilisateur du projet API** (et non du projet Web, qui a son propre `UserSecretsId`) :

```bash
dotnet user-secrets set "GitHub:ClientId" "<client-id-de-l-oauth-app-de-dev>" --project src/KairuFocus.Api
dotnet user-secrets set "GitHub:ClientSecret" "<client-secret>" --project src/KairuFocus.Api
dotnet user-secrets list --project src/KairuFocus.Api   # vérification
```

Les secrets utilisateur surchargent `appsettings.Development.json`, qui fournit déjà `WebBaseUrl` et une clé JWT de développement. Ne mets jamais de vraies valeurs dans un fichier `appsettings*.json` : ils sont suivis par Git.

#### En cas de problème de connexion GitHub en dev

| Symptôme | Cause probable | Correction |
|----------|----------------|------------|
| Page **404** de GitHub sur `github.com/login/oauth/authorize` | `client_id` inconnu de GitHub : OAuth App supprimée, valeur périmée ou mal copiée (espaces, guillemets), variable d'environnement `GitHub__ClientId` qui écrase le secret | Comparer `dotnet user-secrets list --project src/KairuFocus.Api` avec le Client ID affiché dans [Developer settings → OAuth Apps](https://github.com/settings/developers), puis reposer le secret |
| Erreur 500 sur `/api/auth/github` et avertissement `GitHub:ClientId or GitHub:ClientSecret is not configured` au démarrage | Secret absent (souvent posé sur le projet Web au lieu de l'API) | Poser les secrets sur `src/KairuFocus.Api` |
| Page GitHub « The redirect_uri is not associated with this application » | Callback URL de l'OAuth App différente de `http://localhost:5205/signin-github` | Corriger la callback URL dans l'OAuth App |
| Retour sur `/login` avec « Connexion GitHub refusée » après autorisation | Client Secret faux ou régénéré | Générer un nouveau secret dans l'OAuth App et reposer `GitHub:ClientSecret` |

### 2️⃣ Lancer l'application

**Option A — Aspire (recommandé)** : démarre API + Web + dashboard observabilité

```bash
dotnet run --project src/KairuFocus.AppHost/KairuFocus.AppHost.csproj --launch-profile http
```

| Service | URL |
|---------|-----|
| 🔭 Dashboard Aspire | `http://localhost:15100` |
| 💻 Web app | `http://localhost:5010` |
| 🌐 API | `http://localhost:5205` |

**Option B — Séparé**

```bash
# Terminal 1 — API 🌐
dotnet run --project src/KairuFocus.Api/KairuFocus.Api.csproj --launch-profile http

# Terminal 2 — Web 💻
dotnet run --project src/KairuFocus.Web/KairuFocus.Web.csproj --launch-profile http
```

### 3️⃣ Lancer les tests

```bash
dotnet test
```

```
✅ Réussi! — 804 tests, 0 échec
```

> 💡 Avec Aspire, le redémarrage d'une ressource ne recompile pas le projet : après une modification du Web, recompile-le puis redémarre la ressource, ou relance l'AppHost. Une compilation du projet Web pendant que l'AppHost tourne casse l'instance en cours jusqu'à ce redémarrage.

---

## 🎫 Intégration Jira

Le bounded context Tickets (client Jira Cloud) est conservé côté serveur, mais l'intégration est **désactivée dans l'interface** depuis l'itération #19 : plus de page Tickets ni de configuration Jira dans les paramètres.

---

## 📚 Documentation

La spécification (`spec.md` : use cases, diagrammes, ADR), l'état du projet (`project-state.md`) et les plans de fonctionnalités sont tenus dans un dépôt séparé et privé, **kairu-specs**.

---

## 📄 Licence

Usage privé — projet personnel.
