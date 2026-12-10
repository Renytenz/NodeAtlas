using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using NodeAtlas.Gathering;

namespace NodeAtlas.Windows;

internal sealed class MainWindow : Window
{
    private readonly Plugin plugin;

    public MainWindow(Plugin plugin)
        : base("NodeAtlas###NodeAtlasMain")
    {
        this.plugin = plugin;
        this.Flags = ImGuiWindowFlags.AlwaysAutoResize;
    }

    public override void OnOpen()
    {
        if (!this.plugin.Configuration.ShowMainWindow)
        {
            this.plugin.Configuration.ShowMainWindow = true;
            this.plugin.SaveConfiguration();
        }
    }

    public override void OnClose()
    {
        if (this.plugin.Configuration.ShowMainWindow)
        {
            this.plugin.Configuration.ShowMainWindow = false;
            this.plugin.SaveConfiguration();
        }
    }

    public override void Draw()
    {
        var tracker = this.plugin.Tracker;

        ImGui.TextUnformatted($"Unspoiled and legendary nodes - {tracker.CurrentHour:D2}:00 ET");
        ImGui.Separator();

        this.DrawActive(tracker);

        if (this.plugin.Configuration.ShowUpcoming)
        {
            ImGui.Separator();
            this.DrawUpcoming(tracker);
        }

        if (this.plugin.Configuration.ShowDiagnostics)
        {
            ImGui.Separator();
            ImGui.TextUnformatted(this.plugin.Diagnostics());
        }
    }

    private void DrawActive(NodeTracker tracker)
    {
        var active = tracker.Active;
        if (active.Count == 0)
        {
            ImGui.TextUnformatted("No timed node is up in this area right now.");
            return;
        }

        ImGui.TextUnformatted($"Up now ({active.Count}):");
        foreach (var node in active)
        {
            ImGui.TextUnformatted($"{node.ItemSummary()}  [{NodeFormat.JobLabel(node.Job)}, {NodeFormat.KindLabel(node)}]");
            ImGui.TextUnformatted($"  {NodeFormat.TimeLeft(node, tracker.CurrentHour)} left  -  {NodeFormat.Coordinates(node)}"
                                + DistanceSuffix(node));

            if (ImGui.Button($"Map##map{node.BaseId}"))
                this.plugin.ShowOnMap();

            ImGui.Separator();
        }
    }

    private void DrawUpcoming(NodeTracker tracker)
    {
        var upcoming = tracker.Upcoming;
        if (upcoming.Count == 0)
        {
            ImGui.TextUnformatted("No further windows in this area.");
            return;
        }

        ImGui.TextUnformatted($"Coming up ({upcoming.Count}):");
        foreach (var node in upcoming)
        {
            var hours = node.Uptime.HoursUntilUp(tracker.CurrentHour);
            var when = hours switch
            {
                0 => "now",
                1 => "in 1 Eorzea hour",
                _ => $"in {hours} Eorzea hours",
            };

            ImGui.TextUnformatted($"{node.ItemSummary()}  [{NodeFormat.JobLabel(node.Job)}]  {when}  ({NodeFormat.Window(node)})");
        }
    }

    private string DistanceSuffix(GatheringNode node)
        => this.plugin.DistanceTo(node) is { } distance ? $"  -  {distance:F0}y" : string.Empty;
}
