using System;
using System.Collections.Generic;
using System.Numerics;
using KamiToolKit.UI.Overlays.MapOverlay;
using Lumina.Text.ReadOnly;
using NodeAtlas.Gathering;

namespace NodeAtlas.Map;

/// <summary>
/// A single gathering node drawn on the map. KamiToolKit injects these as real UI nodes into the
/// map addon, so the game itself draws them and handles hover through its own tooltip manager.
/// </summary>
internal sealed class NodeMarker : MapMarkerNode
{
    public GatheringNode Source { get; init; } = null!;

    private long lastTooltipTick;

    public NodeMarker()
        => this.Size = new Vector2(32.0f, 32.0f);

    protected override void OnUpdate()
    {
        var node = this.Source;
        var hour = EorzeaTime.CurrentHour();

        var isUp = node.IsUp(hour);
        this.IsVisible = isUp;
        if (!isUp)
            return;

        this.Position = new Vector2(node.WorldPosition.X, node.WorldPosition.Z);
        this.MapId = node.MapId;
        this.IconId = node.MarkerIconId;

        // The tooltip carries a live countdown; refresh it once per second, not every frame.
        var now = Environment.TickCount64;
        if (now - this.lastTooltipTick < 1000)
            return;

        this.lastTooltipTick = now;
        this.TextTooltip = new ReadOnlySeString(NodeFormat.MarkerTooltip(node, hour));
    }
}

/// <summary>
/// Owns the KamiToolKit map overlay controller and the marker nodes for the current territory.
/// </summary>
internal sealed class MapOverlay : IDisposable
{
    private readonly MapOverlayController controller = new();
    private readonly List<NodeMarker> markers = [];

    private string signature = string.Empty;
    private bool enabled;

    public bool IsVisible
    {
        get => this.controller.IsVisible;
        set => this.controller.IsVisible = value;
    }

    public int MarkerCount
        => this.markers.Count;

    /// <summary> Enables the overlay. Must run on the main thread. </summary>
    public void Enable()
    {
        if (this.enabled)
            return;

        this.enabled = true;
        this.controller.Enable();
    }

    /// <summary>
    /// Replaces the markers of the current territory. The signature guards against rebuilding
    /// every frame; new nodes are only created when the set actually changed.
    /// </summary>
    public void SetNodes(string newSignature, IReadOnlyList<GatheringNode> nodes)
    {
        if (newSignature == this.signature)
            return;

        this.signature = newSignature;

        foreach (var marker in this.markers)
            this.controller.RemoveMarker(marker);

        this.markers.Clear();

        foreach (var node in nodes)
        {
            var marker = new NodeMarker { Source = node };
            this.controller.AddMarker(marker);
            this.markers.Add(marker);
        }
    }

    public void Dispose()
    {
        this.controller.Dispose();

        this.markers.Clear();
        this.signature = string.Empty;
        this.enabled = false;
    }
}

