namespace Events.Application;

public static class CacheKeysHelper
{
    public const string EventFormat = "event:{0}";
    public const string TopEvents = "events:top10";

    public static string GetEventKey(Guid id) => string.Format(EventFormat, id);
}
