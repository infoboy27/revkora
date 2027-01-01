# REVKORA

> Build. Tune. Race. Own. — Working title and tagline; trademark clearance pending.

Original multiplayer drag-racing game with modular fictional vehicles, skill-based racing, a persistent garage and a player economy. Target clients: Android, iOS and PC; web companion planned. Blockchain ownership is an optional, separately gated track using Canopy.

**Status:** Phase 1 — design and technical discovery. This is a documentation/scaffolding repository, not a playable build. All specifications are proposals until reviewed by the team. No token, NFT, exchange, payment or production deployment exists.

## Start here

- [Game Design Document](docs/GAME_DESIGN.md) — player experience and MVP.
- [Architecture](docs/ARCHITECTURE.md) — client, backend, data, security and testing.
- [Roadmap](docs/ROADMAP.md) and [backlog](docs/BACKLOG.md) — milestones, dependencies and acceptance criteria.
- [Art direction](docs/ART_DIRECTION.md), [asset pipeline](docs/ASSET_PIPELINE.md) and [generation prompts](PROMPTS.md).
- [Brand guidelines](docs/BRAND_GUIDELINES.md) and [brand kit](assets/branding/README.md) — approved Shift Mark A, logo and icon exports.
- [Canopy integration](docs/CANOPY.md) and [economy](docs/ECONOMY.md).
- [Compliance and risk](docs/RISKS.md), [decision register](docs/DECISIONS.md), [contributing](CONTRIBUTING.md).
- [GitHub Issues](https://github.com/infoboy27/revkora/issues) — work tracking.

## First playable milestone

One offline drag strip, one modular original vehicle, timing lights, throttle/shifting, an AI/ghost opponent, a result screen and local garage progression. Target: Android and Windows first; iOS build verification follows on macOS. Three vehicles by vertical-slice expansion. No blockchain dependency.

## Repository map

| Directory | Purpose |
|---|---|
| game/unity | Unity client placeholder |
| backend | Go services, API, race server and marketplace |
| blockchain | Canopy proof of concept and testnet |
| assets | Source assets, processed exports and provenance |
| web | Companion app / landing-page placeholder |
| infrastructure | Local environments and observability |
| docs | Product and engineering specifications |

## Development setup

Install Git and Git LFS; clone and open the docs. Install the Unity version selected in the engine spike, Blender and the selected Go toolchain when the corresponding projects are initialized.

```sh
git clone https://github.com/infoboy27/revkora.git
cd revkora
git lfs install
```

There is no build command yet. Do not commit credentials, wallet keys, paid/licensed assets without permission, or generated build caches. Review the license of every asset. The repository is public; use private company channels for confidential business/legal discussions. No open-source license is granted by this scaffold; ownership and licensing must be agreed by contributors before release.
