using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;

namespace Nimbus.Domain.Constants;


public enum RabbitExchange
{
    [Description("nimbus.files")]
    Files,
}

public enum RabbitRoutingKey
{
    [Description("file.uploaded")]
    FileUploaded,

    [Description("file.deleted")]
    FileDeleted,
}

public enum RabbitQueue
{
    [Description("nimbus.file-uploaded")]
    FileUploaded,
}

public static class RabbitMqNames
{
    private static readonly ConcurrentDictionary<Enum, string> Cache = new();

    public static string ToName(this Enum value) => Cache.GetOrAdd(value, static v =>
        v.GetType().GetField(v.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString());

    public static string DeadLetterExchange(string exchange) => $"{exchange}.dlx";

    public static string DeadLetterQueue(string queue) => $"{queue}.dlq";
}
