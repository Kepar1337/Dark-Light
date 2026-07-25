namespace DarkLight.Services;

public interface IScheduleService
{
    /// <summary>
    /// Runs the tick from SPEC §7.2 immediately. Used for start-up catch-up (FR-23) and for every
    /// resynchronisation trigger in FR-25.
    /// </summary>
    /// <param name="reason">Short description for the log, e.g. <c>"resume"</c>.</param>
    void Resync(string reason);
}
