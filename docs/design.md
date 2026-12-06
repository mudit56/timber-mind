# Timber Mind: design

Timber Mind (`Mudit.TimberMind`) is a Timberborn mod. It exposes the whole game, both what can be read and what can be done, over the game's built-in local HTTP server. Three consumers use it:
1. **Players**, through a browser console at `http://localhost:8080/bridge/ui`.
2. **AI agents**, through the same JSON API, plus `/bridge/ai/*`: capabilities, skills (playbooks), the knowledge pack and the ledger.
3. **External tools**, through the Python client and the MCP stdio server in `client/`.

## Constraints
- It runs inside the game process. A bad request must never crash or stall the game, so every handler is wrapped and every game call runs on the main thread inside a time budget.
- It doesn't patch game code (no Harmony). It plugs into the vanilla `Timberborn.HttpApiSystem` by MultiBinding an `IHttpApiEndpoint`.
- It is localhost only. That is the vanilla listener's prefix: `http://localhost:{port}/`.
- No game files go in this repo. Game DLLs are referenced from `$(TimberbornManagedDir)`.

## Architecture
```
HttpApi (vanilla HttpListener, thread pool)
   └─ TimberMindEndpoint : IHttpApiEndpoint       (routes /bridge/*, never throws)
        ├─ static: /bridge/ui (embedded SPA)
        ├─ /bridge/ai/* → skills, knowledge (embedded markdown), capabilities, ledger
        ├─ /bridge/ledger/* → ledger.* capabilities → LedgerStore (file IO, own lock; add/update run on the main thread to capture cycle/day + snapshot)
        └─ /bridge/query|action|batch → CapabilityRegistry
                 → SchemaValidator (strict: unknown fields, types, enums, ranges, required)
                 → MainThreadDispatcher.Run(fn, timeout)   (IUpdatableSingleton drains queue each frame)
                 → ICapability.Execute(JObject input, BridgeContext)
BridgeContext: lazy service resolution via Bindito IContainer.GetInstance<T>() (a missing service only fails that capability)
EventRecorder: EventBus subscriber → ring buffer → /bridge/events
AutoStarter: starts HttpApi on game load (configurable)
Config: <UserData>/TimberMind/config.json  (autoStartHttpApi, allowDev, ledger caps)
```

### Capabilities
- Each capability is a class deriving from `Capability<TIn>`, where TIn is a POCO input record. It declares `Name`, `Kind` (Query/Action), `Description`, `Tags`, `Cost` and `SupportsDryRun`.
- Registration is by reflection over the mod assembly, so there's no per-capability DI wiring. Services come from `BridgeContext`.
- Input schemas (a JSON Schema subset) are generated from TIn with reflection. Attributes: `[Req]`, `[Bounds(min,max)]`, `[OneOf(...)]`, `[EntityId]`, `[Doc("...")]`. C# enums become string enums.
  - The same schema drives server validation, the console's payload editor and client-side validation, and the AI/MCP tool spec.
- Output is a plain object serialized with Newtonsoft, using converters for Vector3Int/Vector2/Guid/GoodAmount.
- Unimplemented capabilities from `capabilities.md` are registered as stubs (`implemented:false`). They return 501, so an AI can see the full map.

### Validation (server side, before anything reaches the game)
- The body must be a JSON object, or empty for no-arg capabilities. Query-string params are coerced by schema type.
- Errors:
  - Unknown field → `400 {error:{code:"unknown_field", path}}`.
  - Wrong type → `type_mismatch`.
  - Enum not in its list → `bad_enum`, with the allowed values.
  - Number out of range → `out_of_range`.
  - Missing required field → `missing_field`.
  - Bad GUID → `bad_id`.
- Entity ids are resolved on the main thread. A missing entity, or an entity that lacks the needed component, gives `404 not_found` / `409 wrong_entity`.
- Exceptions from game calls are caught and returned as `500 game_exception` with the message. They never propagate to the listener loop.

### Threading
- The listener thread parses, validates and handles ledger/static requests.
- Game work is enqueued to `MainThreadDispatcher`, which `UpdateSingleton` drains with a budget of about 8 ms per frame. The caller awaits a `TaskCompletionSource` with a 10 s timeout, so a hung request returns 504 and the game keeps running.
- A batch runs its items in order. Each item is validated and dispatched separately, so a later item sees earlier changes; `stopOnError` defaults to true.

### Ledger
- Stored as `<UserDataFolder>/BridgeLedger/<settlement>/ledger.json`, plus `<UserDataFolder>/BridgeLedger/lessons.json` shared across games. UserDataFolder is `~/Documents/Timberborn` on macOS. These files survive game-over and new settlements.
- Entry fields:
  - `id`, `ts`, `cycle`, `day`, `kind` (decision|observation|routine|outcome|plan|gameover|lesson|aggregate), `importance` (0–100), `pinned`;
  - `title`, `reasoning`, `snapshot`, `actions` (capability calls), `expectedImpact`;
  - `observedImpact`, `outcome` (success|partial|failure|unknown), `tags`.
- Importance defaults per kind: gameover 100 (always pinned), lesson 90, failure outcome 70 (an update to `failure` raises importance to at least 70), plan 50, decision 40, outcome 35, observation 20, routine 10, aggregate 15. Callers may override or pin.
- Cap: `maxEntriesPerSettlement` (default 500) and `maxLessons` (default 200), configurable.
  - On overflow, unpinned entries are sorted by (importance, then age), and the lowest-importance, oldest ones are removed until the ledger is at 90% of the cap. If that is not enough, pinned non-gameover entries go next, then old aggregates. Game overs go last.
  - Removed entries are merged into one `aggregate` entry per removal pass, with counts per kind/tag, the time span, and the first few titles. Old aggregates merge too.
  - Lessons deduplicate by title (`timesConfirmed++`, importance +1). Beyond the cap, the lowest importance, least confirmed and oldest are folded into an aggregate lesson; pinned (game-over) lessons go last.
  - The files are written atomically (tmp + replace). A corrupt file is backed up to `*.corrupt-<ts>` and the ledger starts fresh.
- Endpoints:
  - `POST /bridge/ledger/entry`; `PATCH /bridge/ledger/entry/{id}` (observedImpact, outcome, importance, pinned, tags, reasoning, snapshot:true, lesson); `GET /bridge/ledger/entry/{id}`;
  - `GET /bridge/ledger?kind&tag&outcome&text&minImportance&since&limit&snapshots&settlement`;
  - `GET/POST /bridge/ledger/lessons`; `GET /bridge/ledger/settlements`.
  - Mirrored as capabilities: `ledger.add`, `ledger.update`, `ledger.get`, `ledger.list`, `ledger.settlements`, `lessons.list`, `lessons.add`.

### AI API
- `GET /bridge/ai`: an index of everything the AI can use, with a recommended loop.
- `GET /bridge/ai/capabilities` (same as `/bridge/capabilities`).
- `GET /bridge/ai/skills` and `/bridge/ai/skills/{name}`: markdown playbooks.
- `GET /bridge/ai/knowledge` and `/bridge/ai/knowledge/{name}`: the wiki-derived knowledge pack.
- `GET /bridge/ai/ledger`, `/bridge/ai/lessons`: aliases.
- The AI uses the same `/bridge/query`, `/bridge/action` and `/bridge/batch` routes as the console, so the console and the AI have the same powers.

### Console (`/bridge/ui`)
A single HTML file with no external dependencies, embedded in the DLL. It:
- loads `/bridge/capabilities`;
- has a sidebar of queries and actions with search and tag filters;
- runs queries, with refresh and an auto-refresh interval;
- has an action payload editor prefilled from the schema's example, with live client-side validation against the same schema;
- has a dry-run toggle and a response viewer;
- has ledger and skills tabs.

## Security
- Localhost only.
- Optional token: when `config.token` is set, requests need the `X-TimberMind-Token` header (or `?token=`).
- Dev capabilities (`entity.invoke`) stay hidden and return 403 unless `allowDev` is set.
- Anti-CSRF: a request with an `Origin` header that is not localhost gets 403. POST/PATCH bodies must be `application/json`, which forces a CORS preflight from browsers; the server never answers preflights, so other websites cannot drive the game.
- Bodies are capped at 1 MB, batches at 50 items (configurable), placements at 500 and area cells at 10,000.

## Repo layout
```
src/TimberMind/          C# mod (netstandard2.1)
  Core/ Http/ Ledger/ Capabilities/ Resources/{ui,skills,knowledge}
TimberMind/manifest.json mod manifest template
client/python/           timbermind.py client + mcp_server.py (stdio MCP)
client/mcp/tools.json    MCP-style tool spec
docs/                    design.md, capabilities.md (generated from the registry)
tests/TimberMind.Tests/  off-game tests: schema/validation, ledger caps, HTTP routing against a fake container
Directory.Build.props    TimberbornManagedDir (override via env or Directory.Build.props.user)
```

## Route prefix
The routes stay under `/bridge/*` (decided at the rename to Timber Mind). The name is neutral, short, and already used by the clients and docs. Only the display name and namespace changed.

## Survival layer (v0.2)
Pure logic lives in `src/TimberMind/Core/Survival/` and has no game references, so `tests/TimberMind.PureTests` compiles it directly (with `GameStubs.cs`) and runs without Timberborn installed:
- `HazardModel`: the per-difficulty hazard ramp (duration × lerp(startMultiplier, 1, (cycle−1)/rampCycles)), next-cycle worst case and `planningDays`. `SpecProbe` reads the real values from the game's settings by reflection; presets are the fallback.
- `Reserves`: consumption constants, crop regrowth, days-left and the readiness alerts/checklist/growth advice.
- `Trends`: least-squares net change per day per stock, fed by the watchdog.
- `Reservoir`: bounded flood fill from each pump intake to count usable map water (minus evaporation and contaminated cells).
- `WatchdogPolicy`: debounced, hysteretic speed decisions; it never speeds the game up.
- `Learning`: ledger expectations (`metric op value byDay`), calibration per tag, lesson scope (faction, difficulty, map), hazard after-action reviews.

Game glue: `Capabilities/GameState.cs` (Assess, Forecast, Reservoirs, Outlook, Metrics), `Capabilities/Watchdog.cs` (an updatable singleton that runs once per game hour) and `Capabilities/SurvivalQueries.cs` (`hazard.outlook`, `reservoirs`, `turn.status`, `district.goodHistory`, `watchdog.status`, `watchdog.set`, `placeLine`, `placeRect`).

## Status (v0.2.0)
- 129 registry entries: 97 implemented and 32 specified stubs. The pure survival tests pass (`dotnet run --project tests/TimberMind.PureTests`).
- The v0.2 game glue (watchdog, reservoirs, turn.status, shape placement) has not yet been compiled against the game DLLs or run in a game.

## Status (v0.1.0)
- 122 registry entries: 87 implemented and 35 specified stubs (501). The registry lists 65 queries and 57 actions. See `docs/capabilities.md`.
- Compiles against Timberborn 1.1 DLLs with zero errors and zero warnings. The off-game tests pass (schema, ledger caps, HTTP routing and error shapes).
- Not yet verified in a running game: preview-placer validation messages, district goods-balance windows, and service resolution for every capability.
