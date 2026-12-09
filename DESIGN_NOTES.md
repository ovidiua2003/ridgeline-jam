# RidgelineJam: design notes

2.5D side-on truck game (Unity 6000.6, URP). Point A to B runs over jumps and obstacles, with a realistic-ish look, built for Windows PC.

## Standing decisions
- **Camera:** seen from above with the truck driving right (+X), the camera sits at about **7–8 o'clock**, on the viewer's side and swung back behind the truck. It is not a flat parallel side view. It looks down at about **5°**. This lives in `CameraRig.yaw` (default 40°) and `CameraRig.pitch` (default 5°).
- **Controls:** gas and brake are separate from tilt.
  - Gas: W / ↑ / Right Trigger / A (south) button
  - Brake & reverse: S / ↓ / Left Trigger
  - **Tilt:** A / D, ← / →, left stick or d-pad. Right leans forward (nose down), left leans back (nose up). Tilt works on the ground (light) and in the air (strong).
  - Backspace / Y: last checkpoint. R: restart. Esc / Start: pause menu. G / Back: ghost.
- **Physics:** 2D physics (Rigidbody2D + WheelJoint2D) with 3D visuals, gravity scale 1.6, 100 Hz physics.
- **Hook:** loose cargo crates in the bed. Each crate delivered takes 2 s off the final time.
- **Core loop:** clean landings give a speed boost; failing costs almost nothing (instant restart, checkpoints); medals and best times.

## Levels
- **Scenes:** `Menu` (title screen) and `Game`. `Ridgeline > Build Game (Menu + Game scenes)` regenerates both, plus `Assets/Level/LevelKit.asset` and the Log/Checkpoint/Finish prefabs.
- **The Game scene builds its level at runtime** (`LevelLoader`), from `LevelSession.Current`: either the hand-made **Test Track** (`TestTrackLevel.H(x)`) or a **generated level** (`LevelGenerator`).
- **Level codes:** `RJ-<E|M|H>-<6 chars>` (difficulty + 30-bit seed in Crockford base 32). The same code always builds the same level, including the scenery. Best times and ghosts are stored per level.
- **Generator pieces:** hills, bump runs, climbs, descents, mud climbs, log piles, tabletops and gap jumps. Gaps are sized from an assumed launch speed (×0.72 margin). Medium and Hard get a summit + big-jump set piece at about 62% of the course. Checkpoints sit on flat pads. Medal times come from a per-piece speed estimate.
- **If you change the generator, bump `LevelGenerator.Version`.** That keeps old best times and ghosts from attaching to levels that now look different. Saved codes will then build the new layout.

## Audio
- `Assets/Audio`: impacts (wood, metal, landings, crate smash) come from **Kenney "Impact Sounds"** (CC0, kenney.nl), processed by `Tools/kenney_mix.py` from the raw pack in `SoundSources/` (not in git). Engine, tires, wind and chimes are synthesized by `Tools/make_sfx.py`.
- The level builder loads every variation it finds by file-name prefix (`wood_log_hit_*`, `wood_knock_*`, `metal_hit_*`, `land_thump_*`), so you can add or replace files freely.

## Art
- Truck: Kenney **Car Kit** `truck` (green pickup, CC0) in `Assets/Art/Vehicles`. The builder scales it to a 2.35 m wheelbase, faces it +X, and moves its wheel meshes onto the physics wheels. Its collision boxes (chassis, hood, cab, tailgate) and bed/crate slots are in `RidgelineSceneBuilder.ModelSpec`. If the model is missing, the builder falls back to the box truck.
- Scenery: Kenney **Nature Kit** (CC0) in `Assets/Art/Nature`: pines, rocks, bushes, stumps, grass and logs. The layout is seeded, so every rebuild gives the same scenery. The ground reaches back to z = 26 for the forest. A dirt or mud "road" strip runs where the truck drives. Raw packs are in `ArtSources/` (not in git).
