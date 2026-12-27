# Chamado do Dever 4

## Campaign scene inspection

The English PC DVD provides eight campaign zones for the first hour of the local reference recording. The private camera tracks inspect static geometry. The scripted events, character models, player controls, effects and live weapon systems are still pending.

| Converter profile | Zone file | Private scene | Triangles | With texture |
| --- | --- | --- | ---: | ---: |
| cod4-fng | killhouse.ff | fng | 276,513 | 272,259 |
| cod4-cargoship | cargoship.ff | cargoship | 340,388 | 329,466 |
| cod4-coup | coup.ff | coup | 364,900 | 346,513 |
| cod4-blackout | blackout.ff | blackout | 242,836 | 221,099 |
| cod4-armada | armada.ff | armada | 321,006 | 310,039 |
| cod4-bog_a | bog_a.ff | bog_a | 217,966 | 205,003 |
| cod4-hunted | hunted.ff | hunted | 288,003 | 245,470 |
| cod4-ac130 | ac130.ff | ac130 | 282,237 | 274,975 |

Use the harness `StaticMeshConversionTests` CLI with the scene cook and character physics options enabled. The level command takes an original zone directory, the matching private IWD texture library and a new absolute destination. Each profile checks the IWffu100 v5 header, decompressed size and SHA-256 before reading the world tables. The surface reader validates the material references, local indices and vertex positions in each surface's bounds. The multiplayer `cod4` profile remains separate.

```text
windows-level cod4-fng <zone-directory> <texture-library> <new-level-directory>
scene-footage <level-directory> <camera.json> <new-capture-directory> 0.0254
```

The second command takes absolute paths. Each prepared scene lives under `private/<scene>` with `level.json`, `hmodel/`, `htex/` and an authored `camera.json` track. Source coordinates are Z-up, in inches. The camera inspector maps them to metres and captures the unlit Helengine Core view at 960 × 540 and 25 fps. Its output is a silent `scene.mp4`. In `SceneFootage.Surfaces`, the four helper materials `wc/caulk_shadow`, `wc/shadowcaster`, `wc/hdrportal_darken` and `wc/hdrportal_lighten` still undergo HELE model and index-count checks. The inspector omits them from the color pass. These surfaces remain in the level data.

Of 1,506 surface materials, 1,409 have textures. The 128 entries with `inferredFrom` rely on a same-name model material. The converter can extend this association within a campaign zone when two color-map slots share an explicit positive image reference and agree on one image name. These associations need visual review. Missing textures and the absent water and lighting passes can leave gray or black areas.

### F.N.G. rules and evidence

The first position comes from `killhouse.ff`, script `maps/killhouse.gsc`. Its `main` sets `short_training` and selects `inside_start`. That function uses the named script origin (3072, −1155, 4) and yaw 100.9°. The camera track adds an estimated eye height of 60 inches. The following camera points are inspection poses. No native single-player movement or collision parameters have been established.

The script path through `door_to_rifle_handler` and `rifleTraining` checks G36C reserve ammo, then station one and aim. In `common.ff`, `maps/_utility.gsc` defines `isADS` as a strict value above 0.5. In `killhouse.ff`, `maps/killhouse_code.gsc` uses this test in `new_look_wait_for_target` for the initial high and low targets. The PC inversion prompt can repeat the pair once. For the three lane dummies, `targetDummyThink` rejects a hit from outside the station and aiming during mandatory hip fire. The timed drill in `maps/killhouse.gsc` uses `rifle_timed_shooting` and `timedTargets`. A ten-second round requires at least seven hits. The next target differs from the previous one, with a 0.1-second pause after each hit. The original recording shows these exercises. It contains no control log to verify native frame timing.

The private `fng/FngRules.cs` file isolates the weapon, station and timed-round decisions. The caller supplies the collision result, aim fraction, random candidate indices and time elapsed since the round began. At exactly ten seconds the host's event order determines whether a hit arrives before the timeout. The script provides no native tie-break evidence. The synthetic checks in `fng/FngRulesChecks.cs` cover the thresholds, duplicate notifications, retry conditions and timeout. They run as a standalone pair of C# sources with the .NET 9 SDK. These checks do not drive the scene videos.

## Legacy Crash preview

Open `Abrir.cmd` on Windows with .NET 9 Desktop x64 and a Direct3D 9 Shader Model 3 adapter. The local distribution lives under `private/app` and `private/level`. The latter contains the map manifest and its HELE models and textures. Both directories and the reference frame are private.

Press F for capsule physics and Space to jump from support. WASD moves horizontally. In free camera mode Q and E descend and ascend and Shift accelerates. The arrows turn and tilt, R resets the pose and Escape exits. Only the active window receives controls.

## Motion references

iw3mp.exe, SHA-256 c7a5f9b296f23efa9055868c58afde986b0bd0d45533de667b11fe01d800b3e4. Registration in sub_4bd380, sub_4077b0 and sub_409620. The mp_crash.ff worldspawn has no gravity override. The fallback in sub_4dffa0 at 0x6dd8f4 is 800. Player update paths sub_4a9300 and sub_4a8020 copy gravity and speed. The ground path sub_40f7f0 uses sub_40f090 for speed and sub_407df0 for jump gating. The initial jump uses sub_407b70 and sub_401050. The velocity average is in sub_415040 with binary64 0.5 at 0x709998. The supplied antfarm configurations change speed and strafe scaling. They are outside this stock profile.

The unmodified targets use 190 inches/s forward, a 0.7 reverse factor and a 0.8 lateral factor. The first launch uses sqrt(2 × 800 × 39) inches/s. The path uses 0.0254 × (sqrt(2 × 800 × 39) t − 400 t²) metres at t seconds. The profile samples at 120 Hz for validation. The 500 ms interval and rising edge are included in the desktop controls. The tests exclude repeated-jump slowdown, ladders, stance, weapons and custom server settings.

These are native routines with no recovered class names. The reference file `motion-check.json` holds a derived flat-ground jump trajectory. Original gameplay recordings are still needed to assess fidelity. Capsule dimensions remain approximate.

### Ground and air movement

In `iw3mp.exe`, `sub_409620` registers friction and stop speed (0x70a910 and 0x6f8b10). `sub_4aa960` and `sub_410fc0` establish standing height code 60. `sub_40f7f0` selects 9/s at 0x6bd654, then uses `sub_40e8b0` for drag and `sub_40ec00` for acceleration. The air path runs through `sub_40f6d0`, `sub_40eeb0` and `sub_40ec00`. The 50 inches/s threshold in `sub_40eb90` (0x6bd7e8) exceeds the ordinary per-tick increment of 14.25 inches/s at 120 Hz.

Ground drag removes `max(speed, 100) × 5.5 × dt` inches/s, stopping at zero. Speeds below 1 inch/s are cleared. Acceleration along the command is capped by both the remaining projected speed deficit and `max(target, 100) × 9 × dt`. In the air the profile uses 1/s, a 190 inches/s full target in every direction and zero drag. No matching override was found in the local Crash scripts and configs inspected. Live settings, landing penalties, ladders and special movement states remain unverified.

The shared C# motor reads the settings from `scene.json`. The 46 checkpoints in `ground-check.json` cover five consecutive one-second commands on level ground (forward, release, forward, reverse, release). Position and speed tolerances are 0.001 m and 0.001 m/s. Air steering and slopes need separate reference traces.

### Running the scene

`Abrir.cmd` passes the project’s `scene.json` as an explicit profile. Edit its Physics section and relaunch to change the capsule without rebuilding. NonSolid selects surfaces excluded from the contact mesh independently of rendering. This uses visible level geometry as an approximation to the original collision data. See [the plugin documentation](../helengine.plugins/helengine.character.runtime/README.md). Use `--test-physics new.png --scene scene.json` after the level path to check the initial camera, grounding and movement with the supplied profile.

This is an exploratory scene in Helengine Core. The camera uses an approximate scale and an initial view chosen for inspection. Lighting is unlit with a solid sky. Geometry is limited to static level surfaces. Gameplay rules, weapons, multiplayer and campaign logic are pending. The C# desktop host is separate from the native C++ game build.

The project shares the desktop host in `../demake-harness/src/WindowsScene`. See [Windows conversion](../demake-harness/src/StaticMeshConversion/Windows.md) for the private level build with profile `cod4`, engine dependencies and verification. The executable takes the absolute directory of this edition's level as its first argument. Add `--capture new.png` for the offscreen camera regression.
