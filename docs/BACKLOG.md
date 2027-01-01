# Delivery backlog
Priority P0 = milestone blocker; P1 = next; P2 = later. IDs are stable product keys; locate corresponding GitHub issues by RVK-###. All issues are initially unassigned/open; owners and estimates agreed during planning. Dependency numbers refer to RVK IDs, not GitHub issue numbers.

| ID | Priority | Track | Task | Depends on |
|---|---|---|---|---|
| RVK-001 | P0 | Foundation | Approve scope, IP and repository governance | None |
| RVK-002 | P0 | Foundation | Engine and target-device spike | 001 |
| RVK-003 | P0 | Art | Original concept sheet and provenance | 001 |
| RVK-004 | P0 | Gameplay | Fixed-step longitudinal simulation | 002 |
| RVK-005 | P0 | Art | Modular vehicle and strip graybox | 002,003 |
| RVK-006 | P0 | Gameplay | Practice loop and race HUD | 004,005 |
| RVK-007 | P1 | Gameplay | Garage, tuning and local saves | 006 |
| RVK-008 | P1 | Art | Vehicle expansion and asset pipeline | 005 |
| RVK-009 | P1 | Backend | Go API, schema and local environment | 001,006 |
| RVK-010 | P1 | Online | Authoritative race service and parity | 004,009 |
| RVK-011 | P1 | Online | Matchmaking, credits ledger and moderation | 009,010 |
| RVK-012 | P1 | Canopy R&D | Pin upstream and test plugin capabilities | 001 |
| RVK-013 | P2 | Canopy R&D | Test-only asset registry and signed transfers | 012 |
| RVK-014 | P2 | Canopy R&D | Chain adapter, event checkpoint and reconciliation | 009,013 |
| RVK-015 | P2 | Market | Closed-loop market prototype and anti-abuse | 011 |
| RVK-016 | P2 | Release | Compliance, privacy, naming and platform gate | 001,012 |
| RVK-017 | P2 | QA | Private beta readiness | 007,008,010,011 |
| RVK-018 | P2 | Web | Landing page and community readiness | 001,003 |
| RVK-019 | P1 | Design | Figma wireframes and UI review | 001,003 |
| RVK-020 | P1 | Audio | Original sound prototype and mix | 003,006 |

## Acceptance criteria
### RVK-001 — Approve scope, IP and repository governance
Review GDD and ADRs; agree contributor rights and repository visibility privately; assign owners and review policy; record nonconfidential decisions. Do not set ownership percentages or publish agreements.

### RVK-002 — Engine and target-device spike
Pin editor/package versions after evaluating Unity URP; build a blank scene on Windows/Android, record device/frame metrics; document iOS macOS requirement.

### RVK-003 — Original concept sheet and provenance
Generate Kairo C1 with A01; verify consistent views and distinct fictional design; record model, references, license and reviewer in manifest; approve one sheet.

### RVK-004 — Fixed-step longitudinal simulation
Implement pure C# torque/gear/traction simulation; write unit tests, replay/golden fixtures and finish interpolation; independent of rendering.

### RVK-005 — Modular vehicle and strip graybox
Import original reviewed vehicle or authorized placeholder; separate wheel pivots, chassis, colliders; create measured 402.336 m closed strip and staging; test device performance.

### RVK-006 — Practice loop and race HUD
Stage/countdown/false start/launch/shift/finish; touch and keyboard; AI/ghost; result screen reaction ET trap speed; replay 20 clean runs; adjustable sound/accessibility.

### RVK-007 — Garage, tuning and local saves
Implement local 5,000 GC sandbox, equipment, ratios, one tire upgrade; verify data-driven effect and save/reload; no crypto.

### RVK-008 — Vehicle expansion and asset pipeline
Build two additional original vehicles; manifest, modular parts, LOD/material and budget report; QA on target hardware.

### RVK-009 — Go API, schema and local environment
Initialize modular Go service, PG migrations, health/readiness, session/garage API, Docker Compose, CI tests and .env.example; no secrets.

### RVK-010 — Authoritative race service and parity
Go/server simulation parity via golden replays; validate intents, sequencing and finish interpolation, network lag/loss/reconnect; no trusted client times.

### RVK-011 — Matchmaking, credits ledger and moderation
Match compatible classes, append-only integer ledger, exactly-once reward via unique key, anti-abuse, report/block and data deletion design; integration tests.

### RVK-012 — Pin upstream and test plugin capabilities
Evaluate isolated nested chain vs authorized existing chain; record commit/runtime, signing, consensus/finality, fees, state/RPC, upgrade mechanism; local mocked adapter proof; no token deployment.

### RVK-013 — Test-only asset registry and signed transfers
Isolated local testnet; custom unique records, issuer mint, owner transfer, nonce/invalid signature and duplicate rejection; no value; record reproducible setup.

### RVK-014 — Chain adapter, event checkpoint and reconciliation
Test outbox, finality, idempotency, restart, stale RPC, mismatch freeze, graceful offline game; no production wallet keys.

### RVK-015 — Closed-loop market prototype and anti-abuse
Atomic integer-credit listing/purchase/cancel, duplicate prevention and logs; no real-world value or wagering; security tests.

### RVK-016 — Compliance, privacy, naming and platform gate
Document mark/domain checks, asset rights, current iOS/Android restrictions, privacy/deletion/moderation and jurisdiction review; counsel needed before live assets.

### RVK-017 — Private beta readiness
Device matrix, 20 runs, framerate/memory, usability/localization, network errors, backup restore, abuse tests; collect feedback, decide go/no-go.

### RVK-018 — Landing page and community readiness
Original visual design, truthful concept-not-gameplay labels, accessible responsive landing; consent/privacy if collecting email; no token sale or earnings claims; publishing separately approved.

### RVK-019 — Figma wireframes and UI review
Original landscape garage, practice HUD, tuning, results and settings wireframes; mobile safe areas, keyboard, contrast and bilingual strings; review with testers.

### RVK-020 — Original sound prototype and mix
Create original engine/shift/tire/countdown/UI assets or permitted sources; manifest, loop tests, volume controls and non-color accessible cue.

## Definition of ready
Scope, dependency, reproducible acceptance criteria and owner agreed before development. Definition of done: PR reviewed, tests run or explicit N/A, docs and provenance updated; no hidden real-value features.
