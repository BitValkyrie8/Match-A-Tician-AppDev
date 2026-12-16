# Match-A-Tician

> **An independent, non-partisan voter-education tool for Philippine national elections.** Compare sourced candidate information, build a sample slate within ballot limits, and follow campaign promises after the election.

## Table of contents

- [Project overview and civic mission](#project-overview-and-civic-mission)
- [Core features and modules](#core-features-and-modules)
- [Architecture, tech stack, and project structure](#architecture-tech-stack-and-project-structure)
- [Getting started](#getting-started-local-setup-and-ef-core-migrations)
- [Roadmap and contribution workflow](#roadmap-contributor-workflow-and-definition-of-done)

## Project overview and civic mission

Voters face candidate platform claims scattered across websites and social media, long candidate lists that are hard to compare, strict ballot slot limits, and little structured follow-through once elected officials take office. Match-A-Tician organizes public, sourced information into a consistent research flow and gives voters practical tools to prepare and later track stated campaign promises.

The product is non-partisan by design: candidates receive equal layout weight; the application provides zero popularity rankings, zero match percentages, and zero endorsements. Voters make their own judgments using linked sources and verification dates. Public integrity labels describe the state of review in verified sources and are not findings or accusations by the application.

**Independence disclaimer:** Match-A-Tician is an independent voter-education tool and is not affiliated with COMELEC. Its sample ballots are for personal reference only. They are not official ballots, do not constitute voting instructions, and must not be represented as issued or approved by COMELEC.

The application is designed to comply with the Philippine Data Privacy Act of 2012 (RA 10173): collect only data needed for chosen features, explain how it is used, restrict access, and protect it through appropriate safeguards. Guest mode supports browsing and local/sample slate building without an account; signed-in voter mode supports account-linked slate persistence and private notes. Use essential-only cookies for security, authentication/session continuity, and core operation; do not use advertising or behavioral tracking cookies. Publish an appropriate privacy notice and retention/deletion process before collecting personal data in production.

## Core features and modules

### Candidate discovery and profiles

- Filter national candidates by seat: `President`, `Vice President`, or `Senator`.
- Filter by advocacy tags such as `Education`, `Economy`, `Healthcare`, `Anti-Corruption`, and `Digital Governance`.
- Search and sort the catalog using neutral, documented fields. Do not sort by popularity or inferred voter fit.
- Inspect a profile modal with biography, verified credentials, campaign promises, source links, verification dates, and public integrity docket labels.
- Supported integrity labels:
  - `Not yet reviewed`
  - `No recorded cases in verified sources`
  - `Dismissed or acquitted in official records`
- Display the review scope, source, and date beside integrity information; absence of a recorded case is not proof that no case exists.

### Swipe deck

- Use touch or mouse Pointer Events to swipe right (`Match`) or left (`Pass`).
- Keyboard shortcuts: `←` Pass, `→` Match, `Z` Undo, `I` Info.
- Provide visible button controls for all deck actions so use does not depend on swiping or a keyboard.
- Review passed candidates and restore a candidate to the undecided deck.
- Skip cards that already have a decision; undo the most recent supported decision without losing other slate data.

### 14-seat ballot builder and rules

The national slate has 14 total positions: exactly one `President`, exactly one `Vice President`, and up to 12 `Senators`. Enforce these limits on the server in `BallotRulesService`, with client feedback for a responsive experience.

- Show real-time slot counters for the two single seats and the 12 Senate seats.
- When a single-seat slot is occupied, or all 12 Senate slots are full, prompt for atomic replacement: the new selection replaces the existing pick only after the voter confirms. Never leave a partially replaced slate if an operation fails.
- Provide slate review before finalizing or exporting.
- Mark a slate `Draft` while one or more positions remain unfilled; mark it `Complete` when both single seats and all 12 Senate slots are filled. Completion means the sample slate is full, not that it is an official ballot or a recommendation.

### Sample ballot export and sharing

- Render a print-ready sample ballot with `@media print`, fitting a single A4 or Letter page when content permits. Include shaded selection ovals, a prominent `SAMPLE` watermark, and reference numbering.
- Support browser print / Save as PDF and PNG export, plus a clipboard text summary.
- Clearly repeat the personal-reference and non-COMELEC disclaimer on exported formats.
- **Phase 2 / opt-in:** share a slate through a read-only link such as `/s/{shareToken}`. Sharing must be explicitly enabled by the voter, use an unguessable token, and reveal no private account details, notes, or ratings.

### Post-election accountability and admin portal

- Use ASP.NET Core Identity roles `Voter` and `Admin`; protect restricted routes with authorization policies and return `403 Forbidden` for authenticated users lacking required access.
- Admins can toggle winners and activate accountability mode after the election.
- Track promises with `Pending`, `In Progress`, and `Fulfilled` states, evidence links, status dates, and change history. Validate links and dates server-side.
- Signed-in voters may save private ratings and notes. Keep them private to the author and exclude them from public share links and admin views unless a separately documented need and authorization exists.
- Provide admin catalog CRUD and repeatable initial data seeding, inquiry/correction handling, and an append-oriented `AuditLog` for material administrative changes.

## Architecture, tech stack, and project structure

### Stack and application layers

| Area | Intended implementation |
| --- | --- |
| Runtime and web | ASP.NET Core MVC on `.NET 10 LTS`, server-rendered Razor views with progressive client-side interactions |
| Business logic | Service layer: `BallotRulesService`, `MatchService`, `AccountabilityService` |
| Persistence | Entity Framework Core 10; SQL Server for deployment and SQL Server LocalDB for Windows development |
| Authentication | ASP.NET Core Identity with `Voter` and `Admin` roles and route/policy authorization |
| UI | Razor views and partials including `_CandidateCard` and `_ProfileModal`; responsive, mobile-first CSS and JavaScript |
| Tests | `MatchATician.Tests`, using xUnit for unit and service-level rule tests |

The attached HTML is a design/prototype reference for the intended experience and interaction patterns. It is a standalone client-side prototype; the .NET MVC, Identity, EF Core, persistence, and authorization architecture described here is the target application implementation. Treat requirements in the PRD and this README as product/build guidance; prototype behavior or sample content does not establish official candidate data or production-ready security.

### Suggested solution layout

```text
MatchATician/
├── Controllers/
│   ├── CandidatesController.cs
│   ├── BallotController.cs
│   ├── AccountabilityController.cs
│   └── Admin/                  # Restricted admin endpoints
├── Models/
│   ├── ApplicationUser.cs
│   ├── Position.cs
│   ├── Candidate.cs
│   ├── Platform.cs
│   ├── CandidatePlatform.cs
│   ├── Credential.cs
│   ├── Promise.cs
│   ├── Slate.cs
│   ├── SlatePick.cs
│   ├── SatisfactionNote.cs
│   └── AuditLog.cs
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── Migrations/
│   └── SeedData.cs
├── Services/
│   ├── BallotRulesService.cs
│   ├── MatchService.cs
│   └── AccountabilityService.cs
├── Views/
│   ├── Candidates/
│   ├── Ballot/
│   ├── Accountability/
│   ├── Admin/
│   └── Shared/
│       ├── _CandidateCard.cshtml
│       └── _ProfileModal.cshtml
├── wwwroot/
│   ├── css/
│   │   ├── site.css
│   │   ├── deck.css
│   │   └── print.css
│   └── js/
│       ├── deck.js
│       ├── api.js
│       ├── ballot.js
│       └── modal.js
└── MatchATician.Tests/
    ├── BallotRulesServiceTests.cs
    ├── MatchServiceTests.cs
    └── AccountabilityServiceTests.cs
```

This is a proposed logical layout; adapt filenames or split projects as the solution evolves. Keep HTTP concerns in controllers, validation and rules in services, persistence in `Data`, and presentation in views/partials. The requested asset names (`site.css`, `deck.css`, `print.css`, `deck.js`, `api.js`, `ballot.js`, `modal.js`) are shown under `wwwroot` by asset type.

### Core entities

| Entity | Purpose |
| --- | --- |
| `ApplicationUser` | Identity account, voter preferences, and ownership boundaries for private data |
| `Position` | National seat type and its allowed slate capacity |
| `Candidate` | Candidate identity, biography, party/affiliation where sourced, position, and winner state |
| `Platform` | Reusable advocacy topic/tag catalog |
| `CandidatePlatform` | Candidate-to-platform association, optionally with sourced detail |
| `Credential` | Candidate qualification or public credential with source and verification date |
| `Promise` | Sourced campaign commitment, accountability status, evidence, and status history |
| `Slate` | Voter's sample ballot composition, owner/guest key, lifecycle status, and optional share token metadata |
| `SlatePick` | A candidate selection for a position within a slate, with stable ordering/reference number |
| `SatisfactionNote` | Private voter rating or note associated with a candidate or promise |
| `AuditLog` | Actor, timestamp, action, and relevant before/after references for admin operations |

### Main routes and API endpoints

| Route | Intended purpose and access |
| --- | --- |
| `/Candidates` | Public candidate discovery and filters |
| `/Candidates/Profile/{id}` | Public candidate profile details for modal or full-page use |
| `/api/deck/decision` | Record a `Match` or `Pass` decision for the current voter/session |
| `/api/deck/undo` | Undo the latest eligible deck decision |
| `/Ballot` | View and edit the current sample slate |
| `/Ballot/Sample` | Print/export view with sample-only disclaimer |
| `/s/{shareToken}` | Read-only slate view; Phase 2 and opt-in |
| `/Accountability` | Signed-in voter accountability view when activated/available |
| `/api/accountability/note` | Create/update the authenticated voter's private note or rating |
| `/Admin/*` | Admin-only catalog, inquiry, winner, accountability, and audit operations; enforce role policy and `403` access protection |

Use antiforgery protection for cookie-authenticated state-changing MVC/API requests, validate all inputs on the server, and avoid exposing internal entities directly as API contracts.

## Getting started: local setup and EF Core migrations

### Prerequisites

- Install the `.NET 10 SDK` and verify with `dotnet --info`.
- On Windows, install SQL Server Express LocalDB and verify it is available with `sqllocaldb info`.
- Install the EF Core CLI tool if needed: `dotnet tool install --global dotnet-ef --version 10.*` (or update an existing tool with `dotnet tool update --global dotnet-ef --version 10.*`).
- Clone the repository and run commands from the solution directory containing the web project and test project.

### Configure a local connection string

Set `ConnectionStrings:DefaultConnection` in `appsettings.Development.json` (kept out of source control) or use .NET User Secrets. Never commit secrets, credentials, personal data, or local `.mdf` database files.

Example development configuration:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=MatchATicianDev;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```

Or initialize User Secrets and set the connection string without placing it in a tracked file:

```powershell
dotnet user-secrets init --project .\MatchATician
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=MatchATicianDev;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" --project .\MatchATician
```

Use environment-specific secrets or a managed secret store outside local development. Check `git status` and `.gitignore` before committing configuration changes.

### Apply migrations, seed, and run

```powershell
# Restore dependencies
dotnet restore

# Create the first migration if the repository does not already include one
dotnet ef migrations add InitialCreate --project .\MatchATician --startup-project .\MatchATician

# Apply migrations to the configured development database
dotnet ef database update --project .\MatchATician --startup-project .\MatchATician

# Seed repeatable starter data (prefer an idempotent startup seeder or documented command)
dotnet run --project .\MatchATician

# In another terminal, run the test suite
dotnet test .\MatchATician.Tests\MatchATician.Tests.csproj
```

If migrations already exist, skip `migrations add` and apply them with `database update`. Seeding should be deterministic and safe to run more than once. Do not treat placeholder or seed candidate data as official; label it clearly in the UI and remove or replace it when authoritative election data becomes available.

## Roadmap, contributor workflow, and definition of done

### MVP and Phase 2

| MVP | Phase 2 / later |
| --- | --- |
| Candidate catalog and sourced profiles; filters and search; swipe deck and undo; 14-seat ballot rules; draft/complete slate review; sample print/PDF and PNG export; identity roles; admin catalog and audit workflows; post-election promise tracking foundations | Opt-in read-only share links; richer source/import workflows; expanded accessibility and localization work; additional analytics that preserve non-partisan presentation and voter privacy |

Before official COMELEC candidate lists are published for the relevant election, use clearly labeled placeholder/seed candidates only for development and demonstrations. Do not imply that seed records are official, final, endorsed, or verified candidate filings. Provide source provenance and a visible “last verified” date for real records.

The 2028 national election is the planning horizon: build the pre-election discovery and ballot workflow first; prepare winner confirmation and accountability-mode operations around the election; then track promises during the post-election term. Do not activate public accountability conclusions until winners, source records, and status-update procedures have been reviewed and documented.

### Git and pull request conventions

- Protect `main`; merge through reviewed pull requests with required checks configured by the repository.
- Branch names: `feature/<area>-<short-name>` for new work and `fix/<name>` for corrections. Examples: `feature/ballot-slot-rules`, `fix/deck-undo-state`.
- Write imperative commits that reference the relevant requirement ID (FR ID), for example: `Enforce Senate ballot capacity (FR-12)`.
- Keep PRs focused. Describe the FR IDs addressed, user-visible behavior, data/privacy implications, and how the change was verified. Update docs and migrations when behavior or schema changes.

### Definition of Done

A feature or fix is done when all applicable criteria are met:

1. Its FR acceptance criteria are satisfied and the user-visible behavior is documented where needed.
2. The experience works from a `360px` viewport upward and interactive touch targets are at least `44px` where practical/required by the design criteria.
3. Critical rules, including seat limits, role checks, privacy boundaries, and state transitions, are enforced server-side; client validation is supplemental.
4. Relevant xUnit unit tests cover business rules and edge cases, including capacity/replacement and unauthorized access behavior where applicable.
5. No secrets or local database files are committed; migrations and seed behavior are reviewed for safe repeatability.
6. The pull request receives review and required CI checks pass before merge to protected `main`.
