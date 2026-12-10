# NodeAtlas

A Dalamud plugin for Final Fantasy XIV that lists every unspoiled and legendary **Miner** and
**Botanist** node with its spawn window, and marks the ones that are up right now on the world map.

Markers use the game's own gathering node icons (different for Miner and Botanist, the same icons
the Gathering Log uses). Hovering a marker shows the materials at that node and the time left to
gather them.

## Features

- Node list window with every timed node in the current area: what is up now with the time left,
  and what is coming up with the Eorzea hour of its next window.
- Map markers placed automatically when you open the map, only for nodes that are currently up.
- Hover tooltip: material names, node kind and coordinates, and the real time left.
- Optional chat announcement when a node becomes available.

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

Node data is read from the game sheets at startup, the same data GatherBuddy parses. There is no
dependency on GatherBuddy, and no bundled data to go stale:

- `GatheringPoint` / `GatheringPointBase` вЂ” which nodes exist, their gathering job and materials
- `GatheringPointTransient` -> `GatheringRarePopTimeTable` вЂ” the spawn windows. Only time limited
  nodes carry this table, which is exactly the unspoiled and legendary set.
- `ExportedGatheringPoint` вЂ” world position and radius per node
- `GatheringSubCategory` вЂ” Folklore requirement, used to separate legendary from unspoiled
- `GatheringType` вЂ” the pickaxe/hatchet icon ids
- `GatheringItem` / `Item` вЂ” the material names shown in the tooltip

Eorzea time comes from the system clock (one Eorzea hour is 175 real seconds) and is compared
against each node's hour bitfield.

Markers are placed through `AgentMap::AddGatheringTempMarker` with the marker tooltip, and the map
is opened in gathering log mode (`MapType.GatheringLog`) because that is the only mode in which the
game draws gathering node icons. As a fallback the nodes are also written into the regular map
marker array via `AgentMap::AddMapMarker`, which a normally opened map draws.

Marker coordinates use the same conversion the game uses: `Map.SizeFactor / 100` as the scale, and
the map offsets subtracted after conversion.

## Troubleshooting

`/nodeatlas debug` prints:

```
territory 398, player map 212, open map 212 | active 1, marked 1, placed 1, temp 1, map markers 12 |
visible True, mode 2, attempts 1, 06:00 ET | first Gold Ore internal 608,319 map 34.7,28.9
```

- `marked 0` вЂ” no matching timed node is up here according to the sheets.
- `mode 2` вЂ” gathering log mode is active, which is what draws the icons.
- `mode 0` with `attempts 3` вЂ” the map could not be switched into gathering log mode; the regular
  markers are then the only ones drawn.

## Building

Requires .NET SDK 10+ and a Dalamud installation.

```pwsh
dotnet build .\NodeAtlas\NodeAtlas.csproj -c Release
```

Output in `NodeAtlas\bin\Release`: `NodeAtlas.dll`, `NodeAtlas.json`, `NodeAtlas\latest.zip`.

## Installing locally

Copy `NodeAtlas.dll`, `NodeAtlas.json` and `NodeAtlas.deps.json` to

```
%APPDATA%\XIVLauncher\devPlugins\NodeAtlas\1.0.1.0\
```

then enable it in `/xlplugins` under dev plugins.

## Publishing updates

See `README-PUBLISH.md` in the repository root. In short: bump the version, run
`powershell -File .\publish.ps1 -Owner <your-github-name>`, upload `repo\pluginmaster.json` and attach
`repo\NodeAtlas.zip` to a new release.

