# MeowDoku solver – `BacktrackingMeowDokuSolver`

> **Source:** [`BacktrackingMeowDokuSolver.cs`](BacktrackingMeowDokuSolver.cs) · **Contract:** [`IMeowDokuSolver.cs`](IMeowDokuSolver.cs) · **Tests:** `tests/SudokuBreaker.Domain.Tests/BacktrackingMeowDokuSolverTests.cs`
> **Related:** [docs/ARCHITECTURE.md §3.4](../../docs/ARCHITECTURE.md)

This solver is a **depth-first backtracking search**. At each step it fills the region that has the **fewest legal cells left** (the MRV heuristic: Minimum Remaining Values). Row, column and region use are tracked in `bool[]` **occupancy arrays**. Cat adjacency is tracked in a **counter grid**. The solver is stateless: every call to `Solve` creates its own `SearchState`, so the class can be registered as a singleton.

---

## 1. Rules enforced

On an N×N board split into N regions, place N cats so that:

1. each **row** has exactly one cat;
2. each **column** has exactly one cat;
3. each **region** has exactly one cat;
4. no two cats **touch**, diagonals included (8 directions);
5. no cat sits on a cell the user **crossed out** (only when marks are respected).

---

## 2. Top-level workflow – `Solve(board, marks, cancellationToken)`

```mermaid
flowchart TD
	A([Solve called]) --> B{"board is null?"}
	B -- yes --> B1[/"throw ArgumentNullException"/]
	B -- no --> C["marks ??= PlacedMarks.None"]
	C --> D{"marks.EnsureValidFor(board)<br/>givens valid?"}
	D -- no --> D1[/"throw InvalidPlacedMarksException<br/>(→ HTTP 400)"/]
	D -- yes --> E["new SearchState(board, marks)<br/>index regions, record crossed cells"]
	E --> F{"more given cats?"}
	F -- yes --> G{"CanPlace(cat)?"}
	G -- no --> X([return null – unsolvable])
	G -- yes --> H["Place(cat)"]
	H --> F
	F -- no --> I["Search(cancellationToken)"]
	I --> J{"found?"}
	J -- yes --> K["Solution.Create(board, state.Cats)<br/>re-validates every rule"]
	K --> L([return Solution])
	J -- no --> X
```

A `null` result is **not** an error. The Application layer stores the puzzle as `Unsolvable`, and the API returns HTTP 422 with a `PuzzleDto`.

---

## 3. Search state

```mermaid
classDiagram
	class SearchState {
		-int _size
		-int[,] _regionIndex
		-List~CellPosition~[] _regionCells
		-bool[,] _crossed
		-int[,] _touchingCats
		-List~CellPosition~ _cats
		-bool[] _rowHasCat
		-bool[] _columnHasCat
		-bool[] _regionHasCat
		+CanPlace(cell) bool
		+Place(cell)
		+Search(token) bool
		-Remove(cell)
		-UpdateNeighbours(cell, delta)
	}
```

| Field | Meaning | Built from |
|---|---|---|
renumbered to `0..N-1` so it can index `_regionCells` and `_regionHasCat`
| `_regionCells[i]` | All cells in region `i` | `board.Cells()` |
| `_crossed[r,c]` | The user crossed this cell out | `marks.Crossed` |
| `_touchingCats[r,c]` | How many placed cats are in the 3×3 block around this cell | updated by `Place` / `Remove` |
| `_rowHasCat` / `_columnHasCat` / `_regionHasCat` | Entry `k` is `true` when row / column / region `k` already has a cat | updated by `Place` / `Remove` through `SetOccupied` |
| `_cats` | Cats placed so far, used as a stack | `Place` pushes, `Remove` pops |

> The occupancy arrays are sized N, so the solver has no size cap of its own; `Board.MaxSize` (12) is the limit.

---

## 4. Legality check – `CanPlace(cell)` (O(1))

```mermaid
flowchart LR
	S(["CanPlace(r,c)"]) --> R{"row r has no cat?"}
	R -- no --> N([false])
	R -- yes --> C{"column c has no cat?"}
	C -- no --> N
	C -- yes --> G{"region has no cat?"}
	G -- no --> N
	G -- yes --> X{"cell not crossed?"}
	X -- no --> N
	X -- yes --> T{"_touchingCats[r,c] == 0?"}
	T -- no --> N
	T -- yes --> Y([true])
```

---

## 5. Place / Remove (make & undo a move)

```mermaid
flowchart LR
	subgraph Place
		P1["SetOccupied(cell, true)<br/>row, column, region"] --> P2["UpdateNeighbours(cell, +1)<br/>3×3 block, clipped to board"] --> P3["_cats.Add(cell)"]
	end
	subgraph Remove
		R1["_cats.RemoveAt(last)"] --> R2["UpdateNeighbours(cell, -1)"] --> R3["SetOccupied(cell, false)"]
	end
```

- `Remove` undoes `Place` in **reverse order**, so the state goes back exactly to what it was.
- `_touchingCats` is a **counter**, not a flag. When two cats share a neighbor, removing one still leaves the cell blocked by the other.
- The 3×3 block also covers the cat's own cell. That is harmless, because its row is already marked as used.

---

## 6. Recursive search – `Search(cancellationToken)`

```mermaid
flowchart TD
	A(["Search()"]) --> B{"_cats.Count == N?"}
	B -- yes --> OK([return true])
	B -- no --> C["cancellationToken.ThrowIfCancellationRequested()"]
	C --> D["best = null"]
	D --> E{"next region?"}
	E -- "none left" --> L["for each candidate in best"]
	E -- region i --> F{"region i already used?"}
	F -- yes --> E
	F -- no --> G["candidates = cells of region i<br/>where CanPlace"]
	G --> H{"candidates empty?"}
	H -- yes --> FAIL([return false – dead end])
	H -- no --> I{"best null or<br/>fewer candidates than best?"}
	I -- yes --> J["best = candidates"] --> E
	I -- no --> E
	L --> M{"next candidate?"}
	M -- no --> FAIL2([return false – backtrack])
	M -- yes --> N["Place(candidate)"]
	N --> O{"Search() recursive"}
	O -- true --> OK2([return true])
	O -- false --> P["Remove(candidate)"]
	P --> M
```

### Key points

- **MRV ordering:** branch on the region with the fewest candidates. A region with one candidate is a forced move, so it adds no branching.
- **Early stop:** any open region with **zero** candidates ends the branch right away, before going deeper.
- **Region rule holds by construction:** each level fills exactly one region. N levels fill N regions, so the region rule is always met.
- **First solution wins:** the search stops at the first full placement. It does not check whether the solution is unique.
- **Cancellation:** checked once per search node, through the request's `CancellationToken`.

---

## 7. Example trace (search tree shape)

```mermaid
flowchart TD
	root["depth 0<br/>region A: 3 candidates<br/>region B: 1 candidate ← MRV"] --> b1["Place B@(2,4)"]
	b1 --> d1["depth 1<br/>region D: 2 candidates ← MRV"]
	d1 --> d1a["Place D@(0,1)"]
	d1 --> d1b["Place D@(4,0)"]
	d1a --> dead["some region has 0 candidates<br/>→ return false, Remove D@(0,1)"]
	d1b --> more["… depth N"]
	more --> done(["N cats placed → true"])
```

---

## 8. Complexity and known limits

| Aspect | Notes |
|---|---|
| Worst case | Exponential (the problem is a constraint-satisfaction search). With N ≤ 12, MRV and the touch counter, real levels solve in milliseconds. |
| Per node | O(N²) to rebuild the candidate lists across all open regions. Each `CanPlace` call is O(1). |
| Memory | O(N²) for the grids, plus O(N) recursion depth. |
| Allocations | `Where(CanPlace).ToList()` creates a new list per open region at every node. Caching per-region candidate lists would remove this if it ever matters. |
| Pruning gap | Only **regions** are checked for zero candidates. A row or column with no legal cell left is noticed later, through the regions. |
| Uniqueness | Not checked (see Assumption 5 in [docs/DEVELOPER.md](../../docs/DEVELOPER.md)). |
| Size limit | None in the solver; bounded by `Board.MaxSize` (12). |
