using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KamiToolKit;
using NodeAtlas.Gathering;
using NodeAtlas.Map;
using NodeAtlas.Windows;

namespace NodeAtlas;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/nodeatlas";
    private const string LogTag = "[NodeAtlas]";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IClientState clientState;
    private readonly IPlayerState playerState;
    private readonly ICommandManager commandManager;
    private readonly IChatGui chatGui;
    private readonly IFramework framework;
    private readonly IGameGui gameGui;
    private readonly IObjectTable objectTable;
    private readonly IPluginLog log;

    private readonly NodeDatabase database;
    private readonly NodeTracker tracker;
    private MapOverlay? overlay;
    private Task? kitInitTask;
    private bool kitReady;
    private bool kitFailed;
    private readonly WindowSystem windowSystem = new("NodeAtlas");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;

    private readonly HashSet<uint> announced = [];

    private long lastTick;
    private uint lastTerritory;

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

        if (this.Configuration.ShowMainWindow)
            this.mainWindow.IsOpen = true;

        if (this.Configuration.PrintChatMessages)
            this.chatGui.Print("NodeAtlas is ready. /nodeatlas for the node list, /nodeatlas config for settings.", "NodeAtlas");

        this.log.Information($"{LogTag} Loaded with {this.database.NodeCount} timed nodes.");
    }

    public void Dispose()
    {
        this.framework.Update -= this.OnFrameworkUpdate;
        this.pluginInterface.UiBuilder.Draw -= this.DrawWindows;
        this.commandManager.RemoveHandler(CommandName);

        this.overlay?.Dispose();
        this.overlay = null;

        if (this.kitReady && !this.kitFailed)
        {
            try
            {
                KamiToolKitLibrary.Dispose();
            }
            catch (Exception ex)
            {
                this.log.Error($"{LogTag} KamiToolKit disposal failed: {ex}");
            }
        }
        this.windowSystem.RemoveAllWindows();

        this.log.Information($"{LogTag} Unloaded.");
    }

    // ---------------------------------------------------------------- events

    private void DrawWindows()
        => this.windowSystem.Draw();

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
            this.lastTerritory = territory;

        this.tracker.Refresh(territory);

        if (this.Configuration.PrintChatMessages)
            this.AnnounceNewNodes();

        this.UpdateOverlay(territory);
    }

    /// <summary>
    /// KamiToolKit must be initialised before any of its types are touched, and initialisation is
    /// asynchronous. Until it completes nothing from the library may be constructed: doing so left
    /// half built nodes behind that crashed the GC finaliser and took the game down.
    /// </summary>
    private void UpdateOverlay(uint territory)
    {
        if (this.kitFailed)
            return;

        if (!this.kitReady)
        {
            this.kitInitTask ??= KamiToolKitLibrary.InitializeAsync(this.pluginInterface, "NodeAtlas");

            if (this.kitInitTask.IsFaulted)
            {
                this.kitFailed = true;
                this.log.Error($"{LogTag} KamiToolKit initialisation failed, map markers disabled: {this.kitInitTask.Exception}");
                return;
            }

            if (!this.kitInitTask.IsCompletedSuccessfully)
                return;

            this.kitReady = true;

            try
            {
                this.overlay = new MapOverlay();
                this.overlay.Enable();
                this.log.Information($"{LogTag} Map overlay enabled.");
            }
            catch (Exception ex)
            {
                this.kitFailed = true;
                this.log.Error($"{LogTag} Could not create the map overlay, markers disabled: {ex}");
                return;
            }
        }

        if (this.overlay is null)
            return;

        try
        {
            this.overlay.IsVisible = this.Configuration.PlaceMarkers;

            var nodes = this.GetMarkedNodes();
            var signature = $"{territory}:{string.Join(',', nodes.Select(node => node.BaseId))}";
            this.overlay.SetNodes(signature, nodes);
        }
        catch (Exception ex)
        {
            this.kitFailed = true;
            this.log.Error($"{LogTag} Map marker update failed, markers disabled: {ex}");
            this.overlay.Dispose();
            this.overlay = null;
        }
    }

    // ------------------------------------------------------------- markers

    /// <summary> Nodes that should be drawn, honouring the job filter. </summary>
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
            : $"first {first.ItemSummary()} at {first.MapX:F1},{first.MapY:F1}";

        return $"territory {this.clientState.TerritoryType}, map {this.clientState.MapId} | "
             + $"active {this.tracker.Active.Count}, marked {this.GetMarkedNodes().Count}, "
             + $"overlay {this.overlay?.MarkerCount ?? 0} markers, visible {this.overlay?.IsVisible ?? false}, "
             + $"kit {(this.kitFailed ? "failed" : this.kitReady ? "ready" : "starting")} | "
             + $"job {this.CurrentGatherJob()?.ToString() ?? "none"}, {this.tracker.CurrentHour:D2}:00 ET | {nodePart}";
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
    }

    internal void SaveConfiguration()
    {
        this.pluginInterface.SavePluginConfig(this.Configuration);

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



