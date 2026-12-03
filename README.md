# Crossfire Ring

2D pixel-art capture-the-flag shooter for .NET 8 and MonoGame (DesktopGL). Three stacked play areas
(rooftops, street, sewer), a wrap-around ring map, and a sniper system where you hide in cover and shoot
across the circle into the background.

## Run

```
dotnet run --project src/CrossfireRing           # the game window
dotnet run --project src/CrossfireRing.Headless  # headless simulation checks, exits non-zero on failure
```

Requires the .NET 8 SDK. MonoGame comes from NuGet (`MonoGame.Framework.DesktopGL`) and restores on build.
No content pipeline: every sprite, tile and glyph is generated at runtime, so there is nothing to compile
into `.xnb` files.

## Looking at a frame without a GPU

The desktop host needs a display and a GL context. For machines without one, the harness can rasterize the
real frame on the CPU and write it as a PNG:

```
dotnet run --project src/CrossfireRing.Headless -- --png artifacts
# wrote artifacts/world.png (1920x1080)
# wrote artifacts/scope.png (1920x1080)

--png <dir>    output directory (default: artifacts)
--scale <n>    nearest-neighbour upscale for viewing, 1-8 (default: 3)
--ticks <n>    simulation frames to run before the capture (default: 90)
```

`ImageRenderer` implements `IRenderer` against a pixel buffer, so the capture receives the same
`WorldRenderer` and `HudRenderer` calls the window receives: same cameras, clip rects, sprites, tint and text.
`PngWriter` is a small RGBA8 encoder using the BCL's zlib, so the harness needs no image library. The art
itself lives in `Core/Rendering/SpriteArt.cs` and `GlyphFont`, and the MonoGame host uploads those bitmaps to
textures, which is what keeps the two renderers drawing identical pixels.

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

Three projects, one direction of dependency: `CrossfireRing` (MonoGame host) -> `CrossfireRing.Core` <-
`CrossfireRing.Headless`.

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
text. `Core` never references MonoGame. Two backends implement it: `MonoGameRenderer` draws into a 640x360
render target that the host point-scales to the window, and `ImageRenderer` (headless) rasterizes into a CPU
buffer for PNG capture. `Camera2D` carries its own screen `Origin`, so the same world code can draw a view into
a sub-rectangle such as the "your six" inset. The ring needs no wrap maths in the renderer: the draw loop
emits three translated copies and lets the surface clip.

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

## Status

Implemented: ring map with three layers and ladder routing, rifle combat, projectile physics, sniper nests,
antipodal scope with hitscan and exposure, CTF pickup/return/capture/scoring, bot attackers and sniper bots,
respawn, HUD and scope overlay, procedural pixel art and font, CPU rasterizer with PNG capture.

Verified: the solution builds clean, `CrossfireRing.Headless` drives the real simulation (input to physics to
combat to scoring) with ten assertions, and the PNG capture is how the art, HUD and scope layout were checked:
that pass caught and fixed a blank "your six" inset (its camera drew in its own coordinate space, outside the
clip rectangle) and two HUD collisions in the scope overlay.

The MonoGame window itself is still unverified here: this environment has no GPU or display, so the host exits
while creating the graphics device. The software renderer reproduces the same draw calls, but it is not the
GL path, so give the window a look on a machine with a real display.

Not implemented: authoritative multiplayer/netcode (the simulation is already single-owner and fixed-step to
make that the next step), sound, menus, sprite asset pipeline, pathfinding beyond direct routing, and
persistence.
