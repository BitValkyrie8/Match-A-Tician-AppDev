# Match-A-Tician

> **An independent, non-partisan voter-education web application for Philippine national elections.**  
> Compare sourced candidate information, build a rule-compliant 14-seat sample ballot, export a print-ready copy, and track campaign promises after the election.

**Course:** COMP 019 — Applications Development and Emerging Technologies  
**Institution:** Polytechnic University of the Philippines — College of Computer and Information Sciences  
**Stack:** ASP.NET Core MVC (.NET 10 LTS) · Entity Framework Core 10 · SQL Server LocalDB · ASP.NET Core Identity · Bootstrap 5 · xUnit

---

## Table of Contents

- [Project Overview & Civic Mission](#project-overview--civic-mission)
- [Team & Contributors](#team--contributors)
- [Core Features & Completed Modules (MA–MG)](#core-features--completed-modules-mamg)
- [Architecture, Tech Stack & Actual Solution Layout](#architecture-tech-stack--actual-solution-layout)
- [Core Entities & Database Migrations](#core-entities--database-migrations)
- [Main Routes & API Endpoints](#main-routes--api-endpoints)
- [Screenshots](#screenshots)
- [Getting Started (Local Setup)](#getting-started-local-setup)
- [Testing & Quality Assurance](#testing--quality-assurance)
- [Git Workflow & Project Status](#git-workflow--project-status)

---

## Project Overview & Civic Mission

Voters often face candidate platform claims scattered across websites and social media, long candidate lists that are hard to compare, strict ballot slot limits, and little structured follow-through once elected officials take office. **Match-A-Tician** organizes public, sourced information into a consistent research flow and gives voters practical tools to prepare and later track stated campaign promises.

**Non-Partisan by Design:** Candidates receive equal layout weight with zero popularity rankings, zero match percentages, and zero endorsements. Voters make their own judgments using linked sources and verification dates.

> **Independence Disclaimer:** Match-A-Tician is an independent voter-education tool and is **not affiliated with COMELEC**. Its sample ballots are for personal reference only. They are not official ballots, do not constitute voting instructions, and must not be represented as issued or approved by COMELEC.

**Data Privacy (RA 10173):** The application collects only the data needed for chosen features, supports guest browsing without an account, restricts private notes and ratings to the owning voter, and uses essential-only cookies for authentication and session security.

---

## Team & Contributors

| Team Member | GitHub Handle | Primary Role | Key Contributions |
| :--- | :--- | :--- | :--- |
| Madera, Kyle Ashley B. | `@mkyleashley` | Backend Developer / Database Lead | Domain entities, `ApplicationDbContext`, migrations, `SeedData`, accountability backend, bulk import & `AuditLog`, account deletion |
| Coniendo, Ryza Claire J. | `@BitValkyrie8` | Scrum Master / Backend Developer | Solution & CI setup, `BallotRulesService` + xUnit tests, `/api/deck` & `/api/ballot` endpoints, shareable ballot tokens, repo management |
| Alberto, Hannah Mae V. | `@hannahmaeva` | Frontend Developer / QA Tester | Identity & responsive Bootstrap 5 layout, candidate directory, `_CandidateCard` & `_ProfileModal`, ballot review, Admin forms, QA |
| Rosalda, Yoshua Zedekiah V. | `@ihhyaKin` | Frontend Developer / Documentation | Pointer Events swipe deck (`deck.js`), live slot counters & 409 replace modal, `/Ballot/Sample` & `print.css`, final documentation |

---

## Core Features & Completed Modules (MA–MG)

All **7 modules (`MA`–`MG`)** and **20 pull requests (`#47`–`#66`)** are implemented and marked **Done** on the project board:

* **MA · Accounts, Foundation & Profile:** ASP.NET Core Identity with `Voter` and `Admin` roles, registration (with Terms & Privacy consent), login/admin login, `AccessDenied` (`403`) handling, mobile-first (`360px+`) Bootstrap 5 layout, and account/slate deletion.
* **MB · Candidate Discovery & Profile Modal:** Position tabs (`President`, `Vice President`, `Senator`), multi-select advocacy tag filtering, neutral search/sorting, and `_ProfileModal` showing biography, verified credentials, campaign promises, source links, and verification dates.
* **MC · Swipe Deck:** Pointer Events touch/mouse swiping plus accessible Match/Pass buttons and keyboard shortcuts (`←` Pass, `→` Match, `Z` Undo, `I` Info). Live persistence via `DeckApiController`, undo history, and passed-candidate review/re-match.
* **MD · Ballot Builder & Rules (1 / 1 / 12):** Server-side enforcement in `BallotRulesService` for exactly **1 President**, **1 Vice President**, and up to **12 Senators**, real-time slot counters, atomic replacement modal on `409 Conflict`, and `SlateStatus` (`Draft` / `Complete`).
* **ME · Sample Ballot & Sharing:** Print-ready sample ballot (`/Ballot/Sample`) formatted with `print.css` (`@media print`) featuring shaded ovals, a `SAMPLE` watermark, and one-page A4/Letter PDF export, plus opt-in read-only shareable links (`/s/{shareToken}`) with revocation.
* **MF · Post-Election Accountability:** Admin winner toggle (`IsWinner`), accountability mode activation, promise status tracking (`Pending`, `In Progress`, `Fulfilled`) with evidence links, and `/Accountability` dashboard with status filters.
* **MG · Administration & Seeding:** Idempotent `IdentitySeeder` and `SeedData` for starter roles and clearly labeled sample candidates, Admin candidate CRUD with soft delete, CSV/JSON bulk candidate import, and `AuditLog`.

---

## Architecture, Tech Stack & Actual Solution Layout

| Area | Implementation |
| :--- | :--- |
| **Runtime & Web** | ASP.NET Core MVC on `.NET 10 LTS` with Razor views and modular CSS/JS |
| **Business Logic** | `Services/BallotRulesService.cs` enforcing `1/1/12` ballot limits server-side |
| **Persistence** | Entity Framework Core 10 (Code-First) + SQL Server LocalDB (`MatchATicianDb`) |
| **Authentication** | ASP.NET Core Identity with `Voter` and `Admin` roles and `[ValidateAntiForgeryToken]` |
| **UI & Styling** | Bootstrap 5, responsive mobile-first CSS (`site.css`, `deck.css`, `print.css`, etc.), modular JS |
| **Tests** | `MatchATician.Tests` using xUnit (`BallotRulesServiceTests.cs`) |

```text
MatchATician/
├── Areas/Identity/Pages/
├── Controllers/
│   ├── AccountabilityController.cs
│   ├── AccountController.cs
│   ├── AdminController.cs
│   ├── BallotController.cs
│   ├── CandidatesController.cs
│   ├── DeckApiController.cs
│   ├── DeckController.cs
│   └── HomeController.cs
├── Data/
│   ├── Migrations/
│   │   ├── 00000000000000_CreateIdentitySchema.cs
│   │   ├── 20261121082414_InitialCreate.cs
│   │   ├── 20261204105740_AddDomainEntities.cs
│   │   ├── 20261205131700_AddSystemSettings.cs
│   │   ├── 20261205133501_AddPromiseEvidenceUrl.cs
│   │   ├── 20261213100000_AddCandidateCredentialsAndPromiseMet.cs
│   │   ├── 20261213110000_AddSlateStatus.cs
│   │   ├── 20261213141113_AddAuditLog.cs
│   │   ├── 20261213150015_AddSlateShareToken.cs
│   │   └── ApplicationDbContextModelSnapshot.cs
│   ├── ApplicationDbContext.cs
│   ├── IdentitySeeder.cs
│   └── SeedData.cs
├── Models/
│   ├── AuditLog.cs, Candidate.cs, CandidatePlatform.cs, Credential.cs
│   ├── Platform.cs, Position.cs, Promise.cs, PromiseStatus.cs
│   ├── Slate.cs, SlatePick.cs, SlateStatus.cs, SystemSetting.cs, VoterFeedback.cs
│   └── ViewModels & DTOs: AccountabilityViewModel.cs, AuthViewModels.cs,
│       ContactRequestViewModel.cs, DeckApiDtos.cs, ErrorViewModel.cs,
│       HomeDashboardViewModel.cs, SampleBallotViewModel.cs
├── Services/
│   └── BallotRulesService.cs
├── Views/
│   ├── Account/          # AccessDenied, AdminLogin, Login, Profile, Register
│   ├── Accountability/   # Index
│   ├── Admin/            # CreateCandidate, EditCandidate, Index
│   ├── Ballot/           # Sample, Shared
│   ├── Candidates/       # Directory
│   ├── Deck/             # Index
│   ├── Home/             # Contact, Cookies, Index, Methodology, Privacy, Terms
│   └── Shared/           # _CandidateCard, _CandidateDirectory, _Layout, _LoginPartial,
│                         # _ProfileModal, _ValidationScriptsPartial, Error
├── wwwroot/
│   ├── css/              # candidate-directory, deck, home-dashboard, mat-parity, print, site
│   ├── data/             # deck.mock.json
│   ├── js/               # api.js, candidate-directory.js, deck.js, site.js
│   └── lib/              # bootstrap, jquery, jquery-validation
├── appsettings.json
└── Program.cs

MatchATician.Tests/
└── BallotRulesServiceTests.cs
```

---

## Core Entities & Database Migrations

| Entity | Purpose |
| :--- | :--- |
| `Position` | National seat type (`President`, `Vice President`, `Senator`) and `MaxSlots` rule |
| `Candidate` | Candidate profile, party affiliation, biography, photo, `IsWinner`, and soft-delete state |
| `Platform` & `CandidatePlatform` | Reusable advocacy tags and many-to-many candidate associations |
| `Credential` | Candidate qualification or public record with source link and verification date |
| `Promise` & `PromiseStatus` | Campaign commitment with status (`Pending`, `In Progress`, `Fulfilled`) and evidence URL |
| `Slate`, `SlatePick` & `SlateStatus` | Voter's sample ballot, picks, `Draft`/`Complete` status, and optional `ShareToken` |
| `VoterFeedback` | Private voter satisfaction rating and note per candidate |
| `AuditLog` | Administrative action history for accountability and bulk imports |
| `SystemSetting` | Application-wide configuration toggles (e.g., Accountability Mode) |

---

## Main Routes & API Endpoints

| Route | Purpose & Access |
| :--- | :--- |
| `/` (`Home/Index`) | Landing page & dashboard; plus `Methodology`, `Privacy`, `Terms`, `Cookies`, `Contact` |
| `/Candidates` | Public candidate directory with position tabs, search, and advocacy tag filters |
| `/Deck` | Swipe deck interface (guest browsing supported; signed-in voters persist picks) |
| `/api/deck/decision` | `POST` — Record a `Match` or `Pass` decision (returns `409 Conflict` when slot is full) |
| `/Ballot/Sample` | Print-ready sample ballot with `SAMPLE` watermark and PDF export |
| `/Ballot/Shared` & `/s/{shareToken}` | Shared read-only ballot view (opt-in, revocable) |
| `/Accountability` | Post-election accountability dashboard with promise status filters |
| `/Admin` | Admin-only candidate CRUD, bulk import, and audit log (`403 Forbidden` for non-admins) |

---

## Screenshots

### Home Dashboard & Navigation
![Home Dashboard & Navigation](docs/screenshots/home-dashboard.png)

### Swipe Deck & Profile Modal
![Swipe Deck & Profile Modal](docs/screenshots/swipe-deck.png)

### Printable Sample Ballot (`print.css`)
![Printable Sample Ballot](docs/screenshots/sample-ballot.png)

### Accountability Dashboard / Admin CRUD
![Accountability Dashboard / Admin CRUD](docs/screenshots/accountability.png)

---

## Getting Started (Local Setup)

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --info`)
- SQL Server Express LocalDB (Windows) or SQL Server (`sqllocaldb info`)
- EF Core CLI tool if running commands from terminal:
  ```bash
  dotnet tool install --global dotnet-ef --version 10.*
  ```

### Configure Connection String
Set `ConnectionStrings:DefaultConnection` in `appsettings.Development.json` (excluded from Git) or using .NET User Secrets. Never commit secrets, credentials, or local `.mdf` files.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=MatchATicianDb;Trusted_Connection=True;MultipleActiveResultSets=true"
  }
}
```

### Restore, Apply Existing Migrations & Run
Migrations are **already included** in `MatchATician/Data/Migrations/`. You only need to apply them to create/update your local database:

```bash
# Restore NuGet packages
dotnet restore

# Apply existing EF Core migrations to your local SQL Server LocalDB
dotnet ef database update --project ./MatchATician --startup-project ./MatchATician

# Run the web application (IdentitySeeder & SeedData run automatically on startup)
dotnet run --project ./MatchATician
```

---

## Testing & Quality Assurance

Run the unit test suite (`MatchATician.Tests/BallotRulesServiceTests.cs`) from the solution root or via Visual Studio Test Explorer:

```bash
dotnet test ./MatchATician.Tests/MatchATician.Tests.csproj
```

---

## Git Workflow & Project Status

- **Repository:** `https://github.com/BitValkyrie8/Match-A-Tician-AppDev.git`
- **Branching:** `main` (stable), `develop` (integration), and short-lived feature/fix branches merged via reviewed Pull Requests (`#47`–`#66`). Merged head branches were deleted after merge to keep the branch list clean while preserving full commit history and reviews in **Closed Pull Requests** and **Insights → Network**.
- **Project Board Status:** **Match-A-Tician — Build (MA–MG)** — **100% Done** (`MA` 6/6, `MB` 5/5, `MC` 5/5, `MD` 5/5, `ME` 4/4, `MF` 3/3, `MG` 3/3).