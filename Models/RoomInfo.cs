namespace RealTimeChatApp.Models;

public sealed record RoomInfo
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public bool IsDefault { get; init; }
    public int MemberCount { get; init; }
}
