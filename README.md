# Crossfire Ring

A 2D pixel-art capture-the-flag shooter set on a wrap-around ring map. The game is built with .NET 8, MonoGame, and a data-oriented ECS.

## Prerequisites

- .NET 8 SDK
- A desktop environment supported by MonoGame DesktopGL

## Build and run

From the repository root:

```sh
dotnet restore
dotnet build
dotnet run --project src/CrossfireRing
```

The initial project is a minimal, runnable MonoGame shell. Game systems and ECS components can be added under `src/CrossfireRing` as the design takes shape.
