# Deploying CorporationSpeak Suite to SmarterASP.NET

This single **ASP.NET Core 8.0** application powers the entire CorporationSpeak cinematic universe via both **path routing** and **subdomain host-header routing**.

## 1. Deploy via SmarterASP Git Pull (Auto-Built `deploy` Branch) or Publish Locally

Pushing to `main` automatically builds and force-pushes the compiled Release output (`CorporationSpeak.Web.dll`, `web.config`, `wwwroot/`, etc.) to the **`deploy`** branch via `.github/workflows/deploy-smarterasp.yml`.

- **SmarterASP Git Pull**: Point SmarterASP at this repo's **`deploy`** branch (compiled, ready for IIS) — or **`main`** if your SmarterASP Git setup compiles `.csproj` automatically.
- **Manual Publish**:

```bash
cd CorporationSpeak.Web
dotnet publish -c Release -o ./publish
```

Upload the contents of `./publish` to your SmarterASP site root via FTP or WebDeploy.

## 2. Bind All Subdomains to ONE SmarterASP Site (Zero Extra Sites Needed)

In SmarterASP Control Panel → **Websites → Domain Pointers** (or Subdomains), point any of these subdomains to the same site root:

| Subdomain | Automatic Route | What It Does |
| :--- | :--- | :--- |
| `faas.corporationspeak.com` / `friday.corporationspeak.com` | `/faas` | **Friday as a Service** (1x Friday alert, non-Friday spam, Friday-only unsubscribes) |
| `status.corporationspeak.com` | `/status` | **Status Page for Nothing** (live raw-HTTP probes of `nothing.` and `nothingapi.`) |
| `enterprise.corporationspeak.com` | `/enterprise` | **Nothing Enterprise™** (real HMAC-SHA256 license keys + gold header seal) |
| `careers.corporationspeak.com` | `/careers` | **Instant Rejection Portal** (1.45s deliberation + personalized corporate rejection letter) |
| `sync.corporationspeak.com` | `/sync` | **All-Hands Synergy Board** (real-time SignalR buzzword war room) |
| `hold.corporationspeak.com` | `/hold` | **Infinite Support Hold Queue** (position #4 → #1 → bumped back + `.ics` invite) |
| `docs.corporationspeak.com` | `/docs` | **Nothing API & FaaS Docs** + Live Raw-HTTP Playground (`600`, `100+RST`, `204`) |
| `nothing.corporationspeak.com` | `/nothing` | **Most Pointless App** (Do Nothing button, Greg the rock, infinite progress bar, 0-byte download) |
| `greg.corporationspeak.com` | `/greg` | **Protect Greg** (canvas umbrella, food/water, wood-on-wood wind wall, toast defense game) |
| `nothingapi.corporationspeak.com` | *(dedicated pipeline)* | **Nothing API Enterprise Edition** (`/api/v1/nothing` → `204`, `/api/v2/nothing` → `100+RST`, `/help`, `600 Unsynergistic`) |

## 3. Preventing SmarterASP `HTTP Error 500.35`

Your existing `https://corporationspeak.com/careers` currently returns IIS **HTTP Error 500.35** (*ASP.NET Core does not support multiple apps in the same app pool*).

- This app ships with `hostingModel="outofprocess"` in `web.config`, which avoids `500.35` even if it shares a SmarterASP App Pool.
- To fix an existing sub-app, either change `hostingModel="inprocess"` → `hostingModel="outofprocess"` in its `web.config`, or assign it a separate App Pool in SmarterASP.

## 4. Keep FaaS Spamming Through IIS Idle Recycles

SmarterASP recycles idle IIS App Pools after ~20 minutes of no HTTP traffic. To keep Friday as a Service dispatching 24/7:

1. Set a secret in `appsettings.json` (`"TickSecret": "your-secret"`).
2. In SmarterASP Control Panel → **Scheduled Tasks** (or a free cron pinger), schedule a 1-minute HTTP `POST` to:
   ```text
   http://faas.corporationspeak.com/api/faas/tick?secret=your-secret
   ```
3. Ensure the `App_Data/` directory has write permissions (default on SmarterASP) so `corporationspeak.db` (SQLite) persists cleanly.
