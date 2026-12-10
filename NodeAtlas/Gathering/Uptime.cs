using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.Excel.Sheets;

namespace NodeAtlas.Gathering;

/// <summary>
/// A 24 bit set of Eorzea hours during which a time limited node is up.
/// Bit N is set when the node is up during Eorzea hour N.
/// </summary>
internal readonly struct Uptime
{
    private const uint AllHoursValue = 0x00FFFFFF;
    private readonly uint hours;

    public Uptime(uint hours)
        => this.hours = hours & AllHoursValue;

    public static Uptime Always
        => new(AllHoursValue);

    public bool IsAlwaysUp
        => (hours & AllHoursValue) == AllHoursValue;

    public bool IsNeverUp
        => hours == 0;

    public uint RawHours
        => hours;

    public bool IsUp(int hour)
        => ((hours >> (hour % EorzeaTime.HoursPerDay)) & 1) == 1;

    /// <summary> The hour (exclusive end) at which the current block of uptime ends, or -1 if the node is not up. </summary>
    public int CurrentBlockEndHour(int hour)
    {
        if (IsAlwaysUp)
            return (hour + 1) % EorzeaTime.HoursPerDay;

        if (!IsUp(hour))
            return -1;

        var end = hour;
        for (var i = 1; i <= EorzeaTime.HoursPerDay; ++i)
        {
            var next = (hour + i) % EorzeaTime.HoursPerDay;
            if (!IsUp(next))
            {
                end = next;
                break;
            }
        }

        return end;
    }

    /// <summary> Number of hours until the node is next up (0 if it is up right now). </summary>
    public int HoursUntilUp(int hour)
    {
        if (IsNeverUp)
            return -1;

        if (IsUp(hour))
            return 0;

        for (var i = 1; i < EorzeaTime.HoursPerDay; ++i)
        {
            if (IsUp((hour + i) % EorzeaTime.HoursPerDay))
                return i;
        }

        return -1;
    }

    /// <summary> Human readable list of uptime blocks, e.g. "08:00-10:00, 16:00-18:00 ET". </summary>
    public string Describe()
    {
        if (IsAlwaysUp)
            return "always";

        if (IsNeverUp)
            return "never";

        var blocks = new List<string>();
        var start = -1;
        for (var hour = 0; hour < EorzeaTime.HoursPerDay; ++hour)
        {
            if (IsUp(hour))
            {
                if (start < 0)
                    start = hour;
            }
            else if (start >= 0)
            {
                blocks.Add($"{start:D2}:00-{hour:D2}:00");
                start = -1;
            }
        }

        if (start >= 0)
            blocks.Add($"{start:D2}:00-24:00");

        return string.Join(", ", blocks) + " ET";
    }

    /// <summary> Convert a 'rare pop' table (unspoiled and legendary nodes) into an uptime bitfield. </summary>
    public static Uptime FromRarePopTime(GatheringRarePopTimeTable table)
    {
        var starts = table.StartTime.ToArray();
        var durations = table.Duration.ToArray();
        var count = Math.Min(starts.Length, durations.Length);

        var bits = 0u;
        for (var i = 0; i < count; ++i)
        {
            int start = starts[i];
            int duration = durations[i];
            if (duration == 0)
                continue;

            // The table stores HHMM values; 160 is a special case for a two hour window.
            if (duration == 160)
                duration = 200;

            var end = (start + duration) % 2400;
            bits |= FromHhMm((ushort)start, (ushort)end);
        }

        return new Uptime(bits);
    }

    /// <summary> Convert ephemeral (HHMM) start and end times into an uptime bitfield. </summary>
    public static Uptime FromEphemeral(ushort start, ushort end)
        => new(FromHhMm(start, end));

    private static uint FromHhMm(ushort start, ushort end)
    {
        if (start == end || start > 2400 || end > 2400)
            return AllHoursValue;

        var startHour = start / 100;
        var endHour = end / 100;

        if (endHour < startHour)
            endHour += EorzeaTime.HoursPerDay;

        var bits = 0u;
        for (var hour = startHour; hour < endHour; ++hour)
            bits |= 1u << (hour % EorzeaTime.HoursPerDay);

        return bits;
    }
}

