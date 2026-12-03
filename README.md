# Crossfire Ring

2D pixel-art capture-the-flag shooter for .NET 8 and MonoGame (DesktopGL). Three stacked play areas
(rooftops, street, sewer), a wrap-around ring map, and a sniper system where you hide in cover and shoot
across the circle into the background.

## Run

```
dotnet run --project src/CrossfireRing           # the game window
dotnet run --project src/CrossfireRing.Headless  # simulation checks, exits non-zero on failure
```

Requires the .NET 8 SDK. MonoGame comes from NuGet (`MonoGame.Framework.DesktopGL`) and restores on build.
No content pipeline: every sprite, tile and glyph is generated at runtime, so there is nothing to compile
into `.xnb` files.

## Projects

| Project | Role |
| --- | --- |
| `CrossfireRing.Core` | Engine and game, no MonoGame reference. ECS, input, physics, rendering abstractions, simulation, renderers. |
| `CrossfireRing` | MonoGame DesktopGL host: window, devices, texture upload, 640x360 surface scaled to the window. |
| `CrossfireRing.Headless` | Runs the real simulation with no graphics device: ten assertions, no image code. |
| `CrossfireRing.Debug` | **Developer tools only.** CPU rasterizer, PNG capture, sprite and glyph sheets, bot match statistics. |

The debug project is deliberately outside the shipping path: nothing in Core, the host or the headless harness
references it, and the solution maps it to Debug configuration only, so `dotnet build -c Release` never
compiles or emits it.

## Debug tools

```
dotnet run --project src/CrossfireRing.Debug -- --png artifacts     # world.png and scope.png
dotnet run --project src/CrossfireRing.Debug -- --sheet artifacts   # sprites.png and font.png
dotnet run --project src/CrossfireRing.Debug -- --match --ticks 36000
```

| Flag | Meaning |
| --- | --- |
| `--scale <n>` | frame upscale, 1-8 (default 3) |
| `--sprite-scale <n>` | sprite sheet cell scale (default 8) |
| `--glyph-scale <n>` | font sheet cell scale (default 6) |
| `--ticks <n>` | frames before a capture (default 90); match length for `--match` (default 36000 = 10 min) |

`--png` and `--match` call `ImageRenderer`, which implements `IRenderer` against a pixel buffer, so the capture
receives exactly the `WorldRenderer` and `HudRenderer` calls the window receives: same cameras, clip rects,
sprites, tint and text. `PngWriter` is a small RGBA8 encoder using the BCL's zlib, so no image library is
needed. `--sheet` lays every sprite and glyph out at a large integer scale with labels, which is what to compare
against reference art. `--match` reports kills, flag pickups, carrier deaths, captures, score, rounds won and
live head-count, and exits non-zero if a bot-only match produces no capture.

## Controls

| Input | Action |
| --- | --- |
| A / D | run |
| W / S | climb ladders and manholes |
| Space | jump |
| Left mouse | fire rifle |
| E | enter or leave the sniper nest you are standing at |
| Mouse | aim inside the scope |

## Architecture

One direction of dependency: `CrossfireRing` -> `CrossfireRing.Core` <- `CrossfireRing.Headless`, with
`CrossfireRing.Debug` consuming Core as well.

### ECS (`Core/Ecs`)

- `World` owns entities, archetypes and queries. Entities are `{Id, Version}` handles; a stale handle is a
  cheap no-op instead of aliasing a recycled slot.
- An `Archetype` is one component signature. Each component type lives in a dense `ComponentColumn<T>` array,
  so a query walks linear memory per component (structure of arrays across components) with swap-remove
  keeping storage tight. `Archetype.Count` is the single source of truth for row counts.
- Queries are span callbacks (`ForEach<T1..T5>(Span<Entity>, Span<T1>, ...)`): no per-entity objects, no
  virtual dispatch inside the hot loop, no allocation.
- Structural changes (create/destroy/add/remove) are never issued from inside a query. Systems that detect
  deaths or spawn bullets stage the work; `CleanupSystem` applies it at the end of the tick.

### Input (`Core/Input`)

`IInputSource` produces an `InputState` of held and edge-triggered semantic `GameAction` bits. Key codes never
reach the simulation. `KeyboardState` is translated once in the host, and `BotBrainSystem` writes the very same
`PlayerInput` component for AI soldiers, so players and bots run identical movement, combat and sniper code.

### Physics (`Core/Physics`)

`IPhysicsWorld` does axis-separated AABB sweeps. `BoxPhysicsWorld` resolves X then Y with a two-pass push-out,
so corners cannot tunnel. The three play areas are separate collision layers. Solids near the map seam are
duplicated at build time, which removes wrap special cases from the sweep entirely.

### Rendering (`Core/Rendering`, `Core/Game/Rendering`)

`IRenderer` is the whole drawing surface the game knows: camera, clip, sprite, world rect, screen rect, line,
text. `Core` never references MonoGame. `Core` owns the art as pixel data (`SpriteArt`, `GlyphFont`); the host
uploads those bitmaps to textures and the debug project's `ImageRenderer` blits them directly, so both backends
draw identical pixels. `Camera2D` carries its own screen `Origin`, which is how the same world code draws the
"your six" inset into a sub-rectangle. The ring needs no wrap maths in the renderer: the draw loop emits three
translated copies and lets the surface clip.

### Systems (schedule order)

`BotBrain` -> `Movement` -> `Animation` -> `Combat` -> `Sniper` -> `Ctf` -> `Death` -> `Cleanup`.

## The ring and the sniper

- The map is a 3840 px strip where every horizontal position wraps, so it *is* a circle.
  `Wrap.Antipode(x) = x + width/2 (mod width)`.
- Standing at a nest and pressing E anchors you: you enter a `Sniper` archetype, which is exactly the
  component a sniper query looks for. A soldier in that archetype is hidden from other snipers.
- The scope camera is centred on the antipode and has `FlipY = -1`, so the far side of the ring appears upside
  down through the lens: the geometry is honest, and it reads instantly as "the other side of the circle".
- Aim is a world point on the far side. A shot is a hitscan against body boxes at that point; a solid in the
  way eats the round. Firing exposes you for 1.3 s, during which a countersniper can take you.
- The cost is positional: you can only see the arc opposite your nest, so the nest you pick decides who you
  can shoot. While you are looking away, anyone walking up on the nest can simply shoot you, which is why the
  scope draws a "your six" inset of your own surroundings.
- A round is first to 5 captures (`Tuning.CaptureScore`); round wins are tracked separately so a finished
  round does not erase the match result.

## Bots

Bots hold no privileged state: they write the same `PlayerInput` bits a player does, and every system treats
them identically. Their objective loop is intentionally small:

- Attackers head for the enemy flag's *actual* position: the base while it sits at home, otherwise the carrier
  or the drop point. Chasing a dropped flag is what makes contested matches resolve.
- A carrier inverts its goal and runs the flag home, refuses to stop at nests, and keeps firing only at what is
  in front of it.
- Bots fire only with a clear bullet path and only at targets ahead on their route, in bursts rather than
  holding the trigger. They never stop moving to trade shots.
- Sniper-role bots pick a nest on their layer, hold it for 5-10 s (the hold timer runs while scoped), then push
  to the flag and cycle back.
- Ladder routing presses climb only once actually on the rungs, and the step probe samples two body heights so
  a 7 px plank step still triggers a jump.

Measured with `--match` (12 soldiers, no human input): a 10 minute match now produces ~17 pickups and 5
captures and ends 3-2; 30 minutes produces 79 pickups, 20 captures, 2 round wins.

## Status

Implemented: ring map with three layers and ladder routing, rifle combat, projectile physics, sniper nests,
antipodal scope with hitscan and exposure, CTF pickup/return/capture/scoring, bot attackers and sniper bots,
respawn, HUD and scope overlay, procedural pixel art and font, CPU rasterizer with PNG capture and art sheets.

Verified: the solution builds clean, `CrossfireRing.Headless` drives the real simulation (input to physics to
combat to scoring) with ten assertions, `--png` output is how the HUD and scope layout were checked (that pass
found and fixed a blank "your six" inset and two HUD collisions), and `--match` is how the bot stalls were
found and fixed: bots froze at rifle range, shot into wrecks, never left nests and never carried a flag home.

The MonoGame window itself is still unverified here: this environment has no GPU or display, so the host exits
while creating the graphics device. The software renderer reproduces the same draw calls, but it is not the
GL path, so give the window a look on a machine with a real display.

Art fidelity is also unchecked against reference material: the sheet renders a 16x28 soldier with helmet,
plate carrier, backpack and rifle, but the palette is flat (no camo dithering) and the rifle has no separate
suppressor, magazine or stock at this resolution.

Not implemented: authoritative multiplayer/netcode (the simulation is already single-owner and fixed-step to
make that the next step), sound, menus, sprite asset pipeline, pathfinding beyond direct routing, and
persistence.
