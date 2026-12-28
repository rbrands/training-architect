# Training Architect

*AI-powered cycling coach backed by intervals.icu*

Training Architect is a Blazor web application that connects to [intervals.icu](https://intervals.icu) and gives athletes a personalised virtual coaching experience. An AI-powered coach analyses current fitness data (CTL, ATL, TSB) and proposes structured weekly training plans, which the athlete can accept, adjust, or reject directly in the app.

It is the user interface for the data and coaching layer published in [intervals-icu-sync](https://github.com/rbrands/intervals-icu-sync), reusing that repository's coaching logic and prompts. If you don't want to set up the MCP server in your own GenAI tooling, the hosted version at [training-architect.com](https://training-architect.com) can be used straight away.

**Key capabilities:**

- **VO2max estimate quality** - the Dashboard reads optional `metrics.vo2max_classification.estimate_representative`, `p5min_pct_ftp`, and `power_profile_period_days` fields. A `false` assessment highlights VO2Max Power as critical; `"likely_understated"` shows a warning. Both show an explanatory notice and a muted category gauge labeled as an estimate. A true, null, or missing assessment leaves the display unchanged; a missing period is omitted from the notice.
  Metrics assessments explain why a flagged estimate and its category are likely or possibly understated, include the available five-minute power/FTP ratio and observation window, and recommend a fresh five-minute effort. They do not equate the observation window with the estimate's age or infer a fitness trend from the quality flag. Discipline-fit assessments qualify apparent 3-5-minute power gaps as potentially missing maximal efforts rather than confirmed weaknesses.
- **Training Studio** — analyse fitness and training, review **Training Insights**, and use **Plan Week** or **Next Best Training** to plan upcoming sessions. The page remains available at `/coach` and is powered by a Microsoft Foundry Agent.
  During planning, only progress is shown; the sent payload is available in the **Request JSON** tab once a result or error is available, not while waiting for the result.
- **DFA a1 weekly summary** — the Dashboard displays available aerobic-threshold estimates from `week_summary.aerobic_threshold_estimate`, including power, heart rate, the Zone 2 ceiling comparison, and ride/window counts as confidence context. The per-ride values behind the estimate (`activities[].dfa_a1_summary`) can be expanded below it; rides that carry a summary but did not contribute are listed with the reason. The block is omitted when no usable estimate is supplied; it does not fetch additional data or prescribe zone changes.
- **Athlete goals** — choose Climber, Criterium, Cross, Fitness, Gravel Race, Marathon, Road Race, or Zwift Racing in the coaching panel. Gravel Race is sent to the agent as `gravel` and Zwift Racing as `zwift`; the selection is remembered with your connection settings.
- **intervals.icu integration** — reads athlete fitness data and workout library via the intervals.icu REST API
- **Structured plan proposals** — weekly training plans with day-by-day workouts including zone, TSS, IF, and coaching notes. Before validation and upload, generated workouts with steps use `duration_minutes = round(sum(steps[].duration_seconds) / 60)` and `tss = round(sum(duration_seconds / 3600 * (power_pct_ftp / 100)^2 * 100))`. Existing `TSS: <n>` mentions in coaching descriptions are updated; no mention is added when absent. Library workouts retain their stored values, and WeightTraining keeps its duration but always uses zero TSS. Duration changes are logged at Debug level without a finding or correction round.
- **Weekly ride budgets and automatic balancing** — the planning prompt includes remaining ride TSS and hours budgets, with a tolerance of ±10% of each weekly target after subtracting completed rides (current week only) and fixed planned rides. Ignored planned workouts are not subtracted; missing targets omit their budget lines. Before validation, deviations up to 15 percentage points beyond the TSS tolerance can be balanced by changing the longest Z2 step (>55–75% FTP) of generated `aerobic-threshold-*` or `recovery-*` rides in five-minute increments. Library workouts, anchored dates, key-session tags, and rides containing higher-intensity steps are protected. The adjustment respects weekly ride hours, daily time limits (including same-day strength), and a 30-minute minimum ride duration, and updates duration, TSS, and existing description TSS mentions together. Changes are committed only when both targets are met; otherwise the original normalized plan goes through the existing validation/correction flow. Successful changes are logged and shown as **Adjusted endurance rides to reach the weekly target** in planning progress. Race-week under-target tapering and Next Best Training are not topped up.
- **Ignore planned workouts** — Plan Week and Next Best Training each offer an independent, unchecked-by-default checkbox. When selected, that action sends empty arrays at `planned_workouts.current_week.planned_workouts` and `planned_workouts.next_week.planned_workouts`. Race events, weekly targets, and other data remain unchanged. This only changes the planning request: assessments, View Data, and the original intervals.icu dataset are unaffected, and no existing workouts are deleted from intervals.icu. The selections live on the current Coach page and reset when disconnecting or switching athletes.
- **Strength sessions in plans** — the Coach plan editor displays strength phase badges, allows one ride alongside one strength session on the same day, and keeps strength out of Ride TSS totals. The fitness dashboard also shows strength phase progress and separate Ride/strength load when supplied by intervals.icu.
  Strength descriptions put the prescription before a localized **Exercise example: … – or equivalent exercises from your own program** line. When the editor shows a strength phase label, it hides redundant `strength-*` tag chips without removing the underlying upload tags.
  The strength card accepts optional `week_summary.strength.inferred_sessions_last_16_weeks` and `phase_overdue` fields; missing or null values remain unknown for older datasets. Filled progress segments are capped at the phase maximum, while the actual session count remains visible. When `phase_overdue` is true, the progress label includes **Phasenwechsel fällig**.
- **Strength activity assessments** — the latest `WeightTraining` activity receives a short assessment (at most 80 words): phase progress, RPE and duration only when RPE is recorded, and the next 48–72 hours relative to planned workouts and strength frequency. Classification uses the activity's `strength_phase` and `strength_phase_source`: activity/planned/planned-week sources count normally, inferred sessions are labeled **inferred, no tag**, and source `none` is **phase unknown, not counted**. Tagging reminders belong to the data quality check. Readiness applies only to today/tomorrow, never reducing weekly strength frequency: twice per week in adaptation/transition/maximum, once in maintenance, at least two days apart. Cycling assessments describe CTL/ATL changes as the trajectory since the previous exported activity, including rest-day decay, rather than the isolated effect of one session.
- **Weekly target overrides** — Plan Week shows exactly one editor headed **Week starting <date>**, selecting the current week Monday to Wednesday or the next week Thursday to Sunday. Targets include phase (Base, Build, Peak, Transition), recovery status, weekly hours (0–40), and integer TSS. Either positive weekly hours or positive target TSS is required before planning; either value alone is sufficient. If neither is positive, Plan Week is disabled and a hint beside the editor explains which target to enter. Prefilled hours or TSS work without editing. Existing intervals.icu targets are never recalculated on load. Changing phase or nonempty hours estimates TSS using phase-specific rates (48.4 / 52.5 / 56.0 / 40.0 TSS per hour, derived from the intervals.icu Targets Generator); recovery does not apply a second reduction. Manual TSS remains until phase or hours change again. The editor shows resulting TSS/h and IF; race weeks retain their classification. Next Best Training has a compact phase/recovery editor with no required fields and no changes to hours or TSS. A shared application resolver uses the dataset's `current_date`, advancing one day if any `activities[]` entry has that `date`. The card displays **Recommendation for <date>**, and the editor reads and edits only the Monday-based week containing that date. An activity on Sunday therefore selects the following week's existing phase and recovery status; no override is copied to a second week. With no valid recommendation date, the editor falls back to the dataset's current week. The coach prompt receives the same resolved date from the effective athlete JSON, falling back to the dataset's `current_date` or the literal `current_date` when unavailable; no placeholder is left unresolved. The next-session prompt supports Transition and defaults missing phases to Base, but never invents missing weekly targets. Overrides live only in component state for the current Coach page, not browser storage or the athlete session service; leaving the page discards them. Reloading data drops expired weeks, and disconnecting or switching athletes clears edits. Only edited values are overlaid into `week_summary.training_plan[]` for plan and assessment requests, preserving day constraints and other dataset fields. View Data's Overview and Parsed JSON tabs, JSON copy actions, and downloads show the same effective dataset including overrides; Raw JSON retains the original intervals.icu response. No agent or MCP changes are required.
- **Next Best Training** — alongside **Plan Week**, recommend one session using readiness, recent load, weekly targets, calendar constraints, stimulus gaps, and fueling. Relevant prepared athlete data is reused. The athlete dataset's `current_date` determines today; after a completed session, tomorrow's recommendation is preliminary and must be re-checked in the morning. Unknown readiness is stated explicitly and handled conservatively. Recommendations contain at most 100 words plus the main workout's upload JSON, or prose only for rest or insufficient essential data. Both actions share the latest-result review/editor area; generating a new result replaces the previous one. Single-session recommendations are not checked against a full week's TSS target. Upload is never automatic: **Upload Workout** validates the reviewed JSON before uploading and stops if validation fails.
- **Athlete confirmation flow** — Accept / Adjust / Reject without a full page reload; decision forwarded to the coaching agent
- **Azure-native** — Cosmos DB, Key Vault, Managed Identity, zero secrets stored anywhere
  - Key Vault for sensitive configuration — secrets loaded at startup via `AddAzureKeyVault()`, outside Development
  - Application Insights for request tracking, dependency monitoring, and exception logging
- **Installable PWA shell** — the app ships with a manifest and service worker, but intentionally does not cache content for offline use
- **Infrastructure as Code** — Bicep templates for all Azure resources
- **CI/CD with GitHub Actions** — automated deployment using OIDC Federated Credentials (no client secrets)

---

## Tech Stack

| Layer | Technology |
|---|---|
| Framework | [.NET 10 / Blazor Web App](https://dotnet.microsoft.com/en-us/apps/aspnet/web-apps/blazor) |
| Hosting | [Azure Web App (App Service)](https://learn.microsoft.com/en-us/azure/app-service/) |
| Database | [Azure Cosmos DB NoSQL](https://learn.microsoft.com/en-us/azure/cosmos-db/nosql/) |
| Authentication | [Microsoft Entra ID](https://learn.microsoft.com/en-us/entra/identity/) via [Microsoft.Identity.Web](https://github.com/AzureAD/microsoft-identity-web) |
| MCP Integration | Intervals MCP Server (`prepare_week_data`) called by the app backend |
| GenAI Agent | Microsoft Foundry Agent (for coaching orchestration) |
| UI Components | [Syncfusion Blazor](https://www.syncfusion.com/blazor-components) (Community License) |
| CI/CD | [GitHub Actions](https://docs.github.com/en/actions) |
| Observability | Azure Application Insights + Log Analytics |

### Dependency Diagram

```mermaid
graph TD
    subgraph Solution["training-architect Solution (.NET 10)"]
        BA["TrainingArchitect\n(Blazor SSR Host)"]
        BAC["TrainingArchitect.Client\n(Blazor WASM)"]
        CORE["TrainingArchitect.Core\n(Class Library)"]
        INFRA["TrainingArchitect.Infrastructure\n(Class Library)"]
    end

  subgraph GenAI["GenAI Layer"]
    FDRY["Microsoft Foundry Agent\n(Coaching Orchestration)"]
  end

  subgraph MCP["MCP Layer"]
    IMCP["Intervals MCP Server\n(prepare_week_data)"]
  end

  INTV["intervals.icu REST API"]

    BA --> BAC
    BA --> CORE
    BA --> INFRA
    BAC --> CORE
    INFRA --> CORE
  BA -. invokes .-> FDRY
  BA -. calls tool .-> IMCP
  IMCP -. fetches athlete data .-> INTV
  IMCP -. returns prepared week data .-> BA
  FDRY -. uses contracts from .-> CORE
```

---

## Training Architect — UI Shell

The repository includes a scaffolded front-end for an AI-powered cycling coaching feature
("Training Architect"). All orchestration, agent calls, auth flows, and MCP integration are
**intentionally left as stubs** with `// TODO:` markers pointing to the integration contract.

### Pages

| Route | Render mode | Description |
|---|---|---|
| `/coach` | `InteractiveWebAssembly` | Coaching panel; backed by `IChatService` |
| `/blog` | `InteractiveWebAssembly` | knowledge base with articles around training |
| `/faq` | Static SSR | Frequently asked questions as accordions; the Markdown source is edited by the owner at `/admin/faq` |

### Render-mode Strategy

```
Static SSR (default)
  └─ /training-plan  ← StreamRendering; IAuthContext resolved server-side
        └─ <PlanConfirmation rendermode="InteractiveWebAssembly" />
              Athlete can Accept / Adjust / Reject without a full page reload.
              Decision bubbles up via EventCallback → TODO: forward to agent.

InteractiveWebAssembly (minimal surface)
  ├─ /coach        ← IChatService scoped per WASM session
```

The WASM surface is kept minimal: only the two pages that require client-side reactivity
(`/coach`) run as full WASM circuits.

### Orchestration Plug-in Points

Replace each stub in `TrainingArchitect.Core/Services/` with the real implementation and
re-register it in `TrainingArchitect/Program.cs` (server) and
`TrainingArchitect.Client/Program.cs` (WASM).

| Interface | Stub | Integration point |
|---|---|---|
| `IChatService` | `StubChatService` | Invoke the Microsoft Foundry Agent and forward messages through the MCP server |
| `IAuthContext` | `StubAuthContext` | Read OIDC subject claim from `IHttpContextAccessor`; resolve `AthleteTier` from entitlement store — **never from client input** |

### Coaching Failure Diagnostics

Failed Foundry calls in `/api/coach/assess` return HTTP 502 Problem Details with a safe `detail` and a `diagnosticId`. The Coach page displays the message and diagnostic ID, not the raw SDK response or an HTML error page. Plan generation carries the same safe message and ID in its failed SSE progress event.

Search server logs or Application Insights traces for the displayed `DiagnosticId` (also the activity trace ID when available). The Foundry log records the configured agent/version, upstream HTTP `Status`, `RequestId`, error `Code`, `Param`, `Type`, exception type, and stack trace. An upstream HTTP 500 is distinct from the application's HTTP 502 response. Status `0` means no upstream HTTP status was available; unavailable or unsafe metadata is recorded as `unknown`.

Both `ClientResultException` and `RequestFailedException` are handled. Request IDs are taken from `x-request-id`, `x-ms-request-id`, or `apim-request-id` headers, then from supported error-body fields when retained by the SDK. Failure logs include `ExceptionDetails` (message, inner exceptions, and stack trace) and `ResponseBody` when available. Known prompt, athlete ID, and API key values are replaced with `[REDACTED]`, including their JSON-escaped forms. Other provider-supplied context may remain, so restrict access to these logs. Upstream timeouts are logged; caller-requested cancellations are not. This improves diagnosis but does not resolve upstream model failures.

### MCP Athlete Data Endpoint

The endpoint at `/api/athlete-data` now supports credential forwarding via headers and executes the MCP tool `prepare_week_data` server-side.

- Method: `GET`
- Route: `/api/athlete-data`
- Response: full athlete data payload (`DataRaw`, `DataParsed`, and metadata)

### Curated Dataset Endpoint

The curated dataset can be retrieved with a dedicated endpoint that returns only the parsed JSON payload.

- Method: `GET`
- Route: `/api/dataset`
- Response: parsed dataset JSON only (curated payload used by dataset consumers)

- Required request headers:
  - `X-Intervals-Athlete-Id`
  - `X-Intervals-Api-Key`
- Required server configuration in `src/TrainingArchitect/appsettings.json`, all set via `config.ps1` / `setup.ps1`:
  - `Mcp:AthleteData:Endpoint` (`__MCP_ATHLETE_DATA_ENDPOINT__`)
  - `Mcp:AthleteData:TimeoutSeconds` (`__MCP_ATHLETE_DATA_TIMEOUT_SECONDS__`, default `300`) — per tool-call
    deadline; MCP calls use a dedicated `HttpClient` without the 100 second default timeout, so this
    value is the effective limit
  - `Mcp:AthleteData:ConnectionTimeoutSeconds` (`__MCP_ATHLETE_DATA_CONNECTION_TIMEOUT_SECONDS__`, default `30`)
  - `Mcp:AthleteData:MaxRetryAttempts` (`__MCP_ATHLETE_DATA_MAX_RETRY_ATTEMPTS__`, default `2`) — retries for
    transient transport failures on read-only tool calls; `upload_week_plan` is never retried

Timeouts are reported as HTTP 504, transport failures as HTTP 502.

For local development, set real values with user-secrets instead of committing non-placeholder values.

### Dataset Quality Check Endpoint

Runs the deterministic data quality check (MCP tool `check_athlete_data`) on the curated dataset.
No training recommendations are made; the report lists the status per area (`OK` / `Warning` / `Missing`),
the overall rating (`Good` / `Partial` / `Limited`), a single suggested fix, and a plain-text report.
The Coach data-quality details display the `strength_untagged` check as **Strength tagging**,
including the suggested phase tag and affected activities. RPE/carbohydrate feedback
checks exclude `WeightTraining`; missing strength RPE or carbohydrate intake is not a finding.

- `GET /api/dataset/check` — fetches the current dataset and checks it in one call
- `POST /api/dataset/check` — checks the raw dataset JSON posted as request body (max. 512 KB)
- Both routes require the same credential headers as `/api/dataset`
- `GET /api/athlete-data?includeDataCheck=true` returns the athlete data together with the report (`dataCheck`, or `dataCheckError` if the check failed)

### New Core Models

| Model | Purpose |
|---|---|
| `ChatMessage` | Single message in the conversation (`User` / `Assistant` roles) |
| `TrainingPlan` | Weekly plan with ordered `PlannedWorkout` entries |
| `PlannedWorkout` | Day, title, type, duration, TSS, IF, zone, coaching description |
| `AthleteProfile` | Athlete ID, display name, `AthleteTier` (resolved server-side) |
| `AthleteSnapshot` | Current CTL / ATL / TSB and `FitnessPoint` history from intervals.icu |
| `PlanDecision` | Athlete's verdict on a proposed plan (`Accepted` / `AdjustmentRequested` / `Rejected`) |

---

## Architecture Decisions

### Render Modes

- **Static SSR** is the default render mode for all public pages (`/`, `/blog`, `/blog/{slug}`). This ensures fast initial load times and full SEO indexability without JavaScript requirements. All public pages include full SEO meta tags: title, description, Open Graph (`og:*`), article tags, and canonical URLs. Article detail pages use the article's own title and summary for dynamic meta tags.
- **InteractiveWebAssembly** is used for admin edit pages (`/admin/about`, `/admin/articleeditor/{id?}`, `/admin/legal`, `/admin/faq`) that require Syncfusion Grid and Rich Text Editor interactivity. These pages live in the `TrainingArchitect.Client` Blazor WebAssembly project and are served by the host server. Data is fetched via minimal API endpoints (`/api/about`, `/api/faq`, `/api/projects`, `/api/articles`) that require the `SiteAdmin` role.

### Owner-Only Editing

There is no separate admin user database. The site owner is identified by the **`SiteAdmin` App Role** assigned in the Entra ID Enterprise Application. The role is checked on every request server-side via `IOwnerService` — UI visibility alone is never relied upon.

Define the app role once in **Entra ID → App registrations → your app → App roles → Create app role** with these values:

- Display name: `Site Administrator`
- Allowed member types: `Users/Groups`
- Value: `SiteAdmin`
- Description: `Users in this group have admin rights.`
- Do you want to enable this app role?: `Yes`

```
User logs in via Entra ID
       ↓
App Role claims included in token
       ↓
IOwnerService.IsOwner() checks user.IsInRole("SiteAdmin")
       ↓
IsOwner cascaded as bool to all Blazor components
```

To grant access: **Entra ID → Enterprise Applications → your app → Users and groups → Add user/group → assign role `Site Administrator`**.

Important: the application authorization check uses the role **value** (`SiteAdmin`) in the token claim, not the display name.

### Observability

Application Insights is configured with a Log Analytics workspace backend.
Telemetry is collected automatically for:
- All HTTP requests (Static SSR and API endpoints)
- Dependency calls (Cosmos DB, Key Vault, Azure Storage)
- Exceptions and failed requests
- Performance metrics

The connection string is stored in App Service configuration
(`APPLICATIONINSIGHTS_CONNECTION_STRING`) — not a secret,
safe to store as an App Setting.

Locally, Application Insights telemetry is disabled by default
unless `APPLICATIONINSIGHTS_CONNECTION_STRING` is set in user-secrets.
`setup.ps1 -Secrets` (and `-All`) populates that value automatically from the Azure Application Insights resource referenced by `AppInsightsName` in `config.ps1`.

### Data Model

All data is stored in the Cosmos DB container configured by the deployment (`cosmosContainerName`) with a `type` field as logical partition:

| type | Description |
|---|---|
| `about` | Single document, id = `about` |
| `article` | One document per article, partition key = `article` |
| `faq` | Single document, id = `faq`; holds the Markdown source of the FAQ page |

---

## Project Structure

```
training-architect.slnx
infra/
├── main.bicep                      # Entry point — orchestrates all modules
├── main.bicepparam                 # Production parameter values
├── main.local.bicepparam           # Local parameter values (gitignored)
└── modules/
    ├── app-service.bicep           # App Service Plan + Linux Web App (.NET 10)
    ├── appinsights.bicep           # Application Insights + Log Analytics workspace
    ├── cosmos.bicep                # Cosmos DB account, database, container
    ├── cosmos-rbac.bicep           # Cosmos DB Built-in Data Contributor → Web App identity
    ├── custom-domain.bicep         # Apex + www hostname bindings
    ├── custom-domain-ssl.bicep     # Free managed SSL certificate for www subdomain
    ├── keyvault.bicep              # Key Vault
    ├── keyvault-rbac.bicep         # KV Certificate User + Secrets User → Web App identity
    ├── storage.bicep               # Storage Account + images blob container
    └── storage-rbac.bicep          # Storage Blob Data Contributor → Web App identity
src/
├── TrainingArchitect/             # Blazor Web App host (SSR + API)
│   ├── Components/
│   │   ├── Layout/             # NavMenu, MainLayout
│   │   └── Pages/              # Public pages (Static SSR)
│   ├── Endpoints/              # Minimal API endpoints for admin data
│   │   ├── AboutEndpoints.cs
│   │   ├── ArticleEndpoints.cs
│   ├── Models/
│   │   └── UserInfo.cs         # DTO for /api/user (auth state for WASM)
│   └── Program.cs
├── TrainingArchitect.Client/      # Blazor WebAssembly client (admin pages)
│   ├── Pages/Admin/            # Admin edit pages (InteractiveWebAssembly)
│   │   ├── AboutEditor.razor
│   │   ├── ArticleEditor.razor
│   ├── Services/
│   │   ├── ApiAuthenticationStateProvider.cs  # Calls /api/user
│   │   ├── HttpAboutRepository.cs
│   │   ├── HttpArticleRepository.cs
│   └── Program.cs
├── TrainingArchitect.Core/        # Domain layer (no infrastructure dependencies)
│   ├── Interfaces/
│   │   ├── IRepository.cs          # Generic base repository interface
│   │   ├── IArticleRepository.cs
│   │   ├── IAboutRepository.cs
│   │   └── IOwnerService.cs
│   ├── Models/
│   │   ├── CosmosDocument.cs       # Base class for all Cosmos DB documents
│   │   ├── Article.cs
│   │   ├── AboutContent.cs
│   │   └── ProfileLink.cs
│   └── Services/
│       └── OwnerService.cs
└── TrainingArchitect.Infrastructure/  # Data access layer (Cosmos DB)
    └── Repositories/
        ├── CosmosRepository.cs     # Generic base repository (Cosmos DB SDK)
        ├── ArticleRepository.cs
        └── AboutRepository.cs
```

Public pages use Static SSR and depend only on `Core` interfaces, served from Cosmos DB via `Infrastructure`. Admin pages run as WebAssembly in `TrainingArchitect.Client` and call the host server's minimal API endpoints — all protected by the `SiteAdmin` role.

---

## Initial Setup (once per project)

Before GitHub Actions can deploy infrastructure and code, a one-time manual setup is required to bootstrap the deployment identity and permissions.

### 1. Create Resource Groups
```bash
az group create \
  --name <app-resource-group-name> \
  --location <location>

az group create \
  --name <central-resource-group-name> \
  --location <location>
```

### 2. Create Deployment Service Principal

Use `Create-ServicePrincipalForDeployment.ps1` from [cloud-admin-toolkit](https://github.com/rbrands/cloud-admin-toolkit):
```powershell
.\Create-ServicePrincipalForDeployment.ps1 -ConfigName <project-name>
```
This script also assigns **Contributor** and **User Access Administrator** roles on the target resource group.

For this repository, infrastructure deployment runs at **subscription scope** and orchestrates resources across two resource groups (`app` and `central`) in one deployment.
Because of that, the deployment principal must be able to validate and execute deployments at `/subscriptions/<id>`.

> **Important (multi-RG/shared storage setup):**
> This deployment uses an **existing** Storage Account from the `central` resource group.
> Ensure the blob container `images` exists before first image upload.
> If it does not exist yet, create it manually:
>
> ```bash
> az storage container create \
>   --name images \
>   --account-name <storage-account-name> \
>   --auth-mode login
> ```

```powershell
# Optional: create/update the deployment principal using your toolkit script
.\Create-ServicePrincipalForDeployment.ps1 -ConfigName <project-name>

# Required for this repository's subscription-scope Bicep deployment
az role assignment create \
  --assignee-object-id <service-principal-object-id> \
  --assignee-principal-type ServicePrincipal \
  --role Contributor \
  --scope /subscriptions/<azure-subscription-id>
```

If the same principal creates RBAC assignments in deployment, assign **User Access Administrator** (or **Owner**) on the relevant scope as well.

### 3. Add OIDC Federated Credential

Use `Add-FederatedCredentialForGitHub.ps1` from [cloud-admin-toolkit](https://github.com/rbrands/cloud-admin-toolkit):
```powershell
.\Add-FederatedCredentialForGitHub.ps1 -ConfigName <project-name>
```

After this step no client secret is stored anywhere. OIDC handles authentication via GitHub's identity provider.

### 4. Create App Registration with Certificate

Use `Create-AppRegistrationWithCertificate.ps1` from [cloud-admin-toolkit](https://github.com/rbrands/cloud-admin-toolkit):
```powershell
.\Create-AppRegistrationWithCertificate.ps1 -ConfigName <project-name>
```

This creates the Entra ID App Registration for user authentication and generates a self-signed certificate.

After the script completes, copy the **Application (client) ID** from the output and set it in `config.ps1`:
```powershell
ClientId = "<application-client-id>"
```

Configure Redirect URIs in Entra ID:

- Azure Portal: Entra ID → App registrations → your app → Authentication → Add a platform → Web
- Add each environment URI that can receive sign-in callbacks:
  - `https://localhost:7001/signin-oidc`
  - `https://app-training-architect-dev.azurewebsites.net/signin-oidc`
  - `https://app-training-architect-staging.azurewebsites.net/signin-oidc`
  - `https://app-training-architect.azurewebsites.net/signin-oidc`
  - `https://training-architect.com/signin-oidc` (optional, custom domain)

Only keep URIs for environments you actually use. Unused redirect URIs should be removed.

### 5. Configure and Run Setup Script
```powershell
# Copy and fill in all values
cp config.example.ps1 config.ps1

# Set dotnet user-secrets, GitHub Secrets, and generate
# main.local.bicepparam in one step
.\setup.ps1 -All
```

`setup.ps1 -Secrets` also resolves the Application Insights connection string from the Azure App Insights resource named in `config.ps1` and stores it in local user-secrets as `APPLICATIONINSIGHTS_CONNECTION_STRING`.

When updating an existing `config.ps1`, add any new settings from `config.example.ps1` without replacing your existing values. In particular, the MCP transport settings are:

```powershell
McpAthleteDataTimeoutSeconds = "300"
McpAthleteDataConnectionTimeoutSeconds = "30"
McpAthleteDataMaxRetryAttempts = "2"
```

Place these entries inside the existing `$config` hashtable. Local secrets setup checks that all three are non-empty before changing secrets and stops on a failed secret write instead of reporting success.

#### 1Password references in `config.ps1`

Any configuration value can use a 1Password secret reference, for example:

```powershell
SyncfusionLicenseKey = "op://Development/Training Architect/Syncfusion License Key"
```

When a selected setup target uses that value, `setup.ps1` resolves the reference with `op read` before passing the value to user-secrets, GitHub Secrets, Key Vault, or the generated Bicep parameter file. Install and sign in to the 1Password CLI (`op`) before running setup. References for unrelated targets are not read, and a failed resolution stops setup without printing the secret value.

Minimum SEO-related config values in `config.ps1`:

- `SiteUrl = "https://www.example.com"`
- `Author = "__AUTHOR__"`

Foundry-related config values in `config.ps1`:

- `FoundryProjectEndpoint = "__FOUNDRY_PROJECT_ENDPOINT__"`
- `FoundryProjectAgentName = "__FOUNDRY_PROJECT_AGENT_NAME__"`

#### Switch the Foundry Agent

Use [setup.ps1](setup.ps1) to choose the production or staging agent independently of the deployed application. Both agents must exist in the same project configured by `FoundryProjectEndpoint`.

In the existing `$config` hashtable in [config.ps1](config.ps1), keep `FoundryProjectAgentName` as the production reference and add the optional staging reference:

```powershell
FoundryProjectStagingAgentName = "__FOUNDRY_PROJECT_STAGING_AGENT_NAME__"
```

Replace this placeholder with `training-architect-agent-staging`. Either reference can include `@version` to pin a published version, for example `training-architect-agent@30`. Without a version, the latest agent version is used. The staging key is required only when selecting `Staging` and is consumed by the setup script, not by the application.

Run these commands in PowerShell 7 from the repository root:

```powershell
./setup.ps1 -AgentTarget Local -ShowAgent
./setup.ps1 -AgentTarget Local -Agent Staging -WhatIf
./setup.ps1 -AgentTarget Local -Agent Staging
./setup.ps1 -AgentTarget Local -Agent Production
```

The switch changes only the host project's `FoundryProjectAgentName` user-secret, displays the previous reference, and verifies the new value by reading it back. `-ShowAgent` only displays the stored reference; `-WhatIf` previews the change without writing it. Local switching requires the .NET SDK but does not invoke Azure CLI or GitHub CLI, change the project endpoint, or update deployed settings. `Production` selects the configured production agent; it does not target a production deployment slot.

Restart the local host after switching. Environment variables, launch-profile settings, or command-line arguments can override user-secrets, so the stored reference is not necessarily the effective runtime value. The script warns when its current process has a `FoundryProjectAgentName` environment override.

Subsequent `-Secrets` or `-All` runs preserve an existing, non-placeholder local agent reference. They initialize the production reference only when the local value is missing, blank, or a placeholder. Use the explicit switch command to change it thereafter. Agent commands cannot be combined with the general setup flags. `-GitHub` and `-Bicep` continue using the production reference from the configuration.

For the existing Azure `staging` slot, use:

```powershell
./setup.ps1 -AgentTarget StagingSlot -ShowAgent
./setup.ps1 -AgentTarget StagingSlot -Agent Staging -WhatIf
./setup.ps1 -AgentTarget StagingSlot -Agent Staging
./setup.ps1 -AgentTarget StagingSlot -Agent Production
```

This requires an authenticated Azure CLI session and valid `SubscriptionId`, `AppResourceGroupName`, and `AppName` values in your configuration. The identity needs permission to read production and staging app settings, update staging app settings, and update the app's slot configuration names. The script verifies the configured slot, uses an explicit subscription on each call, and does not log in or change the global Azure account context. `-ShowAgent` displays the stored staging reference and its swap-protection status. `-WhatIf` performs validation reads but no writes.

Only the `staging` slot's `FoundryProjectAgentName` value is changed. Before selecting `Staging`, the script requires the production slot's stored agent reference to match `FoundryProjectAgentName` in your configuration. A mismatch aborts the operation without changing either slot. It marks the agent setting as slot-sticky, preserves existing sticky entries, and reads back the result and production reference. Sticky metadata applies across the app's slots; production's agent value is not written. The Bicep configuration also declares the agent setting sticky.

**Operational notes:** Updating app settings can restart the staging slot. Do not run the switcher concurrently with deployments or slot swaps. This is a temporary test selection: it stays with the slot during a swap, but an infrastructure deployment can reset it to the configured production agent. It does not promote an agent, change the project endpoint, or update GitHub Secrets. On a verification failure, inspect `-ShowAgent` and the slot settings before retrying or swapping; the script does not automatically roll back a completed write.

Run the isolated switcher regression tests with `pwsh -NoProfile -File tests/scripts/AgentSwitch.Tests.ps1` and the 1Password reference tests with `pwsh -NoProfile -File tests/scripts/ConfigReferences.Tests.ps1`. They use temporary configuration and simulated CLI commands, without accessing private configuration or Azure.

### 6. CI/CD flow (after first push)

```bash
git push origin main
```

Manual local infrastructure deployment (without GitHub Actions):

```bash
az deployment sub create \
  --name ta-local-$(date +%Y%m%d%H%M%S) \
  --location germanywestcentral \
  --template-file infra/main.bicep \
  --parameters infra/main.local.bicepparam
```

Important: pass the parameter file exactly as shown above (without `@` before the path).

deploy-infrastructure.yml creates:

- Key Vault
- Cosmos DB account, database, container
- RBAC assignments for the existing shared Storage Account
- App Service Plan + Web App
- All RBAC role assignments (Managed Identity)

For multi-resource-group installations with shared central resources, the `images` blob container must already exist in the shared Storage Account.

Application deployment flow:

- Pull request to `main` deploys app changes to slot `dev`.
- Push to `main` deploys app changes to slot `staging`.
- Production is promoted only via manual workflow `swap-staging-to-production.yml` (swap `staging` -> `production`).

This makes `staging` the only release source for `production`.

### 7. Upload Certificate to Key Vault (one-time manual step)

After the first infrastructure deployment, upload the certificate:
Azure Portal → <key-vault-name> → Certificates → Generate/Import → Import
→ Upload the .pem file generated by Create-AppRegistrationWithCertificate.ps1
→ Certificate name must match CERT_NAME in config.ps1

This is the only step that cannot be automated — storing the private key in CI/CD would defeat the purpose of using Key Vault.

### 7a. Set Key Vault Secrets

Assign the **Key Vault Secrets Officer** role to your account using `Set-KeyVaultRoleAssignment.ps1` from cloud-admin-toolkit, then run:

```powershell
.\setup.ps1 -KeyVault
```

Secrets stored in Key Vault:

| Secret name | Maps to config key |
|---|---|
| `Syncfusion--LicenseKey` | `Syncfusion:LicenseKey` |

> **Note:** Key Vault secret names use `--` as a separator, which Azure App Configuration maps to `:` in .NET configuration.

### 8. Trigger final deployment

After uploading the certificate, trigger a new deployment:
```bash
git commit --allow-empty -m "chore: trigger deployment after certificate upload"
git push origin main
```

The application is now fully deployed and operational.

---

> **What is manual vs automated:**
>
> | Step | How |
> |---|---|
> | Resource Group | Manual — az group create |
> | Service Principal + OIDC | cloud-admin-toolkit scripts |
> | App Registration + Certificate | cloud-admin-toolkit scripts |
> | All Azure resources (KV, Cosmos, Storage, App Service) | Bicep via GitHub Actions |
> | Certificate upload to Key Vault | Manual — one-time after first deployment |
> | Application deployment | GitHub Actions |
> | Configuration | setup.ps1 + config.ps1 |

## CI/CD

Two GitHub Actions workflows handle automated deployment:

| Workflow | Trigger | What it does |
|---|---|---|
| `deploy-app.yml` | PR to `main` or push to `main` when `src/**` changes | Builds the Blazor app and deploys by slot (`dev` for PRs, `staging` for `main` pushes) |
| `swap-staging-to-production.yml` | Manual (`workflow_dispatch`) | Runs pre-checks on `staging`, swaps `staging` to `production`, then runs post-checks on `production` |
| `deploy-infrastructure.yml` | Push to `main` when `infra/**` changes | Deploys Bicep templates to Azure |

Both workflows use **OIDC Federated Credentials** for authentication — no client secrets are stored in GitHub.

### Deployment Slots

The App Service is provisioned with two deployment slots:
- `dev`
- `staging`

Slot URLs:
- Dev: `https://<APP_NAME>-dev.azurewebsites.net`
- Staging: `https://<APP_NAME>-staging.azurewebsites.net`
- Production: `https://<APP_NAME>.azurewebsites.net` (or your custom domain)

Deployment and promotion flow (recommended):

```bash
# PR to main -> deploy to dev slot
# Push to main -> deploy to staging slot

# Promote staging -> production (manual approval point)
az webapp deployment slot swap \
  --resource-group <APP_RESOURCE_GROUP> \
  --name <APP_NAME> \
  --slot staging \
  --target-slot production
```

There is no `dev -> staging` swap in the standard flow.
`staging` is refreshed by direct deployment from `main`, and only `staging -> production` is swapped.

### Authentication Setup (OIDC)

1. Create a Service Principal using `Create-ServicePrincipalForDeployment.ps1` (see step 2 in [Initial Setup](#initial-setup-once-per-project))
2. Add a Federated Credential to the Service Principal:
   - **Issuer:** `https://token.actions.githubusercontent.com`
   - **Subject for pushes/manual runs on main:** `repo:{org}/{repo}:ref:refs/heads/main`
   - **Subject for PR deployments to dev:** `repo:{org}/{repo}:pull_request`
   - **Audiences:** `api://AzureADTokenExchange`

See: https://docs.github.com/en/actions/concepts/security/openid-connect

> **How OIDC authentication works in the workflows:**
> The `AZURE_CLIENT_ID` secret identifies *which* Service Principal to authenticate as.
> The Federated Credential on that Service Principal then tells Azure *which* GitHub repo and branch it trusts.
> OIDC replaces the **client secret** — instead of a password, GitHub issues a short-lived signed token that Azure verifies against the Federated Credential. No secret is ever stored.

Scripts for creating the service principal and configuring the federated credential are available in [rbrands/cloud-admin-toolkit](https://github.com/rbrands/cloud-admin-toolkit).

### Required GitHub Secrets

GitHub Actions secrets are set automatically by `setup.ps1 -GitHub` (see [Initial Setup](#initial-setup-once-per-project), step 6). The same command also configures the deployment values as Dependabot secrets for PR deployments. No manual configuration in the GitHub UI is needed.

Dependabot receives only these deployment secrets:

| Secret | Description |
|---|---|
| `AZURE_CLIENT_ID` | App ID of the deployment service principal |
| `TENANT_ID` | Entra ID Tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure Subscription ID |
| `APP_NAME` | Azure Web App name |
| `APP_RESOURCE_GROUP` | Resource group name for the App Service |

The following secrets are set:

| Secret | Description |
|---|---|
| `AZURE_CLIENT_ID` | App ID of the deployment service principal |
| `AZURE_SUBSCRIPTION_ID` | Azure Subscription ID |
| `APP_RESOURCE_GROUP` | Resource group name for the App Service |
| `AZURE_RESOURCE_GROUP` | Legacy alias for the App Service resource group |
| `APP_NAME` | Azure Web App name |
| `AZURE_WEBAPP_NAME` | Legacy alias for the Azure Web App name |
| `PLAN_NAME` | App Service Plan name |
| `COSMOS_ACCOUNT_NAME` | Cosmos DB account name |
| `COSMOS_DATABASE_ID` | Database name |
| `COSMOS_CONTAINER_NAME` | Container name |
| `KEY_VAULT_NAME` | Key Vault name |
| `CERT_NAME` | Certificate name in Key Vault |
| `CLIENT_ID` | App Registration Client ID |
| `TENANT_ID` | Entra ID Tenant ID |
| `STORAGE_ACCOUNT_NAME` | Azure Storage Account name |
| `APP_INSIGHTS_NAME` | Application Insights resource name |
| `LOG_ANALYTICS_NAME` | Log Analytics workspace name |
| `FOUNDRY_ACCOUNT_NAME` | Foundry account name used for Managed Identity RBAC assignment (`Foundry User`) |
| `SITE_URL` | Public site URL, e.g. `https://www.example.com` |
| `AUTHOR` | Global author name used for HTML metadata |
| `FOUNDRY_PROJECT_ENDPOINT` | Foundry project endpoint used by the coaching agent integration |
| `FOUNDRY_PROJECT_AGENT_NAME` | Foundry agent name used by the coaching agent integration |

> **Note:** `SYNCFUSION_LICENSE_KEY` is **not** a GitHub Secret. It is stored in Azure Key Vault and loaded at startup via `AddAzureKeyVault()`. Set it with `setup.ps1 -KeyVault`.

### Infrastructure Deployment Runbook (Quick Checklist)

Use this checklist before or during a failed `deploy-infrastructure.yml` run.

1. Confirm workflow context
  - `deploy-infrastructure.yml` deploys at **subscription scope** (`scope: subscription`).
  - Because of this, resource-group-only permissions are not sufficient.
2. Confirm OIDC identity is correct
  - `AZURE_CLIENT_ID`, `TENANT_ID`, and `AZURE_SUBSCRIPTION_ID` must point to the intended deployment service principal and subscription.
3. Confirm minimum RBAC for the deployment principal
  - Required at subscription scope: `Contributor`.
  - Required where RBAC assignments are created by IaC: `User Access Administrator` (or `Owner`) on the relevant scope.
4. Verify role assignments quickly

```bash
az role assignment list --all \
  --query "[?principalId=='<SERVICE_PRINCIPAL_OBJECT_ID>'].{role:roleDefinitionName,scope:scope}" \
  --output table
```

5. If missing, assign subscription-level Contributor

```bash
az role assignment create \
  --assignee-object-id <SERVICE_PRINCIPAL_OBJECT_ID> \
  --assignee-principal-type ServicePrincipal \
  --role Contributor \
  --scope /subscriptions/<AZURE_SUBSCRIPTION_ID>
```

6. Re-run workflow after RBAC propagation
  - Role assignments can take a short time to propagate.
  - Re-run `deploy-infrastructure.yml` after assignment.

#### Known Error Pattern

If GitHub Actions shows this error:

```text
AuthorizationFailed: ... does not have authorization to perform action
'Microsoft.Resources/deployments/validate/action' over scope '/subscriptions/...'
```

Then the deployment identity is missing effective subscription-scope permissions (or propagation is not complete yet).

### Deploying Infrastructure (Bicep)

Infrastructure is defined in `infra/main.bicep`.

**1. Generate the local parameter file** (if not already done via `setup.ps1 -Bicep`):

```powershell
.\setup.ps1 -Bicep
# Generates infra/main.local.bicepparam from config.ps1
```

**2. Deploy to Azure:**

```bash
az deployment sub create \
  --location <azure-region> \
  --template-file infra/main.bicep \
  --parameters infra/main.local.bicepparam
```

This deploys:
- Azure Cosmos DB account, database, and container
- Azure App Service Plan + Web App (.NET 10, Linux)
- All App Service configuration (Entra ID, Cosmos DB endpoint, Key Vault URL)
- Key Vault RBAC — **Key Vault Certificate User** and **Key Vault Secrets User** roles for the Web App Managed Identity
  - Certificate User: reads the authentication certificate
  - Secrets User: reads secrets via `AddAzureKeyVault()` at startup (e.g. `Syncfusion:LicenseKey`)
- Cosmos DB RBAC — **Built-in Data Contributor** role for the Web App Managed Identity

> **Note:** Local developer access is intentionally **not** assigned by Bicep. Assign your own Entra ID user only when needed via `az cosmosdb sql role assignment create` (see [Local Development](#local-development)).

> **Note:** The Key Vault is created automatically by the Bicep template. After the first deployment, upload the authentication certificate to Key Vault manually: **Azure Portal → kv-{name} → Certificates → Generate/Import**. The Key Vault URI is an output of the Bicep deployment and does not need to be configured separately.

### Legal Page

Before going live, fill in the placeholder values in [`src/TrainingArchitect/Components/Pages/Legal.razor`](src/TrainingArchitect/Components/Pages/Legal.razor):

- `__STREET_ADDRESS__` — Street and house number
- `__ZIP_CITY__` — Postal code and city
- `__CONTACT_EMAIL__` — Public contact email address

---

### Custom Domain (optional)

Custom domain support is built into the Bicep templates. When `customDomain` is non-empty, `main.bicep` deploys `modules/custom-domain.bicep`, which:

- Adds an apex hostname binding (ownership verification via A + TXT records)
- Adds a `www` hostname binding with a **free App Service managed certificate** (CNAME-based SSL)

The `www` subdomain gets full HTTPS. For the apex domain, redirect `example.com` → `https://www.example.com` at your DNS registrar (most registrars support this natively). This is the recommended pattern and avoids the complexity of apex domain certificates.

#### Step 1 — Configure DNS at your registrar

| Record type | Name | Value |
|---|---|---|
| `CNAME` | `www` | `<appName>.azurewebsites.net` |
| `TXT` | `asuid.www` | *(domain verification ID — see below)* |
| `A` | `@` (apex) | *(outbound IP of the App Service)* |
| `TXT` | `asuid` | *(domain verification ID — see below)* |

**Get the domain verification ID:**
```
Azure Portal → App Service → Custom domains → Custom domain verification ID
```

**Get the outbound IP address:**
```
Azure Portal → App Service → Properties → Outbound IP addresses (first entry)
```

> **DNS propagation:** Allow 5–30 minutes after adding records before deploying. The Bicep deployment will fail if Azure cannot resolve the domain.

#### Step 2 — Set `SiteUrl` to your custom domain in config.ps1

```powershell
SiteUrl = "https://www.example.com"  # or https://example.com
```

`main.bicep` derives the apex domain from `SiteUrl` automatically: non-`azurewebsites.net` URLs trigger the custom domain deployment.

#### Step 3 — Re-run setup to update secrets and bicepparam

```powershell
.\setup.ps1 -Bicep
```

#### Step 4 — Push to trigger deployment

```bash
git commit --allow-empty -m "chore: deploy custom domain"
git push origin main
```

`deploy-infrastructure.yml` passes `siteUrl=${{ secrets.SITE_URL }}` to Bicep.
`main.bicep` derives the apex domain from `siteUrl` and then the deployment:
1. Adds hostname bindings for apex and www
2. Issues a free managed certificate for `www.{apexDomain}` (CNAME validation)
3. Enables SNI SSL on the www binding via a nested deployment

#### After deployment

Add `https://www.{apexDomain}/signin-oidc` to the **Redirect URIs** in your Entra ID App Registration:
```
Azure Portal → App registrations → your app → Authentication → Add URI
```

#### Required GitHub Secret

No additional secret required — `SiteUrl` is already the single source of truth. The apex domain is derived from it automatically in Bicep.

---

## Local Development

### Prerequisites

**1. Trust the local HTTPS developer certificate** (once per machine):

```bash
dotnet dev-certs https --trust
```

Without this, the OIDC callback over HTTPS will fail with "Correlation failed" in the browser.

**2. Add the local redirect URI to the Entra ID App Registration:**

In the Azure Portal → **App registrations** → your app → **Authentication** → add:

```
https://localhost:7001/signin-oidc
```

**3. Log in with the Azure CLI** (once per session, needed for Key Vault certificate loading and Cosmos DB access via `DefaultAzureCredential`):

```bash
az login
```

**4. Assign your own user for local Cosmos DB data-plane access** (run when your user needs direct container access):

```powershell
# Load project config values
# Ensure config.ps1 exists and all __PLACEHOLDER__ values are replaced first
. .\config.ps1

# Resolve your Entra object ID and set the target scope to one container
$principalId = az ad signed-in-user show --query id -o tsv
$scope = "/dbs/$($config.CosmosDatabaseId)/colls/$($config.CosmosContainerName)"

# Optional but recommended when multiple subscriptions are available
az account set --subscription $config.SubscriptionId

# Cosmos DB Built-in Data Contributor (container-level)
az cosmosdb sql role assignment create `
  --account-name $config.CosmosAccountName `
  --resource-group $config.CentralResourceGroupName `
  --scope $scope `
  --principal-id $principalId `
  --role-definition-id "00000000-0000-0000-0000-000000000002"
```

This keeps local developer assignments explicit and prevents accidental overwrites across projects.

**5. Set local secrets** (once, see [Setup](#setup) above):

```powershell
Copy-Item config.example.ps1 config.ps1
# Edit config.ps1 and replace all __PLACEHOLDER__ values
.\setup.ps1 -Secrets
```

> **Note:** Key Vault is only used in production. Locally, all secrets are set via `dotnet user-secrets` — no Azure Key Vault connection is required during development.

### Running the app

Always use the `https` profile — the OIDC flow requires HTTPS for cookies to work correctly:

```bash
dotnet run --project src/TrainingArchitect --launch-profile https --urls https://localhost:7001
```

or
```bash
dotnet watch --project src/TrainingArchitect run --launch-profile https --urls https://localhost:7001
```

The host project in `src/TrainingArchitect` is the only supported startup target. The client project is loaded by the host and should not be started directly.

The app starts at `https://localhost:7001`.

> **Note:** Running with `--launch-profile http` (plain HTTP) will cause "Correlation failed" on the login callback because secure cookies cannot be set over HTTP.

---

## Versioning

This repository uses **Semantic Versioning** (`MAJOR.MINOR.PATCH`) and tracks releases in [CHANGELOG.md](CHANGELOG.md).

- Source of truth for release history: `CHANGELOG.md`
- Source of truth for runtime UI version display: `src/TrainingArchitect.Core/Models/ApplicationVersionInfo.cs`

When creating a new release:

1. Update `ApplicationVersionInfo.Current` with the new semantic version and release date.
2. Add a matching entry in `CHANGELOG.md` using the same version and date.

---

## License

MIT — see [LICENSE](LICENSE)
---

Maintained by  
**Robert Brands**  
Freelance IT Consultant | Solution Architect | Cloud Adoption & GenAI