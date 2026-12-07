# BlazorSprintBoard

> *"Sure, we can squeeze one more 8-point ticket into the sprint—it's not like WIP limits apply to emergencies."*

A client-side **Kanban Sprint Board with Local & API Sync** built with **Blazor WebAssembly**. Runs in your browser with `localStorage` persistence and a pluggable sync layer so you can drag tickets across columns, ignore WIP warnings, and test remote API outages without standing up a cloud backend.

---

## What It Does

- **Four-Column Kanban Board:** Tracks tasks across **Backlog**, **In Progress**, **Code Review**, and **Done** using native HTML5 drag-and-drop (`@ondragstart` / `@ondrop`) plus quick `←` / `→` buttons for keyboard and mobile users.
- **WIP Limit Enforcement (More Like Strongly Worded Suggestions):** Calculates column counts and story points in real time and flags columns in red when someone decides multitasking seven tickets at once is a viable strategy.
- **Pluggable Local & Remote Sync (`IBoardSyncProvider`):**
  - **Local Only (`localStorage`):** Keeps sprint tasks alive across browser reloads with zero server calls.
  - **Simulated API:** Mimics remote sync latency, timestamp-based conflict merging (`Last-Write-Wins`), and an intentional **Simulate API Failure** toggle so you can test outage banners without unplugging your router.
  - **REST API (`HttpClient`):** Ready-to-wire `GET` / `PUT` provider for a real backend endpoint.
- **Sprint Progress Metrics:** Tracks completed vs. total story points and task counts at the top of the board.

---

## Why Local-First with Pluggable Sync?

Real-world web apps rarely have reliable networks—and portfolio demos rarely have paid backend hosting. Separating storage/sync behind `IBoardSyncProvider` keeps the board functional offline in `localStorage` while exercising real async state transitions, merge logic, and failure recovery in the UI.

---

## Under the Hood

- **.NET 10 / Blazor WebAssembly Standalone** - Client-side SPA in C#
- **`BlazorSprintBoard.Core`** - Pure domain models, WIP limit math, sprint point summaries, and `UpdatedAtUtc` snapshot merging (`SprintBoardService`) with zero UI dependencies
- **`BlazorSprintBoard.Client`** - Reactive state container (`BoardStateService`), sync adapters (`LocalStorageBoardProvider`, `SimulatedApiBoardProvider`, `HttpApiBoardProvider`), and Razor UI
- **JS Interop (`IJSRuntime`)** - Lightweight `boardInterop.js` bridge strictly for `localStorage` read/write operations
- **xUnit & bUnit** - Unit tests for merge/WIP logic and component tests for card creation, column transitions, and sync error banners
- **GitHub Actions CI** - Restores, builds, and runs all tests on every push and pull request

---

## Running Locally

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/micrec90/BlazorSprintBoard.git
cd BlazorSprintBoard
dotnet run --project src/BlazorSprintBoard.Client
```

## Running tests

```bash
dotnet test
