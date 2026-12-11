# NodeAtlas

![NodeAtlas](icon.png)

A Dalamud plugin for Final Fantasy XIV that lists every unspoiled and legendary **Miner** and
**Botanist** node with its spawn window, and marks the ones that are up right now on the world map.

The game only gives you a direction arrow on the minimap. NodeAtlas puts gathering node icons on
the map for the nodes that are currently up, with a hover tooltip showing the materials and the real
time left to gather them.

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
- **Map markers** for active nodes: pickaxe icon for Miner, hatchet for Botanist, with a hover
  tooltip showing materials, node kind, coordinates and the time left.
- **Chat announcements** (off by default) when a node becomes available.
- Optional filter to your current gathering job.

## Commands

| Command | Description |
| --- | --- |
| `/nodeatlas` | Open or close the node list |
| `/nodeatlas map` | Open the map on the active node |
| `/nodeatlas config` | Open the settings window |
| `/nodeatlas debug` | Print marker diagnostics to chat and the log |

## Settings

- Show nodes on the map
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
| `GatheringType` | map marker icon ids |
| `GatheringItem` / `Item` | material names for the tooltip |

Eorzea time is derived from the system clock: **one Eorzea hour is 175 real seconds, so an Eorzea
day is 70 real minutes**. Remaining window time is computed in Eorzea minutes, converted to real
seconds, then shown as `3m 38s`.

Map markers are drawn with [KamiToolKit](https://github.com/MidoriKami/KamiToolKit)'s map overlay.
The overlay attaches its own node tree to the game's `AreaMap` addon and positions it from the
addon's live map parameters; each marker converts world coordinates to map pixels with:

```
pixel = world * (SizeFactor / 100) + Offset * (SizeFactor / 100 - 1) + (1024, 1024)
```

Because these are real collidable UI nodes, the game renders them and handles hover through its own
tooltip manager. The plugin never touches the map's mode or view, so opening the map does not move
or re-center it.

## Build

Requires .NET SDK 10+ and a Dalamud installation (the `Dalamud.NET.Sdk/15.0.0` MSBuild SDK is
restored from NuGet):

```powershell
dotnet build .\NodeAtlas\NodeAtlas.csproj -c Release
```

## Project layout

```
NodeAtlas/
  Plugin.cs              entry point and wiring
  Configuration.cs       persisted settings
  NodeFormat.cs          tooltip and countdown formatting
  Gathering/             sheet parsing, uptime bitfields, Eorzea time, node tracker
  Map/MapOverlay.cs      KamiToolKit map overlay markers
  Windows/               ImGui node list and settings windows
```

## Licence

**AGPL-3.0-or-later.** This plugin links
[KamiToolKit](https://github.com/MidoriKami/KamiToolKit), licensed under the GNU Affero General
Public License v3, so this plugin is distributed under the same licence. See [LICENSE](LICENSE).

## Publishing

`publish.ps1` rebuilds, packages the release zip (plugin, dependencies and `icon.png`) and stamps
`repo/pluginmaster.json` with the new version and download links. See `README-PUBLISH.md`.
