# SudokuBreaker – MeowBreaker Solver 🐱

[![CI](https://github.com/AhmedAbdElbary/SudokuBreaker/actions/workflows/ci.yml/badge.svg)](https://github.com/AhmedAbdElbary/SudokuBreaker/actions/workflows/ci.yml)
[![Live Demo](https://img.shields.io/badge/demo-GitHub%20Pages-blueviolet?logo=github)](https://ahmedabdelbary.github.io/SudokuBreaker/)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

SudokuBreaker solves **MeowBreaker** puzzles, the cat-placement game. You can paint the board by hand or upload a screenshot of the game. The app reads the colored regions and any cats or crosses already on the board, then shows you a valid solution and lets you replay the solver's search step by step.

> **Try it live:** [ahmedabdelbary.github.io/SudokuBreaker](https://ahmedabdelbary.github.io/SudokuBreaker/) — runs 100% in your browser via **Blazor WebAssembly** (solvers, step-by-step simulation, screenshot recognition, and browser `localStorage` history, with no backend required).

---

## Architecture

SudokuBreaker follows **Domain-Driven Design (DDD)** in .NET 10 and supports two deployment modes sharing the exact same domain solvers and Blazor UI:

```mermaid
flowchart LR
    subgraph FullStack["Full-Stack Mode (Docker / Local)"]
        Web["SudokuBreaker.Web<br/>(Blazor Server)"] -->|HTTP| API["SudokuBreaker.API"]
        API --> Infra["SudokuBreaker.Infrastructure<br/>(EF Core SQLite)"]
    end
    subgraph Pages["GitHub Pages (100% Browser)"]
        Wasm["SudokuBreaker.Wasm<br/>(Blazor WebAssembly)"] -->|localStorage| Browser[(Browser Storage)]
    end
    Web --> Shared["SudokuBreaker.Web.Shared<br/>(Razor Class Library UI)"]
    Wasm --> Shared
    Wasm --> App["SudokuBreaker.Application"]
    Wasm --> Img["SudokuBreaker.ImageProcessing<br/>(ImageSharp)"]
    Infra --> App
    Infra --> Img
    App --> Domain["SudokuBreaker.Domain<br/>(Pure .NET 10 Solvers)"]
```

---

## Why this project exists

MeowBreaker levels get hard quickly. Bigger boards and odd-shaped regions can leave you stuck on one level for a long time. SudokuBreaker was built to:

- **Get you unstuck.** See a correct cat placement for any level instantly.
- **Check your progress.** Ask it to keep the cats and crosses you already placed. It tells you if your partial game can still be finished.
- **Save typing.** Upload a screenshot instead of copying the board cell by cell.
- **Show a clean design.** It is also a reference project for Domain-Driven Design in .NET 10, ASP.NET Core and Blazor.

---

## The game rules

A MeowBreaker board is an **N × N** grid (5 ≤ N ≤ 12) split into **N colored regions**. Place exactly **N cats** so that:

1. **One cat per color.** Each colored region has exactly one cat.
2. **One cat per row and per column.**
3. **Cats cannot touch.** No two cats can be next to each other, including diagonally.

A **cross (✕)** marks a cell where you decided no cat can go.

---

## Features

| Feature | Description |
|---|---|
| Board editor | Pick a board size from 5 to 12, then paint regions with the game's colors. |
| Cats and crosses | Place 🐱 and ✕ on the board, the same way you do in the game. |
| Respect my marks | Optionally require the solution to keep your cats and avoid your crosses. |
| Screenshot import | Upload a PNG, JPEG, WebP, BMP or GIF (max 10 MB). The board, its size, its regions and existing marks are detected automatically. |
| Manual crop | If auto-detection picks the wrong area, drag a rectangle around the board and analyze again. |
| Instant repeats | Every puzzle is fingerprinted. If you send the same puzzle again, the stored answer comes back immediately. |
| History | Browse previously solved puzzles and open any of them to see its solution. |
| Solver simulation | Replay how the solver searched: every cell it tried, why it rejected it, where it placed cats and when it backtracked. |
| Clear feedback | Conflicting cats are highlighted. Unsolvable boards are reported as unsolvable. |

---

## How to use it

### 1. Open the app
Open the web app in your browser (locally this is `http://localhost:5244`, see [Running it](#running-it)).

### 2. Enter the board

**Option A – Upload a screenshot**
1. Click **Choose file** under *Screenshot* and pick a screenshot of the level.
2. The app finds the board, its size and its colors, and fills in the editor. Any cats or crosses it detects are placed too.
3. If the detected area is wrong, switch to **Manual crop**, drag a rectangle tightly around the grid and the screenshot is analyzed again. Click **Auto detect** to go back to automatic detection.
4. Read any warnings, such as two similar colors. Fix wrong cells with the **Paint** tool.

**Option B – Paint it yourself**
1. Choose the **board size** and click **New board**.
2. Select the **Paint** tool and a color, then click or drag across cells to color the regions.
3. Make sure every color you need is used. The editor warns you about unused colors.

### 3. (Optional) Add your existing marks
- Use the **Cat** tool to place cats you are sure about.
- Use the **Cross** tool to mark cells that cannot hold a cat.
- Use **Erase** to remove marks.
- Tick **Respect cats and crosses already on the board** to make the solver use them. If you leave it unticked, the marks are ignored and the plain board is solved.

### 4. Solve
If more than one solver algorithm is enabled, pick one from the **Algorithm** list (the default is the MRV backtracking solver). Each algorithm keeps its own cache.

Click **Solve**. You will see one of:
- ✅ **Solved.** Cats appear on the board, along with how long solving took and which algorithm was used. *From cache* means the puzzle had already been solved before.
- ⚠️ **Unsolvable.** No placement satisfies the rules. If you respected your marks, one of them is probably wrong.
- ❌ **Invalid.** The board breaks a basic rule, for example the wrong number of regions or two of your cats touching. Conflicting cells are highlighted in red.

### 5. History
Open **History** to see recent puzzles, their status and solve time. Click **Details** to view any of them again.

### 6. Simulate the solver
Very long searches keep only the first 100,000 steps; playback stops there with a message.

The board explains itself: **faint crosses** are cells ruled out by the cats now on the board, **solid crosses** are cells the solver actually checked and rejected (they vanish when the blocking cat is removed). Hover any cell for the reason, or switch **Cross reasons** between *Colors*, *Letters* (R row, C column, G region, T touching) and *Plain*. Cats are numbered in path order, the **Current path** list jumps back to any placement, and counters show placements, rejections, backtracks and dead ends. **Learning mode** plays slowly and pauses after every placement, backtrack and dead end with a plain-language explanation.

---

## Screenshot tips

- Use a full, uncompressed screenshot if you can. Cropped photos of a screen work less well.
- Make sure the whole grid is visible and not covered by pop-ups or animations.
- If the board is not found, or the size or regions are wrong, use **Manual crop** and drag tightly around the grid.
- Very similar colors (for example two pinks) can be confused. Always check the board before you solve.
- Detection only suggests a board. You can always correct it in the editor.

---

## Running it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). The app has two parts that must both run: the **API** and the **Web** app.

```powershell
# Terminal 1
dotnet run --project SudokuBreaker.API --launch-profile http
# Terminal 2
dotnet run --project SudokuBreaker.Web --launch-profile http
```

Then open **http://localhost:5244**.

In Visual Studio: right-click the solution → **Configure Startup Projects** → **Multiple startup projects** → set `SudokuBreaker.API` and `SudokuBreaker.Web` to **Start** → press **F5**.

### Standalone browser app (Blazor WebAssembly)

Run the static client-side version locally without starting the API:

```powershell
dotnet run --project SudokuBreaker.Wasm
```

### With Docker

With Docker installed, one command starts everything (API, Web app and a persistent database volume):

```powershell
docker compose up --build -d
```

Then open **http://localhost:5244**. Stop it with `docker compose down`.

More detailed setup and deployment notes are in [docs/DEVELOPER.md](docs/DEVELOPER.md).

---

## Public API

The API can be used without the web app.

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/api/puzzles/solve` | Solve a board (JSON, optional `algorithm`). |
| `POST` | `/api/puzzles/analyze` | Read a board from a screenshot (multipart form). |
| `GET` | `/api/puzzles/algorithms` | List the enabled solver algorithms and the default. |
| `GET` | `/api/puzzles/{id}` | Get a stored puzzle. |
| `GET` | `/api/puzzles/{id}/trace` | Get the solver's step-by-step trace for a stored puzzle. |
| `GET` | `/api/puzzles/history?count=20` | List recent puzzles (count 1–100). |

### Example – solve

```http
POST /api/puzzles/solve
Content-Type: application/json

{
  "regions": [
	[0,0,1,1,1],
	[0,2,2,1,3],
	[0,2,4,4,3],
	[0,0,4,3,3],
	[0,0,0,3,3]
  ],
  "marks": [ { "row": 0, "column": 0, "mark": "Crossed" } ],
  "respectPlacedMarks": true
}
```

- `regions`: an N × N matrix. Each number is one color/region. There must be exactly N distinct numbers, and they can be any non-negative values.
- `marks`: optional. `mark` is `Cat` or `Crossed`.
- `respectPlacedMarks`: when `false`, `marks` is ignored.

Responses:
- `200 OK`: solved. `cats` holds the solution as `{row, column}` entries.
- `422 Unprocessable Entity`: the board has no solution. The body is still the puzzle, with `status: "Unsolvable"`.
- `400 Bad Request`: the input is invalid. The body is a ProblemDetails object, and conflicting marks are listed in `conflictingCells`.

### Example – analyze a screenshot

```bash
curl -F "image=@level.png;type=image/png" http://localhost:5232/api/puzzles/analyze
# optional manual crop (source image pixels; all four fields or none):
curl -F "image=@level.png;type=image/png" -F cropX=40 -F cropY=200 -F cropWidth=700 -F cropHeight=700 \
	 http://localhost:5232/api/puzzles/analyze
```

The response contains `size`, `regions`, `marks`, `gridBounds`, `isValidBoard` and `warnings`. Nothing is stored. The result is only a suggestion that you can feed into `/solve`.

Errors: `400` invalid crop or missing image · `413` file larger than 10 MB · `415` unsupported image type · `422` no board found.

---

## Privacy

- Uploaded screenshots are processed in memory and **never stored**.
- Only puzzles you **solve** are stored (layout, your marks if respected, and the solution) so repeats are instant and appear in History.
- There are no user accounts. Anyone who can reach the server can see the history.

---

## Limitations

- Only standard MeowBreaker rules are supported, with boards from 5×5 to 12×12.
- Screenshot detection is tuned for the game's flat, pastel look. Unusual themes, heavy compression or overlays can reduce accuracy.
- The app gives one valid solution. If a puzzle has several, you may see a different one from the game's.
- The web app is designed for desktop browsers. Painting by dragging may not work on touch screens.

---

## Contributing

- Developer guide: [docs/DEVELOPER.md](docs/DEVELOPER.md)
- Code structure and testing: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- Implementation plan and history: [docs/Plans/](docs/Plans/)
- Instructions for AI coding agents: [AGENTS.md](AGENTS.md)

Run `dotnet test SudokuBreaker.slnx` before opening a pull request.

---

## License

Licensed under the [MIT License](LICENSE).

---

## Disclaimer

SudokuBreaker is an independent fan project. It is not affiliated with or endorsed by the makers of the MeowBreaker game. Game names and visual styles belong to their owners.
