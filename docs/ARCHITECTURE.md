# Technical Architecture
Version 0.1; proposed stack, not yet implemented.

## Boundaries
```mermaid
flowchart TD
  Client["Unity Client"] --> Api["Go API / Identity"]
  Client <--> Race["Authoritative Race Service"]
  Api --> DB[("PostgreSQL")]
  Api --> Cache[("Redis")]
  Race --> Api
  Web["Web Companion"] --> Api
  Api --> Worker["Chain Adapter / Outbox"]
  Worker <--> Chain["Canopy Testnet"]
  Race --> Obs["Metrics / Logs"]
  Api --> Obs
```
Unity + C# + URP is the baseline, pinned only after a build/platform spike. Start offline and keep simulation separate from renderer. Go modular monolith before splitting services; PostgreSQL is durable data, Redis ephemeral cache/coordination, WebSockets for realtime. Docker Compose for local backend, no production credentials. OpenTelemetry/Prometheus/Grafana for service and race metrics.

## Client modules
Core simulation (pure C#, fixed 60 Hz initial target, deterministic input log within approved platform tolerances), vehicle definitions, input, presentation, UI, garage, local save, audio, network adapter. ScriptableObjects/JSON schema for versioned vehicle specs. Use distance interpolation for finish time. Rendering does not determine elapsed time. Use time-step tests across framerates.

## Online authoritative protocol (later)
Client sends input intent {raceId, sequence, clientTick, throttle, shift}; server validates identity, monotonic sequence, rate and accepted tick window; engine updates on authoritative ticks. Server sends snapshots/results; client prediction/interpolation is cosmetic. Reconnect resumes from authenticated snapshot. Race result references simulation version and input hash; reject invalid/faulted races, idempotent payouts with unique raceId/accountId. Calibrate latency fairness using geographically distributed tests. Never trust client-reported speed, time, force or balance.
Cross-language simulation transfer: build reference golden vectors shared across C# and Go, define tolerances or fixed-point model; compare replay determinism before enabling competitive multiplayer. Versioned protocol and compatible client rollout.

## Data model (initial design)
Player(id, auth_subject, locale, created_at); VehicleDefinition(id, version, mass_kg, torque_curve, gearbox); GarageVehicle(id, owner_id, definition_version, cosmetics, equipped_parts); PartDefinition(id, slot, stats_version); Inventory(owner_id, item_id, qty); Race(id, ruleset, state, sim_version); RaceResult(race_id, player_id, reaction_ms, elapsed_ms, trap_speed_mps, status); LedgerEntry(id, account_id, signed_amount, idempotency_key, reason); Outbox(id, aggregate_id, event_type, payload, state). Credits are integer units; no floating-point accounting. Entitlements separated from blockchain assets. Retain minimal telemetry with retention schedule.

## API draft
GET /healthz, GET /readyz, POST /v1/auth/session, GET /v1/garage, POST /v1/garage/equip, POST /v1/races/queue, GET /v1/races/{id}, WS /v1/races/{id}/stream. Future market endpoints POST /v1/listings, POST /v1/listings/{id}/purchase and GET /v1/assets/{id}; authenticated, validated and idempotent. Publish OpenAPI and protocol version before online clients. No endpoints exist yet.

## Security / privacy
Short-lived sessions, secure credential storage, TLS, rate limits, signed service calls, least privilege, migrations and backups. Controls for replay, duplicate purchases, race manipulation, bots, market wash abuse, account takeover and chargebacks. No private keys in app code, repo, logs or analytics. No real-value transactions until independent security review. Add moderation and report/block, deletion/export, privacy policy and retention before online launch. Keep secrets in vault/env, .env.example with no live values. Protect main, require PR + review and CI as team governance permits.

## Tests and release gates
Unit tests for sim/gearbox/timing, serialized golden replay, device fps/memory profiling, integration for wallet/ledger idempotency, API contract tests, network delay/loss disconnect tests, migration/backup restore rehearsal, fuzz race inputs, abuse tests. CI lint/test/build only after actual projects exist. Signed releases separately for each platform; staging first, feature flags and kill switch. Rollback application version and forward-compatible schema migrations. SLO proposals: p95 API <250ms in-region for routine calls; measure and revise, not commitments. Never enable production chain by default.
