# Asset Production Pipeline
## Workflow
Brief + silhouette sketches → original multi-view reference sheet → review consistency/originality → generate or hand model → Blender cleanup/retopology → modular separation → UV/PBR → export → import Unity → device profiling → review + provenance. Generated mesh is a draft, never assumed game-ready.
Higgsfield may be used through an authorized team account; do not distribute credentials. Meshy/Tripo/Blender are alternatives for authorized references. Validate current terms, licenses and right to commercial use/derivatives for all input and output. No assumption that an AI model confers exclusive copyright or that CC0 removes trademark rights.

## Practical target budgets (starting point; verify on devices)
| Asset | LOD0 | LOD1 | LOD2 | Notes |
|---|---:|---:|---:|---|
| Hero vehicle | 30–50k tris | 15–25k | 5–10k | 2 material sets max where practical |
| Race rival | 15–25k | 8–12k | 3–5k | profile many spectators separately |
| Track prop | 0.3–3k | 0.1–1k | billboard if suitable | share atlas |
Car PBR 1–2k mobile textures initially; hero 2k–4k PC only if measured. Optimize draw calls, overdraw, shaders, batching, GPU memory. No photogrammetry-size meshes in runtime. Prefer texture compression platform defaults, bake detail into normal maps. Separate source vs export.
Blender units meters; consistent scale/origin, axes converted during export and validated in Unity (Y up, Z forward). Apply transforms, no unintended negative scales; wheel pivots at axle centers, chassis centered. Collider simplified separately (boxes/capsules/convex hull), model not collider by default. Mesh groups: chassis, wheel_FL/FR/RL/RR, hood, bumpers, spoiler, brake, engine placeholder; engine bay optional. Swappable slot compatibility, attachment anchors, LODs and UV0. Test wheel rotations and steering, materials, normals, collisions and lightmap/UV as needed. 
Export editable .blend and FBX for Unity (or GLB for transfer), PNG/TGA maps; texture channels documented (baseColor sRGB; normal/roughness/metallic linear); validate import settings. Name rvk_vehicle_kairo_c1_body_lod0 etc. Use Git LFS for large licensed binary assets; only commit authorized assets, not paid library redistribution.

## QA checklist
- Multi-view shape consistent and original; no logos or identifiable proprietary design.
- Source and licenses recorded; commercial use and redistribution allowed for repo visibility.
- Mesh normals, topology, UV, pivot, scale, slot identifiers and LOD validated.
- PBR materials correct; draw calls/framerate/memory measured on representative PC/mobile.
- Reimport reproducible; source saved; screenshots and review.
- Asset manifest entry updated and reviewer approved.

See assets/provenance/manifest.csv and PROMPTS.md. CC0 libraries such as Poly Haven or Quaternius may help with placeholders, individually check license and specific terms. Keep generated variants in local/private storage until reviewed.
