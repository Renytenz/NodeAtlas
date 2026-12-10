# NodeAtlas

![NodeAtlas](icon.png)

A Dalamud plugin for Final Fantasy XIV that lists every unspoiled and legendary **Miner** and
**Botanist** node with its spawn window, and marks the ones that are up right now on the world map.

The game only gives you a direction arrow on the minimap. NodeAtlas puts the game's gathering node
icons on the map for the nodes that are currently up, with a hover tooltip showing the materials
and the real time left to gather them.

## Install

Add this URL in game under `/xlplugins` -> **Settings** -> **Experimental** ->
**Custom Plugin Repositories**:

```
https://raw.githubusercontent.com/Renytenz/NodeAtlas/main/pluginmaster.json
```

Then install **NodeAtlas** from `/xlplugins`. Updates are delivered through the same repository.

## Features

- **Node list** (`/nodeatlas`): what is up now in the current area with a live countdown, and what
  is coming up next with its Eorzea window.
- **Map markers** for active nodes, using the game's own gathering icons (pickaxe for Miner,
  hatchet for Botanist) with a hover tooltip: materials, node kind, time left.
- **Chat announcements** (off by default) when a node becomes available.
- Filter to your current gathering job, if you want.

## Commands

| Command | Description |
| --- | --- |
| `/nodeatlas` | Open or close the node list |
| `/nodeatlas map` | Open the map on the active node |
| `/nodeatlas config` | Open the settings window |
| `/nodeatlas debug` | Print marker diagnostics to chat and the log |

## Settings

- Show nodes on the map (master switch)
- Open map in gathering log mode
- Also add regular map markers (fallback)
- Only mark my current gathering job
- List nodes that are not up yet
- Show diagnostics line
- Print messages in chat

## How it works

Node data is read from the game sheets at startup, the same data GatherBuddy parses, so there is no
bundled data to go stale:

| Sheet | Used for |
| --- | --- |
| `GatheringPoint` / `GatheringPointBase` | which nodes exist, job, materials |
| `GatheringPointTransient` -> `GatheringRarePopTimeTable` | spawn windows (only timed nodes carry it) |
| `ExportedGatheringPoint` | world position and radius |
| `GatheringSubCategory` | Folklore requirement, separates legendary from unspoiled |
| `GatheringType` | pickaxe / hatchet icon ids |
| `GatheringItem` / `Item` | material names for the tooltip |

Eorzea time is derived from the system clock: **one Eorzea hour is 175 real seconds, so an Eorzea
day is 70 real minutes**. Remaining window time is computed in Eorzea minutes and converted to real
seconds, then shown as `3m 38s`.

Markers are placed through `AgentMap::AddGatheringTempMarker` (FFXIVClientStructs) after switching
the map into gathering log mode, with `AddMapMarker` as a fallback. Map coordinates use
`Map.SizeFactor / 100` as the scale and subtract the map offsets.

**Known limitation:** the game only draws gathering markers in its gathering-log map mode. That
mode does not always take effect when the plugin reopens the map, in which case the fallback icons
appear without a tooltip. `/nodeatlas debug` reports `mode 2` when the tooltips are active.

## Build

Requires .NET SDK 10+ and a Dalamud installation (the `Dalamud.NET.Sdk/15.0.0` MSBuild SDK is
restored from NuGet):

```powershell
dotnet build .\NodeAtlas\NodeAtlas.csproj -c Release
```

Outputs into `NodeAtlas\bin\Release`: `NodeAtlas.dll`, `NodeAtlas.json` (generated manifest) and
`NodeAtlas\latest.zip`.

## Project layout

```
NodeAtlas/
  Plugin.cs              entry point and wiring
  Configuration.cs       persisted settings
  NodeFormat.cs          tooltip and countdown formatting
  Gathering/             sheet parsing, uptime bitfields, Eorzea time, node tracker
  Map/MapMarkers.cs      native map markers via FFXIVClientStructs
  Windows/               ImGui node list and settings windows
```

## Publishing

`publish.ps1` rebuilds, packages the release zip (including `icon.png`) and stamps
`repo\pluginmaster.json` with the new version and download links. See `README-PUBLISH.md`.
