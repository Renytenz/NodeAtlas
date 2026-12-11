using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel.Sheets;

namespace NodeAtlas.Gathering;

/// <summary> Static per territory map information needed to place markers. </summary>
internal sealed class TerritoryInfo
{
    public uint TerritoryId { get; init; }
    public uint MapId { get; init; }

    /// <summary> Raw <c>Map.SizeFactor</c>, e.g. 95, 100, 200. </summary>
    public float SizeFactor { get; init; }

    /// <summary>
    /// The scale the marker conversion expects: <c>Map.SizeFactor / 100</c>. Using the raw sheet
    /// value puts markers thousands of units off the map.
    /// </summary>
    public float MarkerScale
        => this.SizeFactor / 100f;

    public short OffsetX { get; init; }
    public short OffsetY { get; init; }
    public Lumina.Excel.Sheets.Map Map { get; init; }
}

/// <summary>
/// Reads every time limited Miner and Botanist node from the game sheets once at startup and
/// groups them by territory. This is the same data GatherBuddy parses.
/// </summary>
internal sealed class NodeDatabase
{
    private const byte Mining = 0;
    private const byte Quarrying = 1;
    private const byte Logging = 2;
    private const byte Harvesting = 3;

    private readonly Dictionary<uint, List<GatheringNode>> byTerritory = new();
    private readonly Dictionary<uint, TerritoryInfo> territories = new();
    private readonly Dictionary<byte, uint> icons = new();

    public int NodeCount { get; private set; }

    public NodeDatabase(IDataManager dataManager, IPluginLog log)
    {
        var points = dataManager.GetExcelSheet<GatheringPoint>();
        var transients = dataManager.GetExcelSheet<GatheringPointTransient>();
        var exported = dataManager.GetExcelSheet<ExportedGatheringPoint>();
        var territorySheet = dataManager.GetExcelSheet<TerritoryType>();
        var gatheringTypes = dataManager.GetExcelSheet<GatheringType>();
        var gatheringItems = dataManager.GetExcelSheet<GatheringItem>();
        var items = dataManager.GetExcelSheet<Item>();

        if (points == null || transients == null || exported == null || territorySheet == null)
        {
            log.Error("[NodeAtlas] Could not load gathering sheets.");
            return;
        }

        foreach (var gatheringType in gatheringTypes)
        {
            if (gatheringType.IconMain > 0)
                this.icons[(byte)gatheringType.RowId] = (uint)gatheringType.IconMain;
        }

        var seen = new HashSet<(uint BaseId, uint TerritoryId)>();
        foreach (var point in points)
        {
            var baseId = point.GatheringPointBase.RowId;
            var territoryId = point.TerritoryType.RowId;
            if (baseId == 0 || territoryId == 0)
                continue;

            var baseRow = point.GatheringPointBase.ValueNullable;
            if (baseRow is not { } baseData)
                continue;

            var gatheringTypeId = (byte)baseData.GatheringType.RowId;
            GatherJob? job = gatheringTypeId switch
            {
                Mining or Quarrying   => GatherJob.Miner,
                Logging or Harvesting => GatherJob.Botanist,
                _                     => null,
            };

            if (job is not { } gatherJob)
                continue;

            if (!seen.Add((baseId, territoryId)))
                continue;

            // Time limited nodes are exactly the ones carrying a rare pop time table.
            var transient = transients.GetRowOrDefault(point.RowId);
            if (transient is not { } transientData || transientData.GatheringRarePopTimeTable.RowId == 0)
                continue;

            var rarePop = transientData.GatheringRarePopTimeTable.ValueNullable;
            if (rarePop is not { } rarePopData)
                continue;

            var uptime = Uptime.FromRarePopTime(rarePopData);
            if (uptime.IsAlwaysUp || uptime.IsNeverUp)
                continue;

            var coordinates = exported.GetRowOrDefault(baseId);
            if (coordinates is not { } coordinateData)
                continue;

            var territory = this.GetTerritory(territorySheet, territoryId);
            if (territory == null)
                continue;

            var names = new List<string>();
            foreach (var itemRef in baseData.Item)
            {
                var gatheringItem = gatheringItems?.GetRowOrDefault(itemRef.RowId);
                if (gatheringItem is not { } entry)
                    continue;

                var item = items?.GetRowOrDefault(entry.Item.RowId);
                if (item is not { } itemRow)
                    continue;

                var name = itemRow.Name.ToString();
                if (!string.IsNullOrWhiteSpace(name))
                    names.Add(name);
            }

            var integralX = MapMath.NodeToMap(coordinateData.X, territory.MarkerScale);
            var integralY = MapMath.NodeToMap(coordinateData.Y, territory.MarkerScale);
            var mapCoordinates = MapUtil.WorldToMap(new Vector2(coordinateData.X, coordinateData.Y), territory.Map);

            var subCategory = point.GatheringSubCategory.ValueNullable;
            var isLegendary = subCategory is { } subCategoryData
             && !subCategoryData.FolkloreBook.IsEmpty
             && subCategoryData.Item.RowId != 0;

            var node = new GatheringNode
            {
                BaseId        = baseId,
                TerritoryId   = territoryId,
                PlaceName     = point.PlaceName.ValueNullable?.Name.ToString() ?? $"Node {baseId}",
                ItemNames     = names,
                GatheringTypeRowId = gatheringTypeId,
                Job           = gatherJob,
                IsLegendary   = isLegendary,
                Radius        = coordinateData.Radius == 0 ? (ushort)10 : coordinateData.Radius,
                Uptime        = uptime,
                WorldPosition = new Vector3(coordinateData.X, 0, coordinateData.Y),
                MapX          = mapCoordinates.X,
                MapY          = mapCoordinates.Y,
                InternalX     = MapMath.IntegerToInternal(integralX, territory.MarkerScale) - territory.OffsetX,
                InternalY     = MapMath.IntegerToInternal(integralY, territory.MarkerScale) - territory.OffsetY,
                MapId         = territory.MapId,
                IconId        = this.icons.GetValueOrDefault(gatheringTypeId, 0u),
            };

            if (!this.byTerritory.TryGetValue(territoryId, out var list))
            {
                list = [];
                this.byTerritory[territoryId] = list;
            }

            list.Add(node);
            ++this.NodeCount;
        }

        foreach (var list in this.byTerritory.Values)
            list.Sort(static (left, right) => string.Compare(left.PlaceName, right.PlaceName, StringComparison.Ordinal));

        log.Information($"[NodeAtlas] Loaded {this.NodeCount} timed nodes in {this.byTerritory.Count} territories.");
    }

    public IReadOnlyList<GatheringNode> GetNodes(uint territoryId)
        => this.byTerritory.TryGetValue(territoryId, out var list) ? list : [];

    public TerritoryInfo? GetTerritory(uint territoryId)
        => this.territories.GetValueOrDefault(territoryId);

    private TerritoryInfo? GetTerritory(Lumina.Excel.ExcelSheet<TerritoryType> sheet, uint territoryId)
    {
        if (this.territories.TryGetValue(territoryId, out var existing))
            return existing;

        var row = sheet.GetRowOrDefault(territoryId);
        if (row is not { } territory)
            return null;

        var map = territory.Map.ValueNullable;
        if (map is not { } mapData)
            return null;

        var info = new TerritoryInfo
        {
            TerritoryId = territoryId,
            MapId       = mapData.RowId,
            SizeFactor  = mapData.SizeFactor,
            OffsetX     = mapData.OffsetX,
            OffsetY     = mapData.OffsetY,
            Map         = mapData,
        };

        this.territories[territoryId] = info;
        return info;
    }
}

