using System;
using System.Collections.Generic;
using System.Numerics;

namespace NodeAtlas.Gathering;

internal enum GatherJob : byte
{
    Miner,
    Botanist,
}

/// <summary> A single time limited gathering node in a territory. </summary>
internal sealed class GatheringNode
{
    public uint BaseId { get; init; }
    public uint TerritoryId { get; init; }

    /// <summary> Place name of the node, e.g. "Chocobo Forest". </summary>
    public string PlaceName { get; init; } = string.Empty;

    /// <summary> Names of the materials that can be gathered here. </summary>
    public IReadOnlyList<string> ItemNames { get; init; } = [];

    /// <summary> Row id of the GatheringType sheet for this node, 0 = mining, 1 = quarrying, 2 = logging, 3 = harvesting. </summary>
    public byte GatheringTypeRowId { get; init; }

    public GatherJob Job { get; init; }
    public bool IsLegendary { get; init; }
    public ushort Radius { get; init; }
    public Uptime Uptime { get; init; }

    public Vector3 WorldPosition { get; init; }

    /// <summary> Map coordinates as shown in game, e.g. 34.7, 28.9. </summary>
    public float MapX { get; init; }
    public float MapY { get; init; }

    /// <summary> Coordinates in the format the map agent expects. </summary>
    public int InternalX { get; init; }
    public int InternalY { get; init; }

    public uint MapId { get; init; }
    public uint IconId { get; init; }

    /// <summary> Map marker icon, matching the ids the game uses for gathering point markers. </summary>
    public uint MarkerIconId
        => this.GatheringTypeRowId switch
        {
            0 => 60438, // mining
            1 => 60437, // quarrying
            2 => 60433, // logging
            3 => 60432, // harvesting
            5 => 60445, // spearfishing
            _ => 60438,
        };

    public bool IsUp(int hour)
        => this.Uptime.IsUp(hour);

    /// <summary> Material list for tooltips, e.g. "Gold Ore, Silver Ore". </summary>
    public string ItemSummary()
    {
        if (this.ItemNames.Count == 0)
            return this.PlaceName;

        if (this.ItemNames.Count <= 3)
            return string.Join(", ", this.ItemNames);

        return $"{this.ItemNames[0]}, {this.ItemNames[1]}, {this.ItemNames[2]}, ...";
    }
}

internal static class MapMath
{
    /// <summary> World coordinate to the map sheet's integral coordinate (map coordinate * 100). </summary>
    public static int NodeToMap(double coordinate, double markerScale)
        => (int)(2 * coordinate + 2048 / markerScale + 100.9);

    /// <summary> Map sheet integral coordinate to the coordinate the map agent expects. </summary>
    public static int IntegerToInternal(int coordinate, double markerScale)
        => (int)(coordinate - 100 - 2048 / markerScale) / 2;
}

