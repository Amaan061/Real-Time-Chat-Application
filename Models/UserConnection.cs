namespace RealTimeChatApp.Models;

public sealed class UserConnection
{
    public required string ConnectionId { get; init; }
    public required string Username { get; init; }
    public required string AvatarColor { get; init; }
    public required string CurrentRoom { get; set; }
    public DateTimeOffset JoinedAt { get; init; } = DateTimeOffset.UtcNow;
}
