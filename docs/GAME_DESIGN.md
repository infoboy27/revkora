# Game Design Document — REVKORA
Version 0.1 | Draft | 2027-01-01.

## Vision
An original skill-based drag-racing MMO where a player's garage, mechanical expertise and social reputation matter. Builds and rivalries drive retention, not speculative token rewards. Fictitious vehicles, tracks, UI, story and sounds; no recreation of a named existing game or branded car.

## Audience and platforms
Car enthusiasts, casual racers and tuning fans. English and Spanish first; Portuguese next. Landscape mobile controls, keyboard/controller on PC. Accessible without crypto, wallet, or account for offline practice. Target Android/iOS/Windows; evaluate Steam and browser companion after MVP.

## Design pillars
1. Timing and mastery: launch, traction and shifting beat raw spending.
2. Mechanical expression: readable telemetry, parts and meaningful tradeoffs.
3. Persistent collection: identity, garage, club and fair progression.
4. Trust: authoritative race outcomes, safe trades, optional digital ownership.
5. Originality: cohesive fictional automotive world, not licensed designs.

## Core loop
Choose/build car → test at dyno/practice strip → race → receive credits and feedback → improve car → enter new class/event. One race takes roughly 10–25 seconds plus setup and results. Onboarding teaches launch, shift and traction with practice and replay.

## MVP (vertical slice)
- One fictional FWD hatchback (Kairo C1, working name), modular wheels/body/engine data.
- One 1/4-mile (402.336 m) fictional legal, closed drag strip with original staging lights.
- Side/three-quarter race camera; 3D garage, data-driven HUD (tachometer, speed, gear, elapsed time).
- Staging → countdown → launch → acceleration/shift → finish → results. False start invalidates the run; no monetary stake.
- AI/ghost rival, test runs, reaction time, elapsed time and trap speed.
- Adjustable gear ratios and one tire upgrade. Local save of credits, equipped parts and best times.
- Touch throttle, shift up/down, optional manual/automatic mode; keyboard/gamepad equivalent.
- Audio feedback: original synthetic engine RPM, shift cue, tires and ambient SFX; mute toggles, independent sliders.
- Accessibility: scalable text, high contrast and non-color countdown cues; reduced screen effects, left/right control layout.
- Desktop and Android playable builds; iOS build smoke test on Xcode/macOS when available.

## Expansion
Three vehicle archetypes (FWD hatch, RWD coupe, AWD sedan) by expanded slice; 1/8 and 1/2 mile later. Add deeper engine model (torque curve, boost, mass, tire, drag, gearing), dynamometer, cosmetic editor, matchmaking, clubs, seasonal events, player market and cross-platform profiles. Real-time spectators and replay validation after authoritative race service. Public beta only after stability, moderation and fairness checks.

## Mechanics
Fixed-step longitudinal simulation. Drive force = engine torque × gear ratio × final drive × efficiency / tire radius, capped by available traction. Drag ∝ speed² and rolling resistance; integrate speed and distance; use interpolated finish crossing. Model shift delay, RPM limiter, torque interpolation, wheel slip and clutch simplification. Units SI internally. Tune curves against fictional target times (do not claim physical fidelity). No client-side authority over online currency or results.

## Economy and fairness
Garage Credits are non-redeemable and cannot be exchanged for cash; earned from valid races. Prices, inventory sinks and daily rewards tuned via telemetry. No paid performance advantages in competitive classes, no loot boxes, no paid random rewards and no racing for assets of real monetary value. Optional blockchain collectible experiment later, separated from competition and subject to storefront and legal review.

## UX flow
Welcome → practice tutorial → garage → test/tune → race lobby → race → results → garage. Later: clubs, events, inventory/market, wallet settings. Localized string keys, scalable HUD, legible controls and reconnect UX. Add consent, account deletion, reporting/blocking, moderation and privacy features before online launch.

## Success criteria (provisional)
- Playable clean build with 20 consecutive complete practice races, no crashes, repeatable timing on identical inputs.
- Frame target ≥30 fps on agreed low-tier mobile and ≥60 fps on target desktop; measure on device, do not assume achieved.
- New testers can complete first run without help; target ≥80% completion in small non-representative playtest.
- Collect feedback on controls, mechanical depth and motivation to return. Retention targets set after baseline; no invented download/revenue forecasts.

## Not in MVP
Open world, licensed cars, multiplayer, player marketplace, real-money transactions, token issuance, staking, NFT racing, complex damage, mobile store launch, and full cinematics. Revisit only after core gameplay passes milestone gate.
