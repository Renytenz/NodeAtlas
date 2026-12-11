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
/// Nothing here may be used before <c>KamiToolKitLibrary.InitializeAsync</c> has completed, so the
/// controller is only created on <see cref="Enable"/>.
/// </summary>
internal sealed class MapOverlay : IDisposable
{
    private readonly List<NodeMarker> markers = [];

    private MapOverlayController? controller;
    private string signature = string.Empty;

    public bool IsVisible
    {
        get => this.controller?.IsVisible ?? false;
        set
        {
            if (this.controller is not null)
                this.controller.IsVisible = value;
        }
    }

    public int MarkerCount
        => this.markers.Count;

    public bool IsEnabled
        => this.controller is not null;

    /// <summary> Creates and enables the overlay. Must run on the main thread, after initialisation. </summary>
    public void Enable()
    {
        if (this.controller is not null)
            return;

        this.controller = new MapOverlayController();
        this.controller.Enable();
    }

    /// <summary>
    /// Replaces the markers of the current territory. The signature guards against rebuilding
    /// every frame; new nodes are only created when the set actually changed.
    /// </summary>
    public void SetNodes(string newSignature, IReadOnlyList<GatheringNode> nodes)
    {
        var active = this.controller;
        if (active is null || newSignature == this.signature)
            return;

        this.signature = newSignature;

        foreach (var marker in this.markers)
            active.RemoveMarker(marker);

        this.markers.Clear();

        foreach (var node in nodes)
        {
            var marker = new NodeMarker { Source = node };
            active.AddMarker(marker);
            this.markers.Add(marker);
        }
    }

    public void Dispose()
    {
        // The controller disposes any remaining markers and detaches its nodes.
        this.controller?.Dispose();
        this.controller = null;

        this.markers.Clear();
        this.signature = string.Empty;
    }
}
