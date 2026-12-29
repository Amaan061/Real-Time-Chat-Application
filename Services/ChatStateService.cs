using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using RealTimeChatApp.Models;

namespace RealTimeChatApp.Services;

public sealed class ChatStateService
{
    private const int MaxMessagesPerChannel = 150;

    private static readonly string[] AvatarPalette =
    [
        "#6366f1", // Indigo
        "#8b5cf6", // Violet
        "#ec4899", // Pink
        "#f43f5e", // Rose
        "#f59e0b", // Amber
        "#10b981", // Emerald
        "#06b6d4", // Cyan
        "#3b82f6", // Blue
        "#14b8a6", // Teal
        "#a855f7"  // Purple
    ];

    private readonly ConcurrentDictionary<string, UserConnection> _connections = new();
    private readonly ConcurrentDictionary<string, RoomInfo> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, List<ChatMessage>> _roomMessages = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, List<ChatMessage>> _privateMessages = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _roomHistoryLock = new();
    private readonly object _privateHistoryLock = new();
    private int _colorIndex;
    private long _totalMessagesSent;

    public ChatStateService()
    {
        SeedDefaultRoom("general", "General discussion and team updates", isDefault: true);
        SeedDefaultRoom("tech", "Engineering, .NET, SignalR & architecture", isDefault: true);
        SeedDefaultRoom("random", "Casual chat, memes, and off-topic fun", isDefault: true);
        SeedDefaultRoom("announcements", "Important updates and releases", isDefault: true);
    }

    private void SeedDefaultRoom(string name, string description, bool isDefault)
    {
        _rooms[name] = new RoomInfo
        {
            Name = name,
            Description = description,
            IsDefault = isDefault,
            MemberCount = 0
        };

        _roomMessages[name] =
        [
            new ChatMessage
            {
                Room = name,
                Sender = "System",
                AvatarColor = "#64748b",
                Content = $"Welcome to #{name} — {description}.",
                Type = MessageType.System
            }
        ];
    }

    public static string NormalizeRoomName(string? roomName)
    {
        if (string.IsNullOrWhiteSpace(roomName))
        {
            return "general";
        }

        var cleaned = Regex.Replace(roomName.Trim().ToLowerInvariant(), @"[^a-z0-9-_]", "-");
        cleaned = Regex.Replace(cleaned, @"-+", "-").Trim('-');

        return string.IsNullOrEmpty(cleaned)
            ? "general"
            : cleaned.Length > 28 ? cleaned[..28] : cleaned;
    }

    public static string SanitizeUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return string.Empty;
        }

        var trimmed = Regex.Replace(username.Trim(), @"\s+", " ");
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }

    public string EnsureUniqueUsername(string desiredUsername)
    {
        var baseName = SanitizeUsername(desiredUsername);
        if (string.IsNullOrEmpty(baseName))
        {
            baseName = $"Guest{Random.Shared.Next(100, 999)}";
        }

        var existing = _connections.Values
            .Select(u => u.Username)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!existing.Contains(baseName))
        {
            return baseName;
        }

        for (var i = 2; i < 1000; i++)
        {
            var candidate = $"{baseName}_{i}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseName}_{Guid.NewGuid().ToString("N")[..4]}";
    }

    public UserConnection AddConnection(string connectionId, string username, string room)
    {
        var normalizedRoom = NormalizeRoomName(room);
        if (!_rooms.ContainsKey(normalizedRoom))
        {
            normalizedRoom = "general";
        }

        var uniqueName = EnsureUniqueUsername(username);
        var color = AvatarPalette[Interlocked.Increment(ref _colorIndex) % AvatarPalette.Length];

        var user = new UserConnection
        {
            ConnectionId = connectionId,
            Username = uniqueName,
            AvatarColor = color,
            CurrentRoom = normalizedRoom
        };

        _connections[connectionId] = user;
        return user;
    }

    public UserConnection? RemoveConnection(string connectionId)
    {
        return _connections.TryRemove(connectionId, out var user) ? user : null;
    }

    public UserConnection? GetUser(string connectionId)
    {
        return _connections.TryGetValue(connectionId, out var user) ? user : null;
    }

    public UserConnection? FindUserByName(string username)
    {
        return _connections.Values
            .FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));
    }

    public (bool Created, RoomInfo? Room, string? Error) CreateRoom(string rawName, string? description)
    {
        var name = NormalizeRoomName(rawName);
        if (name.Length < 2)
        {
            return (false, null, "Room name must be at least 2 characters.");
        }

        if (_rooms.ContainsKey(name))
        {
            return (false, null, $"Room #{name} already exists.");
        }

        var cleanDesc = string.IsNullOrWhiteSpace(description)
            ? $"Community room for #{name}"
            : description.Trim();

        if (cleanDesc.Length > 100)
        {
            cleanDesc = cleanDesc[..100];
        }

        var room = new RoomInfo
        {
            Name = name,
            Description = cleanDesc,
            IsDefault = false,
            MemberCount = 0
        };

        if (!_rooms.TryAdd(name, room))
        {
            return (false, null, $"Room #{name} already exists.");
        }

        _roomMessages[name] =
        [
            new ChatMessage
            {
                Room = name,
                Sender = "System",
                AvatarColor = "#64748b",
                Content = $"Room #{name} was created — {cleanDesc}.",
                Type = MessageType.System
            }
        ];

        return (true, room, null);
    }

    public bool RoomExists(string roomName) => _rooms.ContainsKey(NormalizeRoomName(roomName));

    public IReadOnlyList<RoomInfo> GetRooms()
    {
        var counts = _connections.Values
            .GroupBy(u => u.CurrentRoom, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        return _rooms.Values
            .OrderByDescending(r => r.IsDefault)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => r with { MemberCount = counts.GetValueOrDefault(r.Name, 0) })
            .ToList();
    }

    public IReadOnlyList<object> GetUsersInRoom(string roomName)
    {
        var normalized = NormalizeRoomName(roomName);
        return _connections.Values
            .Where(u => string.Equals(u.CurrentRoom, normalized, StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
            .Select(u => new
            {
                u.Username,
                u.AvatarColor,
                u.CurrentRoom,
                u.JoinedAt
            })
            .ToList();
    }

    public IReadOnlyList<object> GetAllOnlineUsers()
    {
        return _connections.Values
            .OrderBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
            .Select(u => new
            {
                u.Username,
                u.AvatarColor,
                u.CurrentRoom,
                u.JoinedAt
            })
            .ToList();
    }

    public void AddRoomMessage(ChatMessage message)
    {
        var list = _roomMessages.GetOrAdd(message.Room, _ => []);
        lock (_roomHistoryLock)
        {
            list.Add(message);
            if (list.Count > MaxMessagesPerChannel)
            {
                list.RemoveAt(0);
            }
        }

        if (message.Type == MessageType.Text)
        {
            Interlocked.Increment(ref _totalMessagesSent);
        }
    }

    public IReadOnlyList<ChatMessage> GetRoomHistory(string roomName)
    {
        var normalized = NormalizeRoomName(roomName);
        if (!_roomMessages.TryGetValue(normalized, out var list))
        {
            return [];
        }

        lock (_roomHistoryLock)
        {
            return list.ToList();
        }
    }

    public void AddPrivateMessage(ChatMessage message)
    {
        if (string.IsNullOrEmpty(message.Recipient))
        {
            return;
        }

        var key = BuildPrivateKey(message.Sender, message.Recipient);
        var list = _privateMessages.GetOrAdd(key, _ => []);
        lock (_privateHistoryLock)
        {
            list.Add(message);
            if (list.Count > MaxMessagesPerChannel)
            {
                list.RemoveAt(0);
            }
        }

        Interlocked.Increment(ref _totalMessagesSent);
    }

    public IReadOnlyList<ChatMessage> GetPrivateHistory(string userA, string userB)
    {
        var key = BuildPrivateKey(userA, userB);
        if (!_privateMessages.TryGetValue(key, out var list))
        {
            return [];
        }

        lock (_privateHistoryLock)
        {
            return list.ToList();
        }
    }

    public object GetStats()
    {
        return new
        {
            onlineUsers = _connections.Count,
            activeRooms = _rooms.Count,
            totalMessages = Interlocked.Read(ref _totalMessagesSent),
            serverTimeUtc = DateTimeOffset.UtcNow
        };
    }

    private static string BuildPrivateKey(string userA, string userB)
    {
        var first = userA.ToLowerInvariant();
        var second = userB.ToLowerInvariant();
        return string.CompareOrdinal(first, second) <= 0
            ? $"{first}::{second}"
            : $"{second}::{first}";
    }
}
