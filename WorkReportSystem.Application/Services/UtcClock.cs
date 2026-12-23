namespace WorkReportSystem.Application.Services;

internal static class UtcClock
{
    /// <summary>datetime2(3) に保存される値と応答を一致させるため、ミリ秒に切り捨てる。</summary>
    public static DateTime Now() => Now(TimeProvider.System);

    public static DateTime Now(TimeProvider clock)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}