# Ridgeline Jam

A 2.5D off-road truck game made in Unity. Haul the cargo from A to B over hills, logs, mud and gaps,
land your jumps clean, and race your own ghost. Levels are generated from a seed, so any good run can be
shared as a short code like `RJ-MD-B0G3H9`.

**Play in your browser:** https://ovidiua2003.github.io/ridgeline-jam/  
**Download for Windows or Linux:** see [Releases](../../releases).

![Ridgeline Jam](Assets/WebGLTemplates/Ridgeline/splash.jpg)

## Controls
| | Keyboard | Controller |
|---|---|---|
| Gas | W / Up | RT / A |
| Brake / reverse | S / Down | LT |
| Tilt nose up / down | A D / Left Right | Left stick / D-pad |
| Respawn at checkpoint | Backspace | Y |
| Restart | R | |
| Ghost on/off | G | Back |
| Menu | Esc | Start |

On phones, tablets and touch screens, on-screen buttons appear: lean back / forward bottom left, brake and gas
bottom right, Pause / Respawn / Ghost on the left (Settings → Display → Touch controls: Auto, Always or Off).

## Features
- Seeded random levels in nine themes (forest, autumn, pine, desert, snow, city, neon, moon, stunt park) and three difficulties, plus a hand-built Test Track
- Cargo that can bounce out, truck damage with dents, ghost replays, checkpoint splits, medals
- Graphics settings from Low to Ultra: textures, glossy paint, reflections, ambient occlusion, depth of field, motion blur and a detailed truck model

## Building it yourself
Requirements: Unity **6000.6.12f1** (Unity 6) with *Windows*, *Linux* and *Web* build support modules.

1. Open the project in Unity.
2. Run **Ridgeline → Build Game** once. It generates the scenes, materials and textures.
3. Press Play in the `Boot` scene.

Optional: import the free Asset Store ["Pickup model"](https://assetstore.unity.com/packages/3d/vehicles/land/pickup-model-135387)
into `Assets/Pickup` (models, materials, textures, prefabs only) and run Build Game again to get the detailed
truck on High and Ultra. See [CREDITS.md](CREDITS.md) for why it isn't in the repository.

### Releasing
| What | How |
|---|---|
| Web (GitHub Pages) | **Ridgeline → Build → Web**, then `powershell -ExecutionPolicy Bypass -File Tools\release\deploy-pages.ps1` |
| Windows installer, portable zip, Linux package | **Ridgeline → Build → Windows** and **→ Linux**, then `powershell -ExecutionPolicy Bypass -File Tools\release\make-release.ps1 -Publish` |

The release script uses [Inno Setup 6](https://jrsoftware.org/isdl.php) for the Windows installer and the
[GitHub CLI](https://cli.github.com) to publish. The version number is *Version* in Player Settings; raise it before each release.

## Credits
All third-party art, sounds and fonts are CC0 or OFL; see [CREDITS.md](CREDITS.md).
