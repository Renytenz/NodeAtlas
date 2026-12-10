using Dalamud.Configuration;

namespace NodeAtlas;

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary> Master switch for the map markers. </summary>
    public bool PlaceMarkers { get; set; } = true;

    /// <summary>
    /// Reopen the map in gathering log mode so the game draws the gathering node icons with their
    /// hover tooltips. This is what the Gathering Log itself uses.
    /// </summary>
    public bool ReopenInGatheringLogMode { get; set; } = true;

    /// <summary> Additionally add regular map markers, which a normally opened map also draws. </summary>
    public bool UseFallbackMarkers { get; set; } = true;

    /// <summary> Only mark nodes matching the gathering job the player currently has. </summary>
    public bool OnlyCurrentJob { get; set; } = false;

    /// <summary> Also list nodes that are not up yet. </summary>
    public bool ShowUpcoming { get; set; } = true;

    /// <summary> Print messages in chat. </summary>
    public bool PrintChatMessages { get; set; } = false;

    /// <summary> Whether the node list window is shown. </summary>
    public bool ShowMainWindow { get; set; } = false;

    /// <summary> Show a diagnostic line in the node list window. </summary>
    public bool ShowDiagnostics { get; set; } = true;
}


