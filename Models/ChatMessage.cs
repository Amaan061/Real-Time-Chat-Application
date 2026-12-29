namespace RealTimeChatApp.Models;

public enum MessageType
{
    Text,
    System,
    Private
}

public sealed record ChatMessage
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Room { get; init; } = string.Empty;
    public string Sender { get; init; } = string.Empty;
    public string AvatarColor { get; init; } = "#6366f1";
    public string Content { get; init; } = string.Empty;
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public MessageType Type { get; init; } = MessageType.Text;
    public string? Recipient { get; init; }
}
