using System;
using System.Collections.Generic;

namespace NodeAtlas.Gathering;

/// <summary>
/// Keeps track of which nodes in the current territory are up right now and which are coming up next.
/// </summary>
internal sealed class NodeTracker
{
    private static readonly IReadOnlyList<GatheringNode> Empty = [];

    private readonly NodeDatabase database;
    private readonly List<GatheringNode> active = [];
    private readonly List<GatheringNode> upcoming = [];

    public uint TerritoryId { get; private set; }

    public uint MapId { get; private set; }

    public IReadOnlyList<GatheringNode> Active => this.active.Count == 0 ? Empty : this.active;

    public IReadOnlyList<GatheringNode> Upcoming => this.upcoming.Count == 0 ? Empty : this.upcoming;

    public int CurrentHour { get; private set; }

    /// <summary> Changes whenever the set of nodes that are up changes. </summary>
    public string Signature { get; private set; } = string.Empty;

    public NodeTracker(NodeDatabase database)
        => this.database = database;

    /// <summary> Recomputes the node state. Returns true when the set of active nodes changed. </summary>
    public bool Refresh(uint territoryId)
    {
        this.TerritoryId = territoryId;
        this.MapId = this.database.GetTerritory(territoryId)?.MapId ?? 0;
        this.CurrentHour = EorzeaTime.CurrentHour();

        var hour = this.CurrentHour;
        this.active.Clear();
        this.upcoming.Clear();

        foreach (var node in this.database.GetNodes(territoryId))
        {
            if (node.IsUp(hour))
            {
                this.active.Add(node);
                continue;
            }

            if (node.Uptime.HoursUntilUp(hour) >= 0)
                this.upcoming.Add(node);
        }

        this.upcoming.Sort((left, right) =>
        {
            var leftHours = left.Uptime.HoursUntilUp(hour);
            var rightHours = right.Uptime.HoursUntilUp(hour);
            return leftHours != rightHours ? leftHours.CompareTo(rightHours) : string.Compare(left.PlaceName, right.PlaceName, StringComparison.Ordinal);
        });

        var signature = $"{territoryId}:{hour}:{this.active.Count}";
        if (signature == this.Signature)
            return false;

        var builder = new System.Text.StringBuilder(signature);
        foreach (var node in this.active)
            builder.Append(':').Append(node.BaseId);

        this.Signature = builder.ToString();
        return true;
    }
}


