# Local development (Windows)
Pinned versions live in `tools/toolchain.json`, `game/unity/ProjectSettings/ProjectVersion.txt` and `game/unity/Packages/manifest.json`.

| Tool | Version | Notes |
|---|---|---|
| Unity | 6000.3.31f1 LTS | Modules: Android (SDK, NDK r27c, OpenJDK 17), iOS, Windows IL2CPP |
| URP / Input System / uGUI + TextMeshPro / Test Framework | 17.3.0 / 1.20.2 / 2.0.0 / 1.6.0 | TextMeshPro ships inside uGUI in Unity 6 |
| Blender | 5.3.1 | Headless Python pipeline |
| Git LFS | 3.6+ | Run `git lfs install` once; FBX and .blend files are LFS objects |

6000.3 was chosen over 6000.7 LTS because 6000.7 was released less than a month before this spike. iOS projects can be
generated on Windows, but compiling and signing them requires macOS with Xcode. Go and a separate .NET SDK are not needed yet.

## Commands (PowerShell 7, from the repository root)
| Command | Purpose |
|---|---|
| `tools/windows/verify.ps1` | Check tools, editor signature, project pin and disk errors |
| `tools/windows/open-unity.ps1` | Open the project |
| `tools/windows/setup-project.ps1` | Create missing settings, prefab and scenes; `-Regenerate` overwrites them |
| `tools/windows/test.ps1 [-Mode EditMode\|PlayMode\|All]` | Unity tests; NUnit reports in `game/unity/Logs` |
| `tools/windows/smoke.ps1` | Drive the Windows build through a full run and save screenshots |
| `tools/windows/build.ps1 -Target Windows\|Android` | Development build into `game/unity/Builds` |
| `tools/windows/build-cars.ps1 [-Car kairo_c1\|kairo_r6\|vektor_aster]` | Regenerate the cars from `tools/blender/cars`, with review renders |
| `python tools/art/build_flags.py game/unity/Assets/_REVKORA/Art/Flags/Resources/Flags` | Redraw the selectable flags (needs Pillow) |
| `tools/windows/build-garage.ps1`, `build-strip.ps1 [-Device HIP\|OPTIX\|CUDA]` | Rebuild a scenery kit and bake its textures; a graphics card takes one to two minutes |
| `tools/windows/build-controls.ps1` | Render the touch pedals, shift paddles and menu shapes |
| `tools/windows/smoke-android.ps1 [-Quality 0\|1\|2] [-SoakMinutes N]` | Install the APK on a phone, run it and measure frame times; a soak also logs memory and battery temperature |
| `tools/windows/validate-asset.ps1 [-Path file] [-Kind hero\|rival\|prop]` | Validate FBX/OBJ/GLB |
| `tools/windows/test-pipeline.ps1` | Check that the validator accepts good files and rejects broken ones |

Set `REVKORA_UNITY_ROOT` (folder that contains `6000.3.31f1`) or `REVKORA_BLENDER` (path to blender.exe) for other locations.
Close the Unity editor before running setup, tests or builds: a project can be open only once.

`setup-project.ps1` only creates what is missing. `-Regenerate` overwrites the three scenes, the car prefabs and project
settings and refreshes the car materials; it keeps vehicle and tire balance and the scenery materials. Use `-Folder NAME` with `build.ps1` and `smoke.ps1` to build
Windows beside a running game.
Stop using it for scenes once they are edited by hand.

## Importing a model from Meshy
1. Approve the reference sheet first (RVK-003). Check the plan's current license terms for commercial use and redistribution.
2. Download GLB or FBX outside the repository and validate it:
   `tools/windows/validate-asset.ps1 -Path C:\temp\kairo.glb`
3. Fix what the report lists. Nothing is corrected silently. Options: `--scale 0.01`, `--rotate-z 90`, `--recalc-normals`,
   `--center-wheel-pivots`, `--lods`, `--export out.fbx`; for example
   `tools/windows/validate-asset.ps1 -Path C:\temp\kairo.glb -Options '--scale','0.01','--lods','--export','C:\temp\out.fbx'`
4. Generated meshes are normally one solid. Separate parts in Blender and name them as below before export.
5. Add the row to `assets/provenance/manifest.csv`, get a review, then commit.

Conventions: metres, tires on Z=0, centred on X=0, front towards Blender -Y (Unity +Z). Part names follow
`rvk_vehicle_<car>_<part>_lod<0-2>`; wheels are `wheel_FL/FR/RL/RR` with the pivot at the axle centre.

## Controls
Keyboard: W full throttle, S partial throttle for staging, Space launch brake, E/Q shift up/down, R start or repeat. Gamepad: right/left trigger, right/left
shoulder, Start. Touch buttons are on screen; height on
the throttle pedal sets how far it is pressed. Hold the brake to rev before green; throttle without it is a false start.

Engine speed at green matters: too low bogs, too high spins the tires; about 2,500 rpm suits the stock Kairo. Slow frames are
simulated in full with each input applied at the time it happened, and a gap over 2 s or losing focus pauses the race. The rival drives under the same rules,
with seeded reaction, launch and shift points, and no rubber-banding. Engine sound is synthesized in
`Scripts/Audio`; there are no recordings. The launch, rival and reward values are provisional balance.

The Android build reports shader warnings for URP Terrain/Lit having no supported subshader. The game uses no terrain.

## Tutorial
A player with no recorded run gets the tutorial on the first practice; the garage button repeats it. `TutorialGuide` watches a real
session through six steps: brake, revs between 2,000 and 3,200 rpm, countdown, launch, first upshift, and shifting to the finish.
It starts the countdown once the car is staged and freezes car and clock until the first manual upshift. Physics is unchanged.
A beep, a green gear and a highlighted paddle mark every later shift point. The last screen shows reaction, time, shifts made on
time and one tip chosen from the weakest part of the run.
Tutorial runs have no rival, pay no credits and set no record. Skipping counts as seen.

## Baked scenery
The garage and the strip are generated by `tools/blender/build_garage.py` and `build_strip.py` from procedural materials
(`garage_materials.py`) and primitives (`rvk_scenery.py`), with no image or model sources. Cycles bakes surface and light together,
so Unity draws them unlit: the phone pays one texture sample per pixel. The garage is three meshes (room, floor, props) with a
2048 px texture each; its shine is baked from the fixed camera. The strip repeats a 50 m road and verge and a 150 m yard, plus a
skyline ring that ignores fog. Linear sky and haze colours are shared with `ProjectSetup.cs`; change both together.

Each script also renders the panorama that the car paint reflects. Extra light panels exist only in that panorama, to shape the body.
Real-time shadows do not fall on unlit scenery; the contact shadow grounds the cars.
The dyno screen plots the Kairo torque curve, copied in `build_garage.py`: update it when the balance asset changes.

## Upgrades and dynamometer
`ScriptableObjects/Resources/PartCatalog.asset` holds every part: seven slots, two levels each, at most one part per slot.
`TuningSetup` applies them to the base vehicle: torque multipliers at 2,000 and 6,200 rpm, mass, shift time, efficiency and grip.
The balance is provisional. Estimated times come from `PerformanceEstimate`, a real simulated run with a clean launch, so they always
match the physics. All seven race parts take the Kairo from 16.57 s to 14.01 s (208 hp, 999 kg). Rivals are described under Classes and matchmaking.
The dyno run sweeps the previewed setup; `DynoChart` draws the same curve in the menu and on the workshop monitor.

## Gear change sound
During a shift the synthesizer shuts the throttle, lets the revs glide to the next gear, adds lever knocks, exhaust crackle and, with a
turbo, a blow-off; then torque returns with a short driveline shake. It is presentation only. The EditMode test writes
`Logs/audio/shift.wav` for review.

## Touch controls
`build_controls.py` renders the pedals and paddles. `UiFactory` loads them from `Art/UI/Resources/UI`. Height on the throttle still sets
its travel; an orange fill shows it. A mouse has a single pointer, so a click latches the brake; half throttle or more on green
releases it. If the car does not move, the screen says what is missing: lights, brake or throttle.

## Car textures
`build-cars.ps1` also writes two PNGs, generated by `tools/blender/car_textures.py` without any image source. The 2048 px atlas
holds occlusion, shut lines, road film and lamp patterns in front, rear, side and half-top views; all LODs share its layout, and
LOD1 and LOD2 draw shut lines there instead of modelling them. LOD1 and LOD2 panels overlap slightly to close
cracks, and phones never use LOD0, whose 3 mm gaps alias into dots. The 2048 x 256 px tire strip covers half a turn: tread, ribs and lettering.
The atlas multiplies the paint colour, so repainting a car needs no new texture. Phones import the atlas in ETC2 (Android) or ASTC (iOS); Low and Medium load it at 1024 px.

## Phone performance
Android builds contain ARMv7 and ARM64, because entry-level phones can be 32-bit only. Phones request 60 fps and start on Low with
under 3.5 GB of RAM or four cores, otherwise on Medium; a device that averages under 48 fps steps down one level at the next
scene load. Low and Medium skip HDR and additional lights; a contact shadow grounds the car without real-time shadows.

Measured 2027-01-02 on a BLU B130DL (Android 10, 32-bit, 2 GB, PowerVR GE8300), 1440x720, one automated race each:

| Level | Before | After |
|---|---|---|
| Low (selected automatically) | 62 fps, GPU 17.6 ms | 62 fps, no frame over 25 ms, GPU 14-16 ms |
| Medium | 34 fps, GPU 53.9 ms | 45 fps, GPU 39.8 ms |

"Before" Low already included the 60 fps target and the lighter LOD2. Do not touch the phone while `smoke-android.ps1` runs: a tap on GARAGE ends the run.
Two-finger input cannot be injected over adb on this phone and needs a person.

Ten-minute soak on the same phone (22 garage-and-race laps, 2027-01-02, before upgrades): no errors, 55.6-61.8 fps per lap, reserved
memory flat at 201 MB, battery 34.2 to 38.3 °C while charging. Two laps had about 40 frames over 25 ms, so heat leaves little margin.

## Code layout
`Revkora.Physics`, `Racing`, `Tuning`, `Economy` and `Blockchain` have no engine references. `Racing` advances in fixed 60 Hz
ticks and interpolates the finish crossing, so frame rate does not change times. `UI` is the only module that joins them.
Nothing in gameplay references `Blockchain`; it contains read-only ownership interfaces and in-memory mocks.

## Known problems
- An editor installed on a disk with bad blocks passed `unity editors verify` and then crashed on start with 0xC0000005.
  `verify.ps1` therefore checks the executable signature and Windows disk errors.
- Unity CLI 1.4.0: `unity install --resume --dry-run` performs a real installation.
- A newly installed editor exits without a log until its terms are accepted (`unity terms status`).

## Classes and matchmaking
`Scripts/Racing` holds the rules without engine code: `RaceRules` (classes, time categories, referee), `Matchmaker` and `RivalDriver`.
- **Time category** comes from the quicker of the predicted clean run and the best recorded time with the same setup:
  Beginner 16 s and slower, Amateur 15-16, Sport 14-15, Competition 13-14, Elite 12-13, Pro under 12. Quicker categories pay more.
- **Classes**: Street (no race-level parts), Open, Turbo and Muscle (rear drive, 3.5 L or more, no turbo) are heads-up. Index uses a
  Pro tree and a breakout at the next half second. Dial-in gives the slower car a head start and also has a breakout.
- **Rivals** are real cars with real catalog parts, legal for the class and chosen near the player's time. Nothing adapts during a race.
  Quicker categories react sooner and make smaller mistakes; some rivals leave early. Index rivals may cap torque (a throttle stop).
- **Referee**: a red light is worse than a breakout; if both lanes commit the same foul, the smaller one wins.

The structure follows real drag racing (index, dial-in, handicap, breakout, Pro and full trees), read from the
[NHRA class guide](https://www.nhra.com/nhra-101/drag-racing-classes), the [NHRA glossary](https://www.nhra.com/glossary.aspx) and
[Bracket racing](https://en.wikipedia.org/wiki/Bracket_racing). The time limits, the Street, Turbo and Muscle definitions and the index
steps are ours, scaled to these cars. The official rulebook PDF could not be read, so no safety threshold is quoted as a real rule.

## Adding a car
1. Describe its curves and panels in `tools/blender/cars/NAME.py`; names there replace the defaults of `car_surface.py`.
2. Add it to `build-cars.ps1` and to the `Cars` table and balance in `ProjectSetup.cs`.
3. Run `build-cars.ps1 -Car NAME`, then `setup-project.ps1 -Regenerate`, and add a row to the provenance manifest.

## Car looks
`VehicleStyle` on each car prefab applies a `CarLook`: paint and finish, wheel design and colour, plate text and flag. Choices live in `StyleOptions`; per-car values in `CarSave`, the flag and bought wheels in `SaveData`. Wheel designs come from `build_car.py --wheels`, drawn at 0.30 m and scaled to each car. `ProjectSetup.Dress` sets where plates and door flags sit; the door flag is draped over the body mesh, so regenerate the prefabs after changing a body. To add a flag, add its function to `build_flags.py`, its id to `StyleOptions.Flags` and its name to `Strings`. Flags that need a coat of arms (Mexico, Brazil, Ecuador and others) are not included yet.

## Cups
`Cup` (Racing) rebuilds the whole bracket from class, player time and seed, so `CupSave` stores only those plus the round. Rivals come from the normal `Matchmaker`; later rounds only raise driver skill. `GarageService` owns entry, the setup lock, the settlement of each round and the trophies. Changing vehicle data, parts or matchmaking changes the rivals of a cup already in progress.

## Race cameras
`RaceCamera` moves along one path between the chase view and the front of the car: backwards when the strip opens or a cup round starts, forwards after a win. Pedals or START skip the opening shot, and the clock never waits for it. `Celebration` holds the confetti and the title trophy.

## Interface style
`UiFactory` owns the look of every screen: 12 px panel corners, 8 px button corners, 1.5 px outlines, no gradients. Filled orange is the main action, an orange outline is the chosen option. Shapes come from `python tools/art/build_ui.py OUT_DIR`.

Text uses Inter Regular, SemiBold and Bold (`Art/Fonts`, licence beside them). `setup-project.ps1` makes the static SDF fonts when they are missing; to add characters, edit the list in `ProjectSetup.Inter`, delete the three `SDF.asset` files and run it again. A test checks that every text in both languages can be drawn.

The trophy is made by `tools/blender/build_trophy.py` from the corners of the brand mark. Its first material is the metal of the category.

## Graphics levels
| Level | Image | Meant for |
| --- | --- | --- |
| Low | 75 % render size, no shadows, 1024 px car atlas | Entry-level phones (measured on a BLU B130DL) |
| Medium | Full size, 2x MSAA, shadows | Mid-range phones (not tested yet) |
| High | Rich car paint, 4x MSAA, HDR glow, modelled shut lines, 2048 px car atlas, quarter-size floor reflection | Strong phones, modest PCs (phones not tested yet) |
| Ultra | As High, with sharper reflection, 4096 px shadow map and detail kept further away | Recent flagship phones (not tested yet), PCs with a dedicated GPU |

`DeviceTier` makes the first guess; `PerformanceProfile` steps down when a scene averages under 48 fps and up after a race with GPU time under 6 ms. Limits for devices we have not measured are estimates. `SceneQuality` switches paint, glow and reflection.

Car paint uses `Art/Shaders/CarPaint.shader` on every level. Low and Medium compile to the same lighting as URP Lit. High and Ultra turn on `_RVK_RICH_PAINT`: a clear coat that mirrors the lamps sharply, metal flakes fixed to the panel (they fade with distance instead of flickering) and a colour that deepens towards the edges. Metallic finish has coat and flakes, gloss only the coat, matte neither.

Compare looks on a PC: `smoke.ps1 -Quality 0|1|2|3`. Measure speed only on real devices: `smoke-android.ps1 -Quality N -SoakMinutes 1`.

BLU B130DL, one minute per setting, 2027-01-02: Low 61 fps, High 26-31 fps, Ultra 25-26 fps. On Low the reported GPU time stays at 15-17 ms with 0.75, 0.6 and 0.5 render size, so it includes waiting for the display and does not prove a GPU limit. Short drops (one lap in about ten, down to 45-48 fps) also happen at 0.6; their cause is not known yet.

## iPhone
`tools/windows/build.ps1 -Target iOS` writes an Xcode project to `game/unity/Builds/iOS/REVKORA`. Files copied from Windows lose their execute permission, so pack them with it or run `chmod -R 755` on the Mac. Open `Unity-iPhone.xcodeproj`, choose your own team under Signing & Capabilities, connect the phone and press Run. No signing data belongs in this repository. Not built on a Mac yet.
