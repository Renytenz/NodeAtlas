using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace NodeAtlas.Windows;

/// <summary> Auto sized so no option can be clipped by a persisted window size. </summary>
internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin)
        : base("NodeAtlas settings###NodeAtlasConfig")
    {
        this.plugin = plugin;
        this.Flags = ImGuiWindowFlags.AlwaysAutoResize;
        this.RespectCloseHotkey = true;
    }

    public override void Draw()
    {
        var config = this.plugin.Configuration;
        var changed = false;

        ImGui.TextUnformatted("Map");
        ImGui.Separator();

        changed |= Toggle("Show nodes on the map", config.PlaceMarkers, value => config.PlaceMarkers = value);
        changed |= Toggle("Open map in gathering log mode", config.ReopenInGatheringLogMode, value => config.ReopenInGatheringLogMode = value);
        changed |= Toggle("Also add regular map markers", config.UseFallbackMarkers, value => config.UseFallbackMarkers = value);
        changed |= Toggle("Only mark my current gathering job", config.OnlyCurrentJob, value => config.OnlyCurrentJob = value);

        ImGui.Separator();
        ImGui.TextUnformatted("Window");

        changed |= Toggle("List nodes that are not up yet", config.ShowUpcoming, value => config.ShowUpcoming = value);
        changed |= Toggle("Show diagnostics line", config.ShowDiagnostics, value => config.ShowDiagnostics = value);

        ImGui.Separator();
        ImGui.TextUnformatted("Chat");

        changed |= Toggle("Print messages in chat", config.PrintChatMessages, value => config.PrintChatMessages = value);

        if (changed)
            this.plugin.SaveConfiguration();
    }

    private static bool Toggle(string label, bool current, System.Action<bool> apply)
    {
        var value = current;
        if (!ImGui.Checkbox(label, ref value) || value == current)
            return false;

        apply(value);
        return true;
    }
}

