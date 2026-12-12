Éste es el repositorio para los archivos del curso de Programación Avanzada del III Cuatrimestre de 2026 en UAM.

## Quiniela.AppConsole

Console application for comparing a real match score with a user's prediction. The scoring rules live in the referenced `Quiniela.BusinessLogic` class library, so they can be reused independently of the terminal application.

## Quiniela.BusinessLogic

The business-logic project provides asynchronous CRUD operations for `Forecast`, `Match`, `Team`, `Tournament`, `TournamentParticipant`, and `User` through entity-specific business-logic classes. Each class inherits the shared operations from the abstract `EntityBusinessLogic<TEntity>` class and receives a configured `QuinielaDbContext`.

Each service provides `InsertAsync`, `UpdateAsync`, `DeleteAsync` (by primary key), `GetByIdAsync`, and a paged `GetAllAsync` (page 1, 10 records by default). Primary-key and paged queries include only the entity's immediate navigation properties. Collection elements and referenced entities are not expanded further, preventing recursive navigation loading.

`MatchBusinessLogic.SearchAsync` returns a chronologically sorted page of matches with an optional tournament filter, optional participating-team filter, and total match count.

### Queries

The `Quiniela.BusinessLogic.Queries` namespace contains read-only, projection-based queries that go beyond single-entity lookups.

#### `MatchQueryBusinessLogic`

Provides two queries that both return `Task<List<MatchSummaryRecord>>`, sorted chronologically ascending by the date the match was played.

| Method | Parameters | Description |
|--------|-----------|-------------|
| `GetMatchesByTeamAsync` | `teamId`, `from`, `to`, `pageNumber = 1`, `pageSize = 10` | A page of matches in which the team participated (home **or** away) within the inclusive date interval `[from, to]`. |
| `GetMatchesByTournamentAsync` | `tournamentId`, `pageNumber = 1`, `pageSize = 10` | A page of matches that belong to the given tournament. |

#### `MatchSummaryRecord`

The shared return type for both queries. Each record contains:

| Field | Type | Notes |
|-------|------|-------|
| `TournamentName` | `string?` | `null` when the match is not part of any tournament. |
| `TournamentSeason` | `string?` | `null` when the match is not part of any tournament. |
| `TournamentSportName` | `string?` | `null` when the match is not part of any tournament. |
| `MatchId` | `int` | |
| `MatchKind` | `string` | `"Friendly"` or `"Official"`. |
| `HomeTeamName` | `string` | |
| `AwayTeamName` | `string` | |
| `DatePlayed` | `DateTime` | |
| `StatusName` | `string` | `"Scheduled"`, `"Live"`, or `"Finished"`. |
| `HomeScore` | `int?` | `null` when the match has not been played yet. |
| `AwayScore` | `int?` | `null` when the match has not been played yet. |

## Quiniela APIs

The solution includes two independently runnable implementations of the same REST API:

- `Quiniela.Api` uses ASP.NET Core controllers. Resource-specific controllers are in `Quiniela.Api/Controllers`; shared CRUD action methods live in `CrudControllerBase`. Custom match-query actions are in `MatchQueriesController`.
- `Quiniela.MinimalApi` uses ASP.NET Core Minimal APIs, with endpoint maps in `Quiniela.MinimalApi/Endpoints`.

Both expose CRUD for forecasts, matches, teams, tournaments, tournament participants, and users, plus these shared custom query routes:

- `GET /api/queries/matches/by-tournament/{tournamentId}?pageNumber=1&pageSize=10`
- `GET /api/queries/matches/by-team/{teamId}?from={dateTimeOffset}&to={dateTimeOffset}&pageNumber=1&pageSize=10`
- `Quiniela.Api`: `GET /api/queries/forecasts/by-match/{matchId}` returns forecast counts grouped by UTC date (`yyyy/MM/dd`), hour (`0`–`23`), and result type (`1` home win, `0` tie, `-1` away win). Result type is calculated from the predicted scores.

The controller API also hosts the `/hubs/forecasts` SignalR hub. Authorized User and Admin clients can subscribe to a match and receive `ForecastsChanged` after a forecast is created, updated, or deleted through the API. A background monitor also checks today's UTC chart counts every five seconds and notifies affected matches when committed database changes alter those counts, including changes made directly through SQL. The MVC chart refreshes today's UTC counts every five seconds through a role-filtered endpoint. Configure `Cors:AllowedOrigins` with the MVC application's origin before deploying the API; Development allows the MVC launch-profile origins.

The controller API also exposes `GET /api/matches/search?pageNumber=1&pageSize=10&tournamentId={id}&teamId={id}` for combined match filters.

Each CRUD resource supports paged `GET /api/{resource}?pageNumber=1&pageSize=10`, `GET /api/{resource}/{id}`, `POST`, `PUT /api/{resource}/{id}`, and `DELETE /api/{resource}/{id}`. Paging defaults to page 1 with 10 records. POST returns `201 Created`, DELETE returns `204 No Content`, and unknown IDs return `404`. Responses contain direct related records without recursively expanding navigation graphs.

Both projects share DTOs and entity mappings through `Quiniela.Api.Contracts`. Enum values are represented by name and date/time inputs and outputs use ISO 8601 offsets. In Development, each provides an OpenAPI document at `/openapi/v1.json`.

Configure PostgreSQL for both projects using the `ConnectionStrings__MySecretPostgresConnection` setting. The projects include an empty setting in `appsettings.json`; supply its value through .NET user secrets or an environment variable. They use separate default HTTP ports, so both can run at once. Start each from its own PowerShell terminal and set the connection string in both:

```powershell
$env:ConnectionStrings__MySecretPostgresConnection = "<your PostgreSQL connection string>"
dotnet run --project .\Quiniela.Api\Quiniela.Api.csproj
```

```powershell
$env:ConnectionStrings__MySecretPostgresConnection = "<your PostgreSQL connection string>"
dotnet run --project .\Quiniela.MinimalApi\Quiniela.MinimalApi.csproj
```

The controller API listens on port 5053; the Minimal API listens on port 5052. Sample requests for each are in [Quiniela.Api.http](./Quiniela.Api/Quiniela.Api.http) and [Quiniela.MinimalApi.http](./Quiniela.MinimalApi/Quiniela.MinimalApi.http).

## Quiniela.Mvc

The MVC project has separate `Matches`, `Matches API`, `Matches JS`, and `Forecast charts` pages. The forecast charts page filters by sport, team, match, and UTC date. It renders home-win, tie, and away-win hourly charts; today's UTC chart refreshes through the API, while past days remain static. The API-backed pages use `Quiniela.Api` for match listing, filtering, details, forecasts, and CRUD. Its API URL defaults to `http://localhost:5053/` in `Quiniela.Mvc/appsettings.json`; override `Api__BaseUrl` when hosting the API elsewhere. For local development, run the PowerShell launcher to start the controller API and MVC together. Both processes use the shared .NET user secrets in Development and inherit environment variables from the same shell. The launcher prints the site URL and writes API logs under `bin/quiniela-dev`. Without a development certificate, it starts the HTTP profile for browsing. Google sign-in uses the HTTPS profile at `https://localhost:7158`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Start-Quiniela.ps1
```

If you start the projects manually, launch `Quiniela.Api` before MVC and provide the same PostgreSQL configuration to both processes. The Minimal API uses a separate port and does not serve the match-search endpoint used by these pages.

`Matches JS` provides an AJAX-driven master/detail screen: the top grid refreshes with JavaScript `fetch` against MVC JSON actions, and selecting a match refreshes its detail and forecast grid below. The MVC actions retrieve the same match data from `Quiniela.Api`.

### Google sign-in and PostgreSQL roles

1. In [Google Auth Platform](https://console.cloud.google.com/auth/overview), select or create a project and configure **Branding** and **Audience**. For an external app in testing, add the Google accounts that will test it under **Test users**.
2. Under [Clients](https://console.cloud.google.com/auth/clients), create an OAuth client of type **Web application**. Add `https://localhost:7158/signin-google` to **Authorized redirect URIs**. Add the deployed MVC site's HTTPS URL with the same `/signin-google` path when deploying. The callback belongs to MVC.
3. Apply [authorization.sql](./Quiniela.SqlModel.Postgres/authorization.sql) to the app's existing PostgreSQL database. The script creates the profile and role tables in `user_25` and seeds `Visitor`, `Quinieler`, `User`, and `Admin`. Run it as the schema owner when upgrading an existing installation. If runtime accounts differ from the owner, grant MVC `SELECT`, `INSERT`, and `UPDATE` on `auth_profiles`, `SELECT` and `INSERT` on `auth_profile_roles`, and permission to insert an owner row into `users`. The APIs need `SELECT` on both authorization tables.
4. Store the Google credentials as .NET user secrets for development. Set `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret` through the deployment's secret configuration in production.

   ```powershell
   dotnet user-secrets set --project Quiniela.Mvc "Authentication:Google:ClientId" "<client-id>"
   dotnet user-secrets set --project Quiniela.Mvc "Authentication:Google:ClientSecret" "<client-secret>"
   ```

5. Create a private Data Protection key directory and set `Authentication__SharedKeyDirectory` to its absolute path in the MVC and API processes. Use the same persistent key ring for all participating processes in an environment. Give access only to the application identities and restrict the directory to those identities. Use encrypted storage for deployed keys and HTTPS for API calls outside localhost.
6. Run `.\Start-Quiniela.ps1`, open `https://localhost:7158`, and select **Sign in / Sign up** in the header. If needed, run `dotnet dev-certs https --trust` first.

Google supplies the account ID, display name, and email. The local profile is keyed by the provider and stable account ID. The first sign-in grants `Quinieler` and creates a linked forecast owner in the same transaction. Existing profiles keep their grants. An operator can grant `Quinieler` to an existing profile and the next sign-in will create its owner record if needed. Role changes take effect on the next request, including for existing sessions.

| Role | Access |
|------|--------|
| Visitor | Read-only system data. Visitors and signed-out callers receive no individual forecasts or forecast counts. |
| Quinieler | Read system data and view, add, edit, or delete their own forecasts. Lists, match details, user records, and charts only show their own forecast data. |
| User | Create, edit, and delete matches, forecasts, teams, tournaments, and tournament participants. |
| Admin | All User permissions plus changes to Quiniela user records through the APIs. |

A database operator can verify the account and grant it Admin after it signs in. Use the confirmed `profile_id` from the first query in place of `42`.

```sql
SELECT profile_id, provider, subject, display_name, email
FROM user_25.auth_profiles ORDER BY profile_id;

INSERT INTO user_25.auth_profile_roles (profile_id, role_name)
VALUES (42, 'Admin')
ON CONFLICT DO NOTHING;
```

The `Admin` grant gives full access immediately. Roles are additive. Keep `Quinieler` to retain the **My forecasts** menu, or remove that grant if you want only the admin role. An account with no grants has Visitor access. A Quinieler can add a prediction from a match's **My forecast** link and edit or delete it from **My forecasts**. For API forecast writes, the server uses the signed-in Quinieler's owner ID and sets the time for new submissions. New forecasts must be submitted before kickoff. User and Admin callers supply `userId` and `submittedAt` when creating or updating a forecast. A forecast ID outside the caller's scope returns `404`.

MVC and the APIs enforce these permissions on requests. Authenticated MVC API calls use a one-minute server-to-server bearer token. Both API implementations return `401` for unauthenticated writes and `403` for authenticated callers without the required role.

Run it with the real scores followed by the guessed scores:

```powershell
dotnet run --project .\Quiniela.AppConsole\Quiniela.AppConsole.csproj -- <real-team-a> <real-team-b> <guess-team-a> <guess-team-b>
```

Scoring:

- Exact score: 5 points.
- Correct result only (team A win, team B win, or tie): 2 points.
- Correct result and one exact team score: 3 points.
- Incorrect result: 0 points.

## Tests

Run the business-logic unit tests with:

```powershell
dotnet test .\Quiniela.BusinessLogic.Tests\Quiniela.BusinessLogic.Tests.csproj
```

The tests cover exact scores, wins for both teams, ties, correct results with one exact score, and incorrect results.

## CI/CD to Azure App Service

Every push to `feature/clase-semanal` runs the [GitHub Actions workflow](.github/workflows/quiniela-deploy.yml). It builds the .NET 10 solution, runs both test projects, and uploads a `quiniela-<commit SHA>` artifact containing the API and MVC deployment ZIPs. The workflow deploys and checks `quiniela-api-uam-2026` before deploying and checking `quiniela-uam-2026`.

The MVC build restores Bootstrap, jQuery, and the validation libraries into `wwwroot/lib` using the versions pinned in [libman.json](./Quiniela.Mvc/libman.json). The first build from a clean checkout needs access to jsDelivr.

The deployment job uses GitHub OpenID Connect. In the GitHub repository, open **Settings → Secrets and variables → Actions → Variables** and add these repository variables.

| Variable | Azure value |
| --- | --- |
| `QUINIELA_AZURE_CLIENT_ID` | Client ID of the user-assigned managed identity |
| `QUINIELA_AZURE_TENANT_ID` | Microsoft Entra tenant ID |
| `QUINIELA_AZURE_SUBSCRIPTION_ID` | Subscription ID of the two App Services |

Grant the managed identity `Website Contributor` on each App Service. Its federated credential trusts `repo:bccrpluralvip/2020-3-progra-avanzada-uam:ref:refs/heads/feature/clase-semanal` from `https://token.actions.githubusercontent.com` with audience `api://AzureADTokenExchange`.

The workflow publishes application files. Manage runtime configuration in App Service and apply schema changes to PostgreSQL before deploying code that depends on them.
