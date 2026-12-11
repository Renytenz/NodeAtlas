# NodeAtlas

A Dalamud plugin for Final Fantasy XIV that lists every unspoiled and legendary **Miner** and
**Botanist** node with its spawn window, and marks the ones that are up right now on the world map.

Markers are drawn with [KamiToolKit](https://github.com/MidoriKami/KamiToolKit)'s map overlay as
real UI nodes inside the map, so the game itself renders them and shows the hover tooltip.

## Features

- Node list window with what is up now (live countdown) and what is coming up with its Eorzea window.
- Map markers for active nodes: pickaxe icon for Miner, hatchet for Botanist.
- Hover tooltip: materials, node kind, coordinates and the real time left.
- Optional chat announcement when a node becomes available.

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

Eorzea time comes from the system clock: **one Eorzea hour is 175 real seconds, so an Eorzea day is
70 real minutes**. Remaining window time is computed in Eorzea minutes, converted to real seconds,
and shown as `3m 38s`.

Each active node gets a `MapMarkerNode` from KamiToolKit's map overlay controller. The overlay
attaches its own node tree to the game's `AreaMap` addon, positions it from the addon's live map
parameters, and the marker converts world coordinates to map pixels using the `Map` sheet:

```
pixel = world * (SizeFactor / 100) + Offset * (SizeFactor / 100 - 1) + (1024, 1024)
```

KamiToolKit is initialised asynchronously before the overlay is created; nothing from the library is\ntouched until that completes. Because the markers are real collidable nodes, hover is handled by\nthe game's own tooltip manager -
no dependence on the map being in gathering-log mode, and the map view is never moved.

## Build

Requires .NET SDK 10+ and a Dalamud installation (the `Dalamud.NET.Sdk/15.0.0` MSBuild SDK is
restored from NuGet):

```powershell
dotnet build .\NodeAtlas\NodeAtlas.csproj -c Release
```

Outputs `NodeAtlas.dll`, the generated manifest, and `KamiToolKit.dll` which ships alongside it.

## Licence

**AGPL-3.0-or-later.** This plugin links [KamiToolKit](https://github.com/MidoriKami/KamiToolKit),
which is licensed under the GNU Affero General Public License v3, so this plugin is distributed
under the same licence. See [LICENSE](../LICENSE).

## Publishing

`publish.ps1` rebuilds, packages the release zip (plugin, dependencies and `icon.png`) and stamps
`repo\pluginmaster.json` with the new version and download links.
