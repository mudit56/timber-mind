# Timber Mind

**Timber Mind** is a [Timberborn](https://mechanistry.com/) mod. It exposes the whole game over the game's built-in local HTTP API, so an AI (or you, in a browser) can read the colony's state and take player actions:

- **Browser console** at `http://localhost:8080/bridge/ui`: a live dashboard, every query and action with a schema-driven payload editor, strict client-side validation, a dry-run toggle, a ledger viewer and the docs.
- **AI API** at `http://localhost:8080/bridge/ai`: a self-describing capability registry (JSON schemas and examples), survival-first skill playbooks, and a knowledge pack condensed from [timberborn.wiki.gg](https://timberborn.wiki.gg).
- **Decision ledger:** the AI records each decision with its reasoning, a state snapshot and the expected impact, then fills in the observed outcome. Cross-game *lessons* (game-over causes first) carry into the next settlement. The ledger is bounded: low-value entries are compacted into aggregates.
- **Safe by construction:** strict server-side validation, every handler guarded, game calls marshalled to the main thread with a time budget, localhost only, an optional token, and cross-origin requests blocked.

> Status: v0.1.0. 77 capabilities implemented and 40 more specified as stubs (they return 501). See [docs/capabilities.md](docs/capabilities.md) and [docs/design.md](docs/design.md).

## Install (players)
1. Build or download `Mudit.TimberMind.dll` and `manifest.json`.
2. Copy both into `~/Documents/Timberborn/Mods/TimberMind/` (Windows: `Documents\Timberborn\Mods\TimberMind\`).
3. Start Timberborn, enable **Timber Mind** in the mod manager, and load a save.
4. The mod starts the game's HTTP API automatically (port 8080 by default; you can change it in the game's HTTP API settings). Open `http://localhost:8080/bridge/ui`.

Config is created at `~/Documents/Timberborn/TimberMind/config.json`:
```json
{ "autoStartHttpApi": true, "allowDev": false, "token": "", "maxEntriesPerSettlement": 500, "maxLessons": 200, "mainThreadTimeoutMs": 10000, "maxBatchItems": 50 }
```
Ledger files live at `~/Documents/Timberborn/BridgeLedger/<settlement>/ledger.json`, plus `BridgeLedger/lessons.json`.

## Quick API tour
```bash
curl localhost:8080/bridge/summary
curl localhost:8080/bridge/ai/capabilities?kind=action
curl -X POST localhost:8080/bridge/action/speed.set -H 'Content-Type: application/json' -d '{"speed":0}'
curl -X POST 'localhost:8080/bridge/action/place?dryRun=true' -H 'Content-Type: application/json' \
     -d '{"template":"Path","placements":[{"x":10,"y":12,"z":3}]}'
curl -X POST localhost:8080/bridge/ledger/entry -H 'Content-Type: application/json' \
     -d '{"kind":"decision","title":"Second pump before drought","reasoning":"3 days of water, 4-day drought","expectedImpact":"water days-left >= 7 in 1 day"}'
```
- Python client: [`client/python/timbermind.py`](client/python/timbermind.py), stdlib only.
- MCP: [`client/python/mcp_server.py`](client/python/mcp_server.py) is a stdio MCP server using [`client/mcp/tools.json`](client/mcp/tools.json).
- AI agents should start with `GET /bridge/ai/skills/start-here`.

## Build (developers)
You need the .NET SDK 8+ and a Timberborn install. **Game DLLs are never committed.** The build references them from `TimberbornManagedDir`:

| how | example |
|---|---|
| default (macOS, Steam) | `~/Library/Application Support/Steam/steamapps/common/Timberborn/Timberborn.app/Contents/Resources/Data/Managed` |
| default (Windows, Steam) | `C:\Program Files (x86)\Steam\steamapps\common\Timberborn\Timberborn_Data\Managed` |
| env var | `TIMBERBORN_MANAGED_DIR=/path/to/Managed dotnet build` |
| local file (gitignored) | `Directory.Build.props.user` containing `<Project><PropertyGroup><TimberbornManagedDir>/path</TimberbornManagedDir></PropertyGroup></Project>` |

```bash
dotnet build src/TimberMind/TimberMind.csproj -c Release            # → dist/TimberMind/{Mudit.TimberMind.dll,manifest.json}
dotnet build src/TimberMind/TimberMind.csproj -c Release -p:DeployToGame=true   # also copies into ~/Documents/Timberborn/Mods/TimberMind
dotnet run --project tests/TimberMind.Tests                          # off-game tests (schema, ledger caps, HTTP routing)
```

### Adding a capability
Create a class deriving from `Query<TIn>` or `GameAction<TIn>` in `src/TimberMind/Capabilities/`, with a POCO input that uses `[Req]`, `[Bounds]`, `[OneOf]`, `[EntityId]` and `[Doc]`. It is discovered by reflection, so the schema, validation, console and AI API pick it up automatically. Return plain data (never live game objects).

## Repo
- https://github.com/mudit56/timber-mind
- Issues: https://github.com/mudit56/timber-mind/issues

Timber Mind is an unofficial fan mod, not affiliated with Mechanistry. Timberborn and its assets are © Mechanistry. This repository contains no game code or assets.

## License
[MIT](LICENSE) © 2026 Mudit Panwar
