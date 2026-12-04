using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;

namespace Nimbus.Domain.Constants;

// Tên exchange / routing key / queue trên RabbitMQ.
// Thêm luồng message mới: chỉ cần thêm giá trị enum với [Description("tên-thật")],
// RabbitMqClient tự khai báo exchange, queue, DLX, DLQ và binding khi dùng lần đầu.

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
    /// <summary>Consumer: worker Python xử lý file upload và xóa document khỏi LightRAG.</summary>
    [Description("nimbus.file-uploaded")]
    FileUploaded,
}

public static class RabbitMqNames
{
    private static readonly ConcurrentDictionary<Enum, string> Cache = new();

    /// <summary>Lấy tên thật từ [Description]; không có thì dùng tên enum.</summary>
    public static string ToName(this Enum value) => Cache.GetOrAdd(value, static v =>
        v.GetType().GetField(v.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString());

    /// <summary>Dead-letter exchange của 1 exchange: "{exchange}.dlx".</summary>
    public static string DeadLetterExchange(string exchange) => $"{exchange}.dlx";

    /// <summary>Dead-letter queue của 1 queue: "{queue}.dlq".</summary>
    public static string DeadLetterQueue(string queue) => $"{queue}.dlq";
}
