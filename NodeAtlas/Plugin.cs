using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using NodeAtlas.Gathering;
using NodeAtlas.Map;
using NodeAtlas.Windows;

namespace NodeAtlas;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/nodeatlas";
    private const string LogTag = "[NodeAtlas]";

    private const int MaxModeAttempts = 4;

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IClientState clientState;
    private readonly IPlayerState playerState;
    private readonly ICommandManager commandManager;
    private readonly IChatGui chatGui;
    private readonly IAddonLifecycle addonLifecycle;
    private readonly IFramework framework;
    private readonly IGameGui gameGui;
    private readonly IObjectTable objectTable;
    private readonly IPluginLog log;

    private readonly NodeDatabase database;
    private readonly NodeTracker tracker;
    private readonly WindowSystem windowSystem = new("NodeAtlas");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;

    private readonly HashSet<uint> announced = [];

    private long lastTick;
    private uint lastTerritory;

    private string lastSignature = string.Empty;
    private int placedCount;
    private bool fallbackPlaced;
    private int fallbackBaseline;
    private int modeAttempts;
    private bool modeLogged;

    internal Configuration Configuration { get; }

    internal NodeTracker Tracker => this.tracker;

    internal NodeDatabase Database => this.database;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        IDataManager dataManager,
        IClientState clientState,
        IPlayerState playerState,
        ICommandManager commandManager,
        IChatGui chatGui,
        IAddonLifecycle addonLifecycle,
        IFramework framework,
        IGameGui gameGui,
        IObjectTable objectTable,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.clientState = clientState;
        this.playerState = playerState;
        this.commandManager = commandManager;
        this.chatGui = chatGui;
        this.addonLifecycle = addonLifecycle;
        this.framework = framework;
        this.gameGui = gameGui;
        this.objectTable = objectTable;
        this.log = log;

        this.Configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        this.database = new NodeDatabase(dataManager, log);
        this.tracker = new NodeTracker(this.database);

        this.mainWindow = new MainWindow(this);
        this.configWindow = new ConfigWindow(this);
        this.windowSystem.AddWindow(this.mainWindow);
        this.windowSystem.AddWindow(this.configWindow);

        this.commandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open the NodeAtlas node list. Subcommands: map, config, debug.",
            ShowInHelp = true,
        });

        this.pluginInterface.UiBuilder.Draw += this.DrawWindows;
        this.framework.Update += this.OnFrameworkUpdate;
        this.addonLifecycle.RegisterListener(AddonEvent.PreShow, "Map", this.OnMapPreShow);
        this.addonLifecycle.RegisterListener(AddonEvent.PostShow, "Map", this.OnMapShown);
        this.addonLifecycle.RegisterListener(AddonEvent.PostHide, "Map", this.OnMapHidden);

        if (this.Configuration.ShowMainWindow)
            this.mainWindow.IsOpen = true;

        if (this.Configuration.PrintChatMessages)
            this.chatGui.Print("NodeAtlas is ready. /nodeatlas for the node list, /nodeatlas config for settings.", "NodeAtlas");

        this.log.Information($"{LogTag} Loaded with {this.database.NodeCount} timed nodes.");
    }

    public void Dispose()
    {
        this.addonLifecycle.UnregisterListener(AddonEvent.PreShow, "Map", this.OnMapPreShow);
        this.addonLifecycle.UnregisterListener(AddonEvent.PostShow, "Map", this.OnMapShown);
        this.addonLifecycle.UnregisterListener(AddonEvent.PostHide, "Map", this.OnMapHidden);
        this.framework.Update -= this.OnFrameworkUpdate;
        this.pluginInterface.UiBuilder.Draw -= this.DrawWindows;
        this.commandManager.RemoveHandler(CommandName);

        MapMarkers.ClearGathering();
        this.windowSystem.RemoveAllWindows();

        this.log.Information($"{LogTag} Unloaded.");
    }

    // ---------------------------------------------------------------- events

    private void DrawWindows()
        => this.windowSystem.Draw();

    private void OnMapPreShow(AddonEvent type, AddonArgs args)
    {
        // Best effort, before the map is drawn: switch it into gathering log mode directly.
        if (!this.Configuration.ReopenInGatheringLogMode)
            return;

        if (this.tracker.Active.Count == 0)
            return;

        MapMarkers.ForceGatheringLogType();
    }

    private void OnMapShown(AddonEvent type, AddonArgs args)
    {
        // A fresh map: redo the marker work on the next tick, once the addon is ready.
        this.lastSignature = string.Empty;
        this.placedCount = 0;
        this.fallbackPlaced = false;
        this.modeLogged = false;
    }

    private void OnMapHidden(AddonEvent type, AddonArgs args)
    {
        // A new map session: allow the mode switch again so it keeps working as you reopen the map.
        this.modeAttempts = 0;
        this.placedCount = 0;
        this.fallbackPlaced = false;
        this.lastSignature = string.Empty;
        this.modeLogged = false;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = Environment.TickCount64;
        if (now - this.lastTick < 250)
            return;

        this.lastTick = now;

        if (!this.clientState.IsLoggedIn)
        {
            this.announced.Clear();
            this.lastTerritory = 0;
            return;
        }

        var territory = this.clientState.TerritoryType;
        if (territory != this.lastTerritory)
        {
            this.lastTerritory = territory;
            this.modeAttempts = 0;
            this.placedCount = 0;
            this.fallbackPlaced = false;
            this.lastSignature = string.Empty;
            this.modeLogged = false;
        }

        this.tracker.Refresh(territory);

        if (this.Configuration.PrintChatMessages)
            this.AnnounceNewNodes();

        if (!this.Configuration.PlaceMarkers)
        {
            if (this.placedCount > 0)
            {
                MapMarkers.ClearGathering();
                this.placedCount = 0;
            }

            return;
        }

        if (MapMarkers.IsMapVisible())
            this.UpdateMapMarkers();
    }

    // ------------------------------------------------------------- map markers

    private void UpdateMapMarkers()
    {
        var nodes = this.GetMarkedNodes();
        if (nodes.Count == 0)
        {
            this.ClearMarkers();
            return;
        }

        var openMapId = MapMarkers.CurrentMapId();
        if (openMapId == 0)
            return;

        // Only mark the map the player is actually in, not one opened from the map list.
        var playerMapId = this.clientState.MapId;
        if (playerMapId != 0 && openMapId != playerMapId)
        {
            this.ClearMarkers();
            return;
        }

        // The temp gathering markers are only drawn in gathering log mode, and switching it on an
        // open map does not work, so reopen the map in that mode - a few attempts at most.
        if (this.Configuration.ReopenInGatheringLogMode
         && !MapMarkers.IsGatheringLogMode()
         && this.modeAttempts < MaxModeAttempts)
        {
            ++this.modeAttempts;
            if (MapMarkers.ReopenAsGatheringLog())
            {
                this.log.Information($"{LogTag} Reopening map in gathering log mode (attempt {this.modeAttempts}).");
                return;
            }
        }

        var hour = this.tracker.CurrentHour;
        // Refresh once per second so the countdown in the tooltip actually ticks.
        var refreshBucket = Environment.TickCount64 / 1000;
        var signature = $"{this.tracker.Signature}:{refreshBucket}:"
                      + $"{(this.Configuration.OnlyCurrentJob ? this.CurrentGatherJob()?.ToString() : "all")}";

        var needsPlacement = signature != this.lastSignature
                          || this.placedCount != nodes.Count
                          || (this.placedCount > 0 && MapMarkers.TempMarkerCount() == 0);

        if (needsPlacement)
        {
            this.placedCount = MapMarkers.PlaceGathering(openMapId, nodes, hour);

            if (this.placedCount == nodes.Count)
                this.lastSignature = signature;
        }

        if (!this.modeLogged && MapMarkers.IsGatheringLogMode() && this.placedCount > 0)
        {
            this.modeLogged = true;
            this.log.Information($"{LogTag} Gathering log mode active, {this.placedCount} marker(s) placed on map {openMapId}.");
        }

        if (this.Configuration.UseFallbackMarkers)
            this.PlaceFallbackMarkers(nodes);
    }

    /// <summary>
    /// Regular map markers, drawn even on a normally opened map. Added once per map session because
    /// the agent cannot remove individual entries again.
    /// </summary>
    private void PlaceFallbackMarkers(IReadOnlyList<GatheringNode> nodes)
    {
        if (this.fallbackPlaced && MapMarkers.MapMarkerCount() >= this.fallbackBaseline + nodes.Count)
            return;

        var baseline = MapMarkers.MapMarkerCount();
        if (baseline + nodes.Count > 120)
            return;

        var added = 0;
        foreach (var node in nodes)
        {
            if (MapMarkers.AddWorldMarker(node))
                ++added;
        }

        if (added != nodes.Count)
            return;

        this.fallbackBaseline = baseline;
        this.fallbackPlaced = true;
    }

    private void ClearMarkers()
    {
        this.lastSignature = string.Empty;
        if (this.placedCount == 0)
            return;

        MapMarkers.ClearGathering();
        this.placedCount = 0;
    }

    /// <summary> Active nodes that should be drawn, honouring the job filter. </summary>
    internal List<GatheringNode> GetMarkedNodes()
    {
        var active = this.tracker.Active;
        var nodes = new List<GatheringNode>(active.Count);
        if (active.Count == 0)
            return nodes;

        var job = this.CurrentGatherJob();
        var onlyCurrentJob = this.Configuration.OnlyCurrentJob && job.HasValue;

        foreach (var node in active)
        {
            if (node.IconId == 0)
                continue;

            if (onlyCurrentJob && node.Job != job!.Value)
                continue;

            nodes.Add(node);
        }

        return nodes;
    }

    // --------------------------------------------------------------- helpers

    internal GatherJob? CurrentGatherJob()
        => this.playerState.ClassJob.RowId switch
        {
            16 => GatherJob.Miner,
            17 => GatherJob.Botanist,
            _  => null,
        };

    internal float? DistanceTo(GatheringNode node)
    {
        if (this.clientState.TerritoryType != node.TerritoryId)
            return null;

        var player = this.objectTable.LocalPlayer;
        if (player == null)
            return null;

        var delta = node.WorldPosition - player.Position;
        return MathF.Sqrt(delta.X * delta.X + delta.Z * delta.Z);
    }

    internal string Diagnostics()
    {
        var first = this.tracker.Active.FirstOrDefault();
        var nodePart = first == null
            ? "no active node"
            : $"first {first.ItemSummary()} internal {first.InternalX},{first.InternalY} map {first.MapX:F1},{first.MapY:F1}";

        return $"territory {this.clientState.TerritoryType}, player map {this.clientState.MapId}, open map {MapMarkers.CurrentMapId()} | "
             + $"active {this.tracker.Active.Count}, marked {this.GetMarkedNodes().Count}, placed {this.placedCount}, "
             + $"temp {MapMarkers.TempMarkerCount()}, map markers {MapMarkers.MapMarkerCount()}, fallback {this.fallbackPlaced} | "
             + $"visible {MapMarkers.IsMapVisible()}, mode {MapMarkers.CurrentMapType()}, attempts {this.modeAttempts}, "
             + $"{this.tracker.CurrentHour:D2}:00 ET | {nodePart}";
    }

    private void AnnounceNewNodes()
    {
        var activeIds = new HashSet<uint>(this.tracker.Active.Count);
        foreach (var node in this.tracker.Active)
        {
            activeIds.Add(node.BaseId);
            if (this.announced.Add(node.BaseId))
            {
                this.chatGui.Print(
                    $"{node.ItemSummary()} ({NodeFormat.JobLabel(node.Job)}, {NodeFormat.KindLabel(node)}) "
                  + $"is up for {NodeFormat.TimeLeft(node, this.tracker.CurrentHour)} at {NodeFormat.Coordinates(node)}.",
                    "NodeAtlas");
            }
        }

        this.announced.IntersectWith(activeIds);
    }

    // --------------------------------------------------------------- actions

    internal void ShowOnMap()
    {
        var node = this.tracker.Active.FirstOrDefault();
        if (node == null)
        {
            var mapId = this.tracker.MapId;
            if (mapId != 0)
                this.gameGui.OpenMapWithMapLink(this.tracker.TerritoryId, mapId, this.objectTable.LocalPlayer?.Position ?? default);

            return;
        }

        this.gameGui.OpenMapWithMapLink(node.TerritoryId, node.MapId, node.WorldPosition);
        this.modeAttempts = 0;
        this.lastSignature = string.Empty;
    }

    internal void SaveConfiguration()
    {
        this.pluginInterface.SavePluginConfig(this.Configuration);
        this.lastSignature = string.Empty;
        this.placedCount = 0;
        this.fallbackPlaced = false;

        if (this.Configuration.ShowMainWindow)
            this.mainWindow.IsOpen = true;
    }

    internal void ToggleMainWindow()
    {
        this.mainWindow.IsOpen = !this.mainWindow.IsOpen;
        this.configWindow.IsOpen = false;
        this.Configuration.ShowMainWindow = this.mainWindow.IsOpen;
        this.SaveConfiguration();
    }

    internal void ToggleConfigWindow()
    {
        this.configWindow.IsOpen = !this.configWindow.IsOpen;
        this.SaveConfiguration();
    }

    private void OnCommand(string command, string arguments)
    {
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "":
                this.ToggleMainWindow();
                break;
            case "map":
                this.ShowOnMap();
                break;
            case "config":
                this.ToggleConfigWindow();
                break;
            case "debug":
                this.chatGui.Print(this.Diagnostics(), "NodeAtlas");
                this.log.Information($"{LogTag} {this.Diagnostics()}");
                break;
            default:
                this.chatGui.Print("Usage: /nodeatlas [map|config|debug]", "NodeAtlas");
                break;
        }
    }
}

