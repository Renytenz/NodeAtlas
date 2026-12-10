using System;
using System.Globalization;
using NodeAtlas.Gathering;

namespace NodeAtlas;

/// <summary> Shared text formatting. </summary>
internal static class NodeFormat
{
    public static string JobLabel(GatherJob job)
        => job == GatherJob.Miner ? "Miner" : "Botanist";

    public static string KindLabel(GatheringNode node)
        => node.IsLegendary ? "Legendary" : "Unspoiled";

    /// <summary> Eorzea minutes left in the current spawn window, including the fraction of the current minute. </summary>
    public static double MinutesLeft(GatheringNode node, int currentHour)
    {
        var endHour = node.Uptime.CurrentBlockEndHour(currentHour);
        if (endHour < 0)
            return 0.0;

        var endMinute = endHour * 60.0;
        if (endMinute == 0.0)
            endMinute = EorzeaTime.MinutesPerDay;

        var remaining = endMinute - EorzeaTime.MinuteOfDayF();
        while (remaining < 0.0)
            remaining += EorzeaTime.MinutesPerDay;

        return remaining;
    }

    /// <summary> Real time left in the window, with seconds, e.g. "3m 39s" or "1h 04m 12s". </summary>
    public static string TimeLeft(GatheringNode node, int currentHour)
    {
        var seconds = EorzeaTime.RealSecondsForEorzeaMinutes(MinutesLeft(node, currentHour));
        var span = TimeSpan.FromSeconds(Math.Max(0.0, seconds));

        return span.TotalHours >= 1.0
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalHours}h {span.Minutes:D2}m {span.Seconds:D2}s")
            : string.Create(CultureInfo.InvariantCulture, $"{span.Minutes}m {span.Seconds:D2}s");
    }

    public static string Coordinates(GatheringNode node)
        => string.Create(CultureInfo.InvariantCulture, $"{node.MapX:F1}, {node.MapY:F1}");

    public static string Window(GatheringNode node)
        => node.Uptime.Describe();

    private static string Until(GatheringNode node, int currentHour)
    {
        var endHour = node.Uptime.CurrentBlockEndHour(currentHour);
        return endHour < 0 ? "??:00" : string.Create(CultureInfo.InvariantCulture, $"{endHour:D2}:00");
    }

    /// <summary> Hover text for a map marker: materials, kind and time left. </summary>
    public static string MarkerTooltip(GatheringNode node, int currentHour)
        => $"{node.ItemSummary()}\n"
         + $"{KindLabel(node)} {JobLabel(node.Job)} node - {Coordinates(node)}\n"
         + $"{TimeLeft(node, currentHour)} left (until {Until(node, currentHour)} ET)";
}

