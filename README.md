# Timber Mind

**Timber Mind** is a [Timberborn](https://mechanistry.com/) mod. It exposes the whole game over the game's built-in local HTTP API, so an AI (or you, in a browser) can read the colony's state and take player actions:

- **Browser console** at `http://localhost:8080/bridge/ui`: a live dashboard, every query and action with a schema-driven payload editor, strict client-side validation, a dry-run toggle, a ledger viewer and the docs.
- **AI API** at `http://localhost:8080/bridge/ai`: a self-describing capability registry (JSON schemas and examples), survival-first skill playbooks, and a knowledge pack condensed from [timberborn.wiki.gg](https://timberborn.wiki.gg). The same skills are also MCP resources; live wiki search and pages are MCP tools.
- **Decision ledger:** the AI records each decision with its reasoning, a state snapshot and the expected impact, then fills in the observed outcome. Cross-game *lessons* (game-over causes and human feedback first) carry into the next settlement. The ledger is bounded: low-value entries are compacted into aggregates.
- **Survival autopilot (v0.2):** an in-game **watchdog** samples water and food every game hour, slows or pauses the game when water or food falls under 2 days, a beaver dies, or a hazard is about to start while the colony is unready. It writes a hazard after-action review (and a lesson after a near miss) when each hazard ends, and closes ledger decisions whose `expect` checks are decided. `hazard.outlook` projects how long droughts and badtides can get as they ramp each cycle, `reservoirs` counts the dammed water behind each pump, and `turn.status` returns everything the AI needs for one decision in one call.
- **Safe by construction:** strict server-side validation, every handler guarded, game calls marshalled to the main thread with a time budget, localhost only, an optional token, and cross-origin requests blocked.

> Status: v0.2.0. See [docs/capabilities.md](docs/capabilities.md) and [docs/design.md](docs/design.md). Skills ship inside the mod and are served at `/bridge/ai/skills`.

## Play with AI

Getting an AI to play should be: start the game, add one MCP config, ask your agent to connect and play.

### 1. Install the mod
Copy `Mudit.TimberMind.dll`, `manifest.json`, and the `mcp/` folder into `~/Documents/Timberborn/Mods/TimberMind/` (Windows: `Documents\Timberborn\Mods\TimberMind\`). Enable **Timber Mind** in the game's mod manager. (A Release build already puts these files in `dist/TimberMind/`, including `mcp/`.)

### 2. Start a save
Launch Timberborn and load a settlement. The mod starts the HTTP API with the save (port 8080 by default).

### 3. Add the MCP server
The server is bundled with the mod, so you do not need a git clone. It needs Python 3.9+ on your PATH (`python3` on macOS, `python` or `python3` on Windows).

**Claude Desktop** — edit `claude_desktop_config.json`:

- macOS: `~/Library/Application Support/Claude/claude_desktop_config.json`
- Windows: `%APPDATA%\Claude\claude_desktop_config.json`

```json
{
  "mcpServers": {
    "timbermind": {
      "command": "python3",
      "args": [
        "/Users/YOUR_NAME/Documents/Timberborn/Mods/TimberMind/mcp/mcp_server.py"
      ]
    }
  }
}
```

Windows (use `python` if `python3` is not on PATH):

```json
{
  "mcpServers": {
    "timbermind": {
      "command": "python",
      "args": [
        "C:\\Users\\YOUR_NAME\\Documents\\Timberborn\\Mods\\TimberMind\\mcp\\mcp_server.py"
      ]
    }
  }
}
```

**Cursor** — put the same `mcpServers` object in `~/.cursor/mcp.json` (Windows: `%USERPROFILE%\.cursor\mcp.json`).

**Claude Code:**

```bash
claude mcp add timbermind -- python3 ~/Documents/Timberborn/Mods/TimberMind/mcp/mcp_server.py
```

Windows:

```bash
claude mcp add timbermind -- python "%USERPROFILE%\Documents\Timberborn\Mods\TimberMind\mcp\mcp_server.py"
```

If you set a token in `~/Documents/Timberborn/TimberMind/config.json`, add an `env` block with `TIMBERMIND_TOKEN`. If the HTTP port is not 8080, set `TIMBERMIND_URL` to `http://localhost:<port>`.

### 4. Ask the agent to play
Example first prompts:

- "Connect to Timber Mind and play this settlement. Read the start-here skill, FEEDBACK, and the lessons first, then look at the summary and tell me the biggest survival risk."
- "Play Timberborn. Keep us alive through the next drought, grow the colony symmetrically, and log your decisions to the ledger."
- You can also use the MCP prompt `play_timberborn` (optional `goal` argument).

### How skills, the wiki, lessons and the ledger work
- **Skills** ship inside the mod and are served at `GET /bridge/ai/skills/{name}` (and as MCP resources `timbermind://skill/...`). Start with `start-here`, then `survival-playbook`, `FEEDBACK` (Mudit's gameplay rules), and `ledger-protocol`.
- **Live wiki:** `timbermind_wiki_search` and `timbermind_wiki_page` fetch current articles from [timberborn.wiki.gg](https://timberborn.wiki.gg) (cached about a day under `~/Documents/Timberborn/TimberMind/wiki-cache/`). The agent should check the live wiki for a building or mechanic before relying on the bundled knowledge pages at `/bridge/ai/knowledge`. If the wiki is unreachable, those tools fall back to the bundled pages and label the result an offline snapshot.
- **Lessons** (`GET /bridge/ai/lessons`, resource `timbermind://lessons`) are cross-game rules. The agent must read them at session start and after a game over.
- **Ledger:** log a decision *before* acting (`POST /bridge/ledger/entry`) with reasoning and a measurable expected impact. About every in-game day, or when the effect is visible, `PATCH` the entry with the observed impact and outcome. Game overs and big mistakes become lessons. Player feedback is recorded as a lesson with `source: "human"`.

### Watchdog and survival settings (`TimberMind/config.json`)
| key | default | meaning |
|---|---|---|
| `watchdog` | `true` | run the in-game watchdog (it only ever slows the game, never speeds it up) |
| `watchdogPauseOnCritical` | `true` | pause on critical reasons (water/food under 2 days, a death, a hazard starting unready) |
| `watchdogSlowSpeed` | `1` | speed button (1–3) used for warnings |
| `hazardReviews` | `true` | write an after-action ledger entry when each hazard ends |
| `autoEvaluateExpectations` | `true` | close ledger decisions from their `expect` checks once a game day |
| `difficulty` | `""` | force `Easy`/`Normal`/`Hard` for hazard projections; empty = read the game's settings |
| `reserveMargin` | `1.3` | safety factor on water and food reserves (1–3) |

The AI can also change the watchdog at runtime with `watchdog.set`.

### Phone or LAN access
`mcp/timbermind_lan.py` is a stdlib proxy from `0.0.0.0:8090` to `localhost:8080` that strips the `Origin` header (the game rejects non-localhost origins). Run `python3 ~/Documents/Timberborn/Mods/TimberMind/mcp/timbermind_lan.py` and open `http://<your-computer>:8090/bridge/ui` on a phone.

**Security:** this exposes the game API to every device on the network. Anyone who can reach that port can read and change your colony. Use it only on a trusted LAN, and consider setting a token in `TimberMind/config.json`.

### Troubleshooting
- **Connection refused / "Start Timberborn and load a save":** the HTTP API starts with a loaded settlement, not the main menu. Enable the mod, load a save, then retry. Confirm `http://localhost:8080/bridge/ui` in a browser.
- **python3 not found:** install Python 3.9+ and use the same executable name in the MCP config (`python` vs `python3`).
- **Wrong path:** the script must be the bundled `Mods/TimberMind/mcp/mcp_server.py` (it loads `timbermind.py`, `wiki.py` and `tools.json` from the same folder).
- **Wrong port:** set `TIMBERMIND_URL`. Check the game's HTTP API settings and `autoStartHttpApi` in `config.json`.
- **Token rejected:** send `X-TimberMind-Token` or set `TIMBERMIND_TOKEN` in the MCP `env`.

## Install (players)
1. Copy `Mudit.TimberMind.dll`, `manifest.json` and the `mcp/` folder into `~/Documents/Timberborn/Mods/TimberMind/` (Windows: `Documents\Timberborn\Mods\TimberMind\`).
2. Start Timberborn, enable **Timber Mind** in the mod manager, and load a save.
3. The mod starts the game's HTTP API automatically (port 8080 by default; you can change it in the game's HTTP API settings). Open `http://localhost:8080/bridge/ui`.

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
- MCP: [`client/python/mcp_server.py`](client/python/mcp_server.py) (bundled into `Mods/TimberMind/mcp/` on build) using [`client/mcp/tools.json`](client/mcp/tools.json).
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
dotnet build src/TimberMind/TimberMind.csproj -c Release            # → dist/TimberMind/{Mudit.TimberMind.dll,manifest.json,mcp/*}
dotnet build src/TimberMind/TimberMind.csproj -c Release -p:DeployToGame=true   # also copies into ~/Documents/Timberborn/Mods/TimberMind
dotnet run --project tests/TimberMind.PureTests                      # pure logic tests, no game DLLs needed (hazard ramp, reserves, trends, reservoir, watchdog policy, ledger expectations)
dotnet run --project tests/TimberMind.Tests                          # off-game tests against game DLLs (schema, ledger caps, HTTP routing)
python3 tests/mcp_server_test.py                                     # MCP handshake, prompts, compact JSON, wiki tools
```

### Adding a capability
Create a class deriving from `Query<TIn>` or `GameAction<TIn>` in `src/TimberMind/Capabilities/`, with a POCO input that uses `[Req]`, `[Bounds]`, `[OneOf]`, `[EntityId]` and `[Doc]`. It is discovered by reflection, so the schema, validation, console and AI API pick it up automatically. Return plain data (never live game objects).

## Repo
- https://github.com/mudit56/timber-mind
- Issues: https://github.com/mudit56/timber-mind/issues

Timber Mind is an unofficial fan mod, not affiliated with Mechanistry. Timberborn and its assets are © Mechanistry. This repository contains no game code or assets.

## License
[MIT](LICENSE) © 2026 Mudit Panwar
