# RidgelineJam: design notes

2.5D side-on truck game (Unity 6000.6, URP). Point A to B runs over jumps and obstacles, with a realistic-ish look, built for Windows PC.

## Standing decisions
- **Camera:** seen from above with the truck driving right (+X), the camera sits at about **7–8 o'clock**, on the viewer's side and swung back behind the truck. It is not a flat parallel side view. It looks down at about **5°**. This lives in `CameraRig.yaw` (default 40°) and `CameraRig.pitch` (default 5°).
- **Controls:** gas and brake are separate from tilt.
  - Gas: W / ↑ / Right Trigger / A (south) button
  - Brake & reverse: S / ↓ / Left Trigger
  - **Tilt:** A / D, ← / →, left stick or d-pad. Right leans forward (nose down), left leans back (nose up). Tilt works on the ground (light) and in the air (strong).
  - Backspace / Y: last checkpoint. R / Start: restart.
- **Physics:** 2D physics (Rigidbody2D + WheelJoint2D) with 3D visuals, gravity scale 1.6, 100 Hz physics.
- **Hook:** loose cargo crates in the bed. Each crate delivered takes 2 s off the final time.
- **Core loop:** clean landings give a speed boost; failing costs almost nothing (instant restart, checkpoints); medals and best times.

## Level
`Ridgeline > Build Test Track` regenerates `Assets/Scenes/TestTrack.unity` from `RidgelineSceneBuilder.H(x)`.

## Audio
- `Assets/Audio`: impacts (wood, metal, landings, crate smash) come from **Kenney "Impact Sounds"** (CC0, kenney.nl), processed by `Tools/kenney_mix.py` from the raw pack in `SoundSources/` (not in git). Engine, tires, wind and chimes are synthesized by `Tools/make_sfx.py`.
- The level builder loads every variation it finds by file-name prefix (`wood_log_hit_*`, `wood_knock_*`, `metal_hit_*`, `land_thump_*`), so you can add or replace files freely.
