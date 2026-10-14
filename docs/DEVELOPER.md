# SudokuBreaker – Internal Developer Guide

> **Audience:** developers and operators working on SudokuBreaker.
> **Related:** [README.md](../README.md) (public) · [ARCHITECTURE.md](ARCHITECTURE.md) (code walkthrough) · [Plans/](Plans/) (plans) · [AGENTS.md](../AGENTS.md) (AI agents)

---

## 1. Summary

SudokuBreaker is a .NET 10 solution that solves MeowBreaker puzzles. It has two parts:

- **SudokuBreaker.API**: an ASP.NET Core Web API (controllers). It owns solving, screenshot recognition and SQLite persistence.
- **SudokuBreaker.Web**: a Blazor Web App (Interactive Server). It is the user interface and calls the API over HTTP using a typed `HttpClient`.

The backend follows layered DDD: `Domain` ← `Application` ← `Infrastructure` ← `API`. The Web project does **not** reference any backend project. It has its own copies of the API models.

---

## 2. Tech stack

| Area | Technology | Version | Notes |
|---|---|---|---|
| Runtime / SDK | .NET | `net10.0` (SDK 10.0.401 used during development) | All projects target `net10.0`. Nullable and implicit usings are enabled. |
| Language | C# | 14 (SDK default) | |
| Solution format | `.slnx` | — | `SudokuBreaker.slnx`. Needs VS 2022 17.13+ / VS 2026 or the .NET 9+ CLI. |
| API | ASP.NET Core MVC controllers | 10.0 | `AddControllers` with `JsonStringEnumConverter`. |
| OpenAPI | `Microsoft.AspNetCore.OpenApi` | 10.0.12 | `/openapi/v1.json`, **Development only**. |
| Error contract | ProblemDetails + `IExceptionHandler` | built-in | `DomainExceptionHandler`, `ImageRecognitionExceptionHandler`. |
| ORM | EF Core SQLite (`Microsoft.EntityFrameworkCore.Sqlite`) | 10.0.12 | Applies migrations automatically at startup. |
| EF tooling | `Microsoft.EntityFrameworkCore.Design` | 10.0.12 | Referenced by the API project (startup project for migrations). |
| Imaging | `SixLabors.ImageSharp` | **3.1.12 (pinned)** | 4.x shows commercial-license build warnings. Do not upgrade without a license review. |
| UI | Blazor Web App, Interactive Server render mode | 10.0 | SignalR circuit. Bootstrap 5 (only `bootstrap.min.css` is shipped in `wwwroot/lib`). |
| JS interop | ES module `wwwroot/js/cropper.js` | — | Custom drag-to-crop. No third-party JS. |
| Containers | Docker multi-stage images + Docker Compose | — | `SudokuBreaker.API/Dockerfile`, `SudokuBreaker.Web/Dockerfile`, root `docker-compose.yml` (§6.6). |
| Tests | xUnit 2.9.3, xunit.runner.visualstudio 3.1.4, Microsoft.NET.Test.Sdk 17.14.1, coverlet.collector 6.0.4 | — | 4 test projects. |

No other third-party runtime packages are used. The Domain project has **no package references at all**.

---

## 3. Repository layout

```
SudokuBreaker/
├─ SudokuBreaker.slnx
├─ SudokuBreaker.Domain/          # pure model + solver (no dependencies)
├─ SudokuBreaker.Application/     # use cases, DTOs, ports
├─ SudokuBreaker.Infrastructure/  # EF Core SQLite + ImageSharp recognizer
├─ SudokuBreaker.API/             # HTTP adapter (project file: SudokuBreaker.Api.csproj)
│   ├─ Dockerfile
│   └─ SudokuBreaker.API.http     # manual request samples
├─ SudokuBreaker.Web/             # Blazor UI (+ Dockerfile)
├─ tests/
│   ├─ SudokuBreaker.Domain.Tests/
│   ├─ SudokuBreaker.Application.Tests/
│   ├─ SudokuBreaker.Infrastructure.Tests/   (Fixtures/ optional real screenshots)
│   └─ SudokuBreaker.Web.Tests/
├─ docs/                          # DEVELOPER.md, ARCHITECTURE.md, Plans/
├─ docker-compose.yml             # API + Web + SQLite volume
├─ README.md
└─ AGENTS.md
```

---

## 4. Assumptions

These shape the design. Changing any of them affects several parts of the code.

1. **Rules:** a standard MeowBreaker board has N regions, one cat per row, column and region, and cats may not touch in any of the 8 directions.
2. **Board size:** 5 ≤ N ≤ 12 (`Board.MinSize`/`MaxSize`, `GridDetector`, `BoardEditor`).
3. **Region IDs** are any non-negative integers with exactly N distinct values. They are **renumbered by first appearance** for fingerprints and recognition output.
4. **Marks:** `Cat` and `Crossed` are hints the user already placed. They are only used when `RespectPlacedMarks = true`. Otherwise they are dropped before fingerprinting and storage.
5. **One solution is enough.** The solver returns the first valid placement and does not check that it is unique.
6. **Deduplication:** a puzzle is identified by the SHA-256 of its canonical layout plus any respected marks. One row is stored per fingerprint, enforced by a unique index.
7. **Recognition only suggests a board.** Results are never stored. The user confirms them in the editor before solving.
8. **Screenshot style:** flat pastel cells on a light background, with dark/white cat icons and dark crosses. Detection thresholds are tuned for this look.
9. **Single-user / trusted environment:** there is no authentication, authorization, rate limiting or multi-tenancy.
10. **Crop coordinates are always in source-image pixels**, end to end (JS → Web → API → recognizer). The recognizer scales them internally if it downsamples the image.

---

## 5. Requirements

### To build and run locally
- **.NET 10 SDK** (`dotnet --version` ≥ 10.0.100).
- **One of:** Visual Studio 2026 / 2022 17.13+ (for `.slnx`), VS Code + C# Dev Kit, or just the CLI.
- **Free ports:** 5232 (API http), 7000 (API https), 5244 (Web http), 7001 (Web https).
- **Optional:** HTTPS dev certificate (`dotnet dev-certs https --trust`) if you use the `https` profiles.
- **Optional:** Docker Desktop (or Docker Engine with Compose v2), to run the whole stack in containers (§6.6).

No database server is needed. SQLite is embedded, and the file is created on first start.

### Configuration

**API** (`SudokuBreaker.API/appsettings.json`):

| Key | Default | Purpose |
|---|---|---|
| `ConnectionStrings:SudokuBreaker` | `Data Source=sudokubreaker.db` | SQLite file, relative to the **working directory**. Startup throws if it is missing. |
| `Cors:AllowedOrigins` | `["https://localhost:7001","http://localhost:5244"]` | Browser origins allowed to call the API. |
| `Solvers:Default` | `backtracking-mrv` | Algorithm used when a solve request has no `algorithm`. Must be enabled. |
| `Solvers:Enabled` | `["backtracking-mrv","row-by-row"]` | Algorithms offered by `GET api/puzzles/algorithms` and accepted by solve. Empty = all registered. Unknown ids fail at startup. |
| `Logging:*`, `AllowedHosts` | template defaults | |

**Web** (`SudokuBreaker.Web/appsettings.json`):

| Key | Default | Purpose |
|---|---|---|
| `Api:BaseUrl` | `http://localhost:5232/` | API base address used by `PuzzleApiClient`. **Keep the trailing slash.** Startup throws if it is missing. |

Every key can be overridden with environment variables using `__` as the separator, e.g. `ConnectionStrings__SudokuBreaker`, `Cors__AllowedOrigins__0`, `Api__BaseUrl`.

> **About CORS:** in the current design the browser never calls the API directly. The Blazor Server process calls it from the server side. CORS only matters if you add a browser client (e.g. WebAssembly) or call the API from another site.

---

## 6. Running locally

### 6.1 CLI

```powershell
cd C:\path\to\SudokuBreaker
dotnet restore SudokuBreaker.slnx
dotnet build   SudokuBreaker.slnx

# Terminal 1 – API (http://localhost:5232)
dotnet run --project SudokuBreaker.API --launch-profile http

# Terminal 2 – Web (http://localhost:5244)
dotnet run --project SudokuBreaker.Web --launch-profile http
```

Open http://localhost:5244. With the `https` profiles, the API runs on https://localhost:7000 + http://localhost:5232 and the Web app on https://localhost:7001 + http://localhost:5244.

### 6.2 Visual Studio
1. Solution → **Configure Startup Projects…** → **Multiple startup projects**.
2. `SudokuBreaker.API` → Start (profile `http` or `https`), `SudokuBreaker.Web` → Start. Put the API first.
3. Press **F5**. The browser opens on the Web app.

### 6.3 Smoke checks

```powershell
# API alive + history (empty list on a new DB)
curl.exe http://localhost:5232/api/puzzles/history
# Solver trace for a stored puzzle (used by the Simulate page)
curl.exe http://localhost:5232/api/puzzles/<id>/trace
# OpenAPI document (Development only)
curl.exe http://localhost:5232/openapi/v1.json
# Screenshot analysis
curl.exe -F "image=@C:\path\shot.png;type=image/png" http://localhost:5232/api/puzzles/analyze
```

You can also use `SudokuBreaker.API/SudokuBreaker.API.http` in Visual Studio. It has samples for level 337, marks, conflicting marks (400), unsolvable (422), history and by-id requests.

### 6.4 Database
- The file `sudokubreaker.db` (plus `-shm`/`-wal`) is created in the API **working directory**. With `dotnet run --project` that is the API project folder.
- `*.db`, `*.db-shm` and `*.db-wal` are git-ignored.
- **Reset:** stop the API and delete the `.db*` files. They are recreated on the next start.
- Solver traces live in `PuzzleTraces` (migration `AddPuzzleTraces`). Only non-deterministic solvers store traces, written in the background by `TraceWriterService`; current solvers are deterministic, so their traces are regenerated on demand and the table stays empty.
- **Add a migration:**
  ```powershell
  dotnet tool install --global dotnet-ef   # once
  dotnet ef migrations add <Name> --project SudokuBreaker.Infrastructure --startup-project SudokuBreaker.API --output-dir Persistence/Migrations
  ```
  Migrations are applied automatically at API startup (`MigrateDatabaseAsync`).

### 6.5 Tests

```powershell
dotnet test SudokuBreaker.slnx
```

Expected: **217 tests**, all passing (Domain 101 · Application 52 · Web 40 · Infrastructure 24).

Optional: copy a real level-337 screenshot to `tests/SudokuBreaker.Infrastructure.Tests/Fixtures/level337.png` (or `.jpg`) to turn on the real-image recognition test. Without it, that test passes without asserting anything.

### 6.6 Docker Compose

```powershell
docker compose up --build -d     # build and start API + Web
docker compose logs -f           # follow logs
docker compose down              # stop (keeps the database volume)
docker compose down -v           # stop and delete the database volume
```

Open http://localhost:5244. The API is also published on http://localhost:5232 for curl, the `.http` file and smoke checks.

| Service | Image / Dockerfile | Container port | Host port (default) | Notes |
|---|---|---|---|---|
| `api` | `SudokuBreaker.API/Dockerfile` | 8080 | `${API_PORT:-5232}` | SQLite at `/app/data/sudokubreaker.db` in the named volume `sudokubreaker-data`. Migrations run at startup. |
| `web` | `SudokuBreaker.Web/Dockerfile` | 8080 | `${WEB_PORT:-5244}` | `Api__BaseUrl=http://api:8080/` (Compose network). Starts after `api`. |

- SQLite is embedded, so there is no separate database container. The volume is the only stateful dependency.
- Both containers run as the non-root `app` user and listen on HTTP only. Put a TLS-terminating reverse proxy in front for public use (§7.4).
- `ASPNETCORE_ENVIRONMENT` defaults to `Production`, so the OpenAPI document is not mapped. Run `$env:ASPNETCORE_ENVIRONMENT="Development"; docker compose up -d` to enable it.
- Change host ports with `$env:WEB_PORT=8080; $env:API_PORT=8081; docker compose up -d`, or put them in a `.env` file next to `docker-compose.yml`.
- Single images: `docker build -f SudokuBreaker.API/Dockerfile -t sudokubreaker-api .` (the build context is always the repo root).

---

## 7. Running on a server

### 7.1 Topology

```
Browser ──HTTPS/WebSocket──► SudokuBreaker.Web (Blazor Server) ──HTTP──► SudokuBreaker.API ──► SQLite file
```

- The Web app needs **WebSockets** (SignalR). Enable them on the host and reverse proxy, and use sticky sessions if you run more than one instance.
- The API can be internal-only (not exposed to the internet), because only the Web server calls it.

### 7.2 Publish

```powershell
dotnet publish SudokuBreaker.API -c Release -o out/api
dotnet publish SudokuBreaker.Web -c Release -o out/web
```

Run with:

```powershell
# API
$env:ASPNETCORE_ENVIRONMENT="Production"
$env:ASPNETCORE_URLS="http://0.0.0.0:5232"
$env:ConnectionStrings__SudokuBreaker="Data Source=/var/lib/sudokubreaker/sudokubreaker.db"
dotnet out/api/SudokuBreaker.Api.dll

# Web
$env:ASPNETCORE_URLS="http://0.0.0.0:5244"
$env:Api__BaseUrl="http://api-host:5232/"
dotnet out/web/SudokuBreaker.Web.dll
```

> The API assembly is **`SudokuBreaker.Api.dll`** (lower-case "pi"). The project file is `SudokuBreaker.Api.csproj`, even though the folder is `SudokuBreaker.API`.

### 7.3 Hosting options
- **IIS:** install the ASP.NET Core Hosting Bundle for .NET 10, create two sites/app pools, enable the WebSocket Protocol feature for the Web site, and give the API app pool identity write access to the SQLite folder.
- **Linux + systemd + Nginx/YARP:** run each app as a service behind a reverse proxy, and forward `Upgrade`/`Connection` headers for the Web app.
- **Azure App Service:** two apps (or the API as an internal app). Turn on WebSockets and ARR affinity for the Web app. Put SQLite on persistent storage (`/home`), or move to a server database (see §9).
- **Containers:** use the two Dockerfiles or `docker-compose.yml` (§6.6). Mount persistent storage at `/app/data` for the API, and keep the API on the internal network.

### 7.4 Reverse proxy notes
- Behind TLS-terminating proxies, add `ForwardedHeaders` middleware so `UseHttpsRedirection`/HSTS work correctly. It is **not configured yet**.
- Both apps call `UseHttpsRedirection()`. Without an HTTPS endpoint they log *"Failed to determine the https port for redirect."* This is harmless, but configure `ASPNETCORE_HTTPS_PORT` or a forwarded proto.

### 7.5 Sharing a local run with Cloudflare Tunnel

Use this for short demos only. The app has no authentication or rate limiting, so anyone with the URL can upload images and write to the SQLite database.

```powershell
winget install --id Cloudflare.cloudflared
dotnet run --project SudokuBreaker.API --launch-profile http   # terminal 1
dotnet run --project SudokuBreaker.Web --launch-profile http   # terminal 2
cloudflared tunnel --url http://localhost:5244                 # terminal 3
```

- The tunnel prints a random `https://<words>.trycloudflare.com` URL that changes on every restart.
- Tunnel **only the Web app** (`:5244`). Blazor Server calls the API from the server, so the API (`:5232`) stays on localhost. Never expose it.
- Blazor Server needs WebSockets; Cloudflare Tunnel supports them. `AllowedHosts` is `*` in both apps, so no host change is needed.
- With `docker compose up` the Web port is the same (`:5244`).
- For a stable hostname use a named tunnel (`cloudflared tunnel login`, `create`, `route dns`, `run --url http://localhost:5244 <name>`) and put Cloudflare Access (login) in front of it.

---

## 8. Known issues

| # | Issue | Impact | Workaround / fix |
|---|---|---|---|
| 1 | Many recent files are **not committed** (screenshot recognition, Web UI, new tests). | Work could be lost. | Review and commit on `develop`. |
| 2 | Board painting uses **mouse** events (`onmousedown`/`onmouseenter`). | Drag painting does not work on touch devices. | Switch to pointer events. |
| 3 | Recognition is tested only with **generated** screenshots (`ScreenshotBuilder`). | Thresholds may need tuning for real devices, themes or compression. | Add real screenshots to `Fixtures/` and adjust `MarkClassifier`/`BoardLocator` constants. |
| 4 | Cat detection (`MarkClassifier`) depends on fixed brightness thresholds. | Unusual cat skins or effects (e.g. the golden fish animation) can be misread. | Check suggestions before solving, and tune the thresholds. |
| 5 | `UseHttpsRedirection` warning on `http` profiles. | Log noise only. | Use the `https` profile or configure the HTTPS port. |
| 6 | The SQLite path is relative to the working directory. | The DB lands in different folders depending on how the API is launched. | Use an absolute path in production. |
| 7 | The solver has no timeout other than request cancellation. | Very hard 12×12 inputs could use a lot of CPU. | Add a time budget or `CancellationTokenSource` with a timeout in `SolvePuzzleHandler`. |

---

## 9. Limitations to resolve before production

**Security**
- [ ] **No authentication or authorization.** Anyone can solve, analyze and read the whole history. Add auth (Entra ID / cookies) or at least network isolation for the API.
- [ ] **No rate limiting.** `/analyze` decodes images up to 10 MB / 40 MP and is CPU-heavy. Add `AddRateLimiter` and request timeouts.
- [ ] The API is reachable directly if exposed. Keep it on a private network, or require an API key between Web and API.
- [ ] Review the CORS origins for the real domain(s), or remove CORS if it is not needed.
- [ ] Add `ForwardedHeaders`, HSTS settings and security headers (CSP, X-Content-Type-Options).
- [ ] Antiforgery is enabled for Blazor. Make sure any future form posts keep it.

**Data**
- [ ] SQLite allows a **single writer** and keeps its data in a local file. It is unsuitable for multiple API instances or ephemeral containers. Move to SQL Server/PostgreSQL, or mount persistent storage and run a single instance.
- [ ] No backups or retention policy. History grows without limit.
- [ ] Applying migrations automatically at startup is risky with several instances or restricted DB permissions. Move migrations to a deployment step.

**Reliability and operations**
- [ ] No health checks (`/health`). Add `AddHealthChecks` (including a DB check) to both apps.
- [ ] No structured logging, metrics or tracing. Add OpenTelemetry / Application Insights.
- [ ] The Web → API `HttpClient` has no resilience. Add `Microsoft.Extensions.Http.Resilience` (retry, timeout, circuit breaker).
- [ ] No solver time budget (see known issue 7).
- [ ] Blazor Server needs sticky sessions and WebSockets when scaled out. Consider Azure SignalR Service.
- [ ] There is no CI pipeline yet. Add build + test + publish (GitHub Actions).

**Product**
- [ ] Recognition accuracy has not been validated on a real-screenshot corpus.
- [ ] Touch support for the editor.
- [ ] No localization. The UI is English only.

---

## 10. Development conventions

- **Layer rules:** Domain references nothing. Application references Domain. Infrastructure references Application. API references Application + Infrastructure. Web references **no** backend project. Keep it that way.
- **Domain is package-free.** Put no EF, JSON or imaging types in Domain.
- **Validate in constructors and factories** (`Board`, `PlacedMarks.EnsureValidFor`, `Solution.Create`, `Puzzle.Create`). Invalid state should be impossible to construct.
- **Errors:** throw `DomainException` subclasses for rule violations; they map to **400**. Throw `ImageRecognitionException` for unreadable screenshots; it maps to **422**. An unsolvable puzzle is **not** an exception: it is returned with **422** and `status: "Unsolvable"`.
- **Time:** inject `TimeProvider`. Never call `DateTime.Now` in handlers.
- **Handlers** are plain classes registered in `AddApplication()`. There is no MediatR.
- **Image pinning:** keep ImageSharp on 3.1.x.
- **Code style:** file-scoped namespaces are **not** used. The existing files use block namespaces. Some files use tabs (API, Infrastructure DI) and others spaces; match the file you edit. Add XML doc comments on public types and members, as existing code does.
- **UI theme:** all shared colors, radii, shadows and motion live as `--sb-*` custom properties in `SudokuBreaker.Web/wwwroot/app.css` (region colors are `--sb-region-0..11`, read through `RegionPalette.CssColorOf`). Use these tokens instead of hard-coded colors. The board is flat (2D, no shadows). Labels, buttons and other UI text are not selectable. Layouts must work from 320 px wide phones upward; hover effects go inside `@media (hover: hover)`. The solution reveal replays whenever `BoardEditor.SolutionVersion` changes, and `prefers-reduced-motion` turns animations off globally.
- **Branching:** work on `develop`.
- **Before pushing:** `dotnet build SudokuBreaker.slnx` with 0 warnings, and `dotnet test SudokuBreaker.slnx` all green.

---

## 11. Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| Build error MSB3027/MSB3021 "file is locked by SudokuBreaker.Api / SudokuBreaker.Web" | The apps are still running. | Stop the running API/Web processes (or the debug session), then rebuild. |
| Web shows "Cannot reach the API" | The API is not running, or `Api:BaseUrl` is wrong. | Start the API and check the port and trailing slash. |
| `InvalidOperationException: Connection string 'SudokuBreaker' is not configured` | Config is missing. | Set `ConnectionStrings__SudokuBreaker`. |
| `Configuration value 'Api:BaseUrl' is missing` | Web config is missing. | Set `Api__BaseUrl`. |
| `/analyze` returns 415 | Wrong MIME type in the multipart part. | Send `image/png`, `image/jpeg`, `image/webp`, `image/bmp` or `image/gif`. |
| `/analyze` returns 422 "No MeowBreaker board was found" | Detection failed. | Use a manual crop (`cropX/Y/Width/Height`). |
| Wrong N or merged colors | Low contrast or similar colors. | Use a manual crop, then fix the regions in the editor. |
| Solve returns 400 with `conflictingCells` | Your given cats break a rule. | Remove or move the highlighted cats. |
| UI reconnect banner | The SignalR circuit was lost (server restart or proxy without WebSockets). | Enable WebSockets and sticky sessions. |
