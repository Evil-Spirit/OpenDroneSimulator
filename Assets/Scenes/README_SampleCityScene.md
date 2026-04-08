# Sample City Scene — Setup Guide

## Quick Start

1. Open the project in **Unity 2021.3 LTS** or later (Built-in render pipeline).
2. Open the scene: `Assets/Scenes/SampleCityScene.unity`
3. Press **Play** — the entire city, drone, and camera are generated automatically.

## What Gets Created at Runtime

| Element | Details |
|---|---|
| Ground | 200×200 m grass-coloured plane |
| Road grid | Grey flat boxes forming a 4×4 city-block grid |
| City buildings | 3–12 floors, varied colours, flat roof caps |
| Warehouse district | Top-right quadrant — large sheds + containers |
| Shipping containers | 12 standard-sized containers (6×2.4×2.6 m) scattered around |
| Wooden crates | 40 crates of random size (0.5–1.2 m) |
| Street bollards | 60 yellow bollards scattered across the level |
| Perimeter fence | Posts + two horizontal rails around the whole area |
| Drone | Built by `DroneBuilder` — body, 4 arms, motor nacelles, prop discs |
| Chase camera | Smooth follow-cam offset behind and above the drone |
| Directional light | Warm sun (52° elevation) with soft shadows |
| Fog | Exponential-squared, matches sky ambient colour |

## Controls (keyboard / mouse)

| Key / Input | Action |
|---|---|
| **W / S** | Throttle up / down |
| **A / D** | Yaw left / right |
| **Arrow ↑ / ↓** | Pitch forward / back |
| **Arrow ← / →** | Roll left / right |
| **Mouse X** | Roll (when RMB not held) |
| **Mouse Y** | Pitch |
| **RMB + Mouse X** | Yaw via mouse |
| **LMB held** | Throttle increment |
| **Joystick** | Auto-detected; Mode 2 layout (left stick = throttle/yaw, right = roll/pitch) |

## Changing the Layout

Select the **LevelGenerator** GameObject in the Hierarchy and adjust Inspector fields:

| Field | Effect |
|---|---|
| `worldSize` | Play-area side length (metres) |
| `seed` | Change for a different city layout |
| `cityBlockColumns / Rows` | Number of city blocks in each direction |
| `floorRange` | Min / max floors per building |
| `buildingsPerBlock` | Density of buildings per block |
| `crateCount / containerCount / bollardCount` | Prop density |
| `droneSpawnOffset` | Where the drone spawns |
| `cameraOffset` | Chase camera position relative to drone |

Enter play mode after any change to regenerate. You can also call `CityLevelGenerator.Generate()` from an Editor script for in-Editor preview.

## Adding More Level Types

`LevelGenUtils` (in `Assets/Scripts/LevelGen/LevelGenUtils.cs`) contains all reusable
building-block functions (`SpawnBox`, `SpawnBuilding`, `SpawnCrate`, `SpawnContainer`,
`SpawnFenceSegment`, `ScatterObjects`, `GridObjects`, `CreateGround`, etc.).

To create a new level:

1. Create a new MonoBehaviour (e.g. `DesertLevelGenerator.cs`) in `Assets/Scripts/LevelGen/`.
2. Call `LevelGenUtils.*` helpers and `DroneBuilder.Build()` from its `Start()` or `Generate()` method.
3. Create a new Unity scene, add an empty GameObject, attach your generator script, and press Play.

## Script Reference

| Script | Location | Purpose |
|---|---|---|
| `LevelGenUtils` | `Scripts/LevelGen/` | Static reusable primitive & structure spawners |
| `ChaseCameraController` | `Scripts/LevelGen/` | Smooth follow-camera MonoBehaviour |
| `CityLevelGenerator` | `Scripts/LevelGen/` | Procedural city scene generator |
| `DroneBuilder` | `Scripts/Drone/` | Runtime factory — assembles the drone hierarchy |
| `DroneController` | `Scripts/Drone/` | Physics-based flight controller (PID, motor mixing) |
| `DroneInputHandler` | `Scripts/Drone/` | Keyboard / mouse / joystick input abstraction |
| `DroneMotor` | `Scripts/Drone/` | Per-motor thrust & torque simulation |
