using System;

namespace NodeAtlas.Gathering;

/// <summary> Eorzea time helpers. One Eorzea hour is 175 real seconds, one Eorzea day 70 real minutes. </summary>
internal static class EorzeaTime
{
    public const int HoursPerDay = 24;
    public const int MinutesPerDay = 1440;

    /// <summary> 175 seconds per Eorzea hour. </summary>
    public const long MillisecondsPerEorzeaHour = 175_000;

    /// <summary> Total Eorzea minutes elapsed since the Unix epoch. </summary>
    public static long TotalEorzeaMinutes()
        => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 144 / 7 / 60_000;

    /// <summary>
    /// Fractional Eorzea minutes since the epoch. Used for the countdown so that seconds are not
    /// rounded to whole Eorzea minutes (one of which is almost three real seconds).
    /// </summary>
    public static double TotalEorzeaMinutesF()
        => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 144.0 / 7.0 / 60_000.0;

    public static int CurrentHour()
        => (int)(TotalEorzeaMinutes() / 60 % HoursPerDay);

    public static int MinuteOfDay()
        => (int)(TotalEorzeaMinutes() % MinutesPerDay);

    public static double MinuteOfDayF()
        => TotalEorzeaMinutesF() % MinutesPerDay;

    /// <summary> Real seconds for the given number of Eorzea minutes (175 s per Eorzea hour). </summary>
    public static double RealSecondsForEorzeaMinutes(double eorzeaMinutes)
        => eorzeaMinutes * (MillisecondsPerEorzeaHour / 60.0) / 1000.0;

    public static TimeSpan RealTimeUntilEorzeaMinutes(double eorzeaMinutes)
        => TimeSpan.FromSeconds(RealSecondsForEorzeaMinutes(eorzeaMinutes));
}
