using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using NodeAtlas.Gathering;
using AgentMapType = FFXIVClientStructs.FFXIV.Client.UI.Agent.MapType;

namespace NodeAtlas.Map;

/// <summary>
/// Places the game's gathering node markers on the world map, the way the Gathering Log does it:
/// switch the map into gathering log mode and add the temporary gathering markers with tooltips.
/// </summary>
internal static unsafe class MapMarkers
{
    /// <summary> Style the game uses for gathering log map markers. </summary>
    private const uint GatheringStyleFlags = 4;

    public static bool IsMapVisible()
    {
        var agent = AgentMap.Instance();
        if (agent == null)
            return false;

        return agent->IsAddonShown() || agent->IsAddonReady();
    }

    public static uint CurrentMapId()
    {
        var agent = AgentMap.Instance();
        return agent == null ? 0 : agent->CurrentMapId;
    }

    public static int CurrentMapType()
    {
        var agent = AgentMap.Instance();
        return agent == null ? -1 : (int)agent->CurrentOpenMapInfo.Type;
    }

    public static bool IsGatheringLogMode()
        => CurrentMapType() == (int)AgentMapType.GatheringLog;

    public static int TempMarkerCount()
    {
        var agent = AgentMap.Instance();
        return agent == null ? 0 : agent->TempMapMarkerCount;
    }

    public static int MapMarkerCount()
    {
        var agent = AgentMap.Instance();
        return agent == null ? 0 : agent->MapMarkerCount;
    }

    /// <summary>
    /// Sets the map mode to gathering log directly on the agent, before the map finishes opening.
    /// This is the flicker free variant: the mode is read while the map is being shown.
    /// </summary>
    public static bool ForceGatheringLogType()
    {
        var agent = AgentMap.Instance();
        if (agent == null || agent->CurrentMapId == 0)
            return false;

        if (agent->CurrentOpenMapInfo.Type == AgentMapType.GatheringLog)
            return false;

        agent->CurrentOpenMapInfo.Type = AgentMapType.GatheringLog;
        return true;
    }

    /// <summary>
    /// Reopens the map in gathering log mode. The mode is only honoured when the map opens, and
    /// OpenMap is ignored while the addon is still visible, so it is closed first.
    /// </summary>
    public static bool ReopenAsGatheringLog()
    {
        var agent = AgentMap.Instance();
        if (agent == null || agent->CurrentMapId == 0)
            return false;

        if (agent->CurrentOpenMapInfo.Type == AgentMapType.GatheringLog)
            return false;

        var mapId = agent->CurrentMapId;
        var territoryId = agent->CurrentTerritoryId;

        if (agent->IsAddonShown())
            agent->HideAddon();

        agent->OpenMap(mapId, territoryId, null, AgentMapType.GatheringLog);
        return true;
    }

    /// <summary>
    /// Replaces the gathering temp markers with one per node, including the hover tooltip.
    /// Returns the number of markers placed.
    /// </summary>
    public static int PlaceGathering(uint mapId, IReadOnlyList<GatheringNode> nodes, int currentHour)
    {
        var agent = AgentMap.Instance();
        if (agent == null || agent->CurrentMapId != mapId)
            return 0;

        agent->TempMapMarkerCount = 0;

        var placed = 0;
        foreach (var node in nodes)
        {
            if (node.IconId == 0)
                continue;

            agent->AddGatheringTempMarker(
                node.InternalX,
                node.InternalY,
                node.Radius,
                node.IconId,
                GatheringStyleFlags,
                NodeFormat.MarkerTooltip(node, currentHour));
            ++placed;
        }

        return placed;
    }

    /// <summary>
    /// Fallback: adds a marker to the regular map marker array, which a normal map also draws.
    /// These carry no hover tooltip.
    /// </summary>
    public static bool AddWorldMarker(GatheringNode node)
    {
        var agent = AgentMap.Instance();
        if (agent == null)
            return false;

        // textPosition 0 keeps the position unscaled; the default value would scale it.
        return agent->AddMapMarker(node.WorldPosition, node.IconId, 0, null, 0, 0);
    }

    public static void ClearGathering()
    {
        var agent = AgentMap.Instance();
        if (agent != null)
            agent->TempMapMarkerCount = 0;
    }
}
