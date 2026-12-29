using Microsoft.AspNetCore.SignalR;
using RealTimeChatApp.Models;
using RealTimeChatApp.Services;

namespace RealTimeChatApp.Hubs;

public sealed class ChatHub(ChatStateService state) : Hub
{
    public async Task JoinChat(string username, string room)
    {
        var user = state.AddConnection(Context.ConnectionId, username, room);
        await Groups.AddToGroupAsync(Context.ConnectionId, user.CurrentRoom);

        var joinNotice = new ChatMessage
        {
            Room = user.CurrentRoom,
            Sender = "System",
            AvatarColor = "#64748b",
            Content = $"{user.Username} joined #{user.CurrentRoom}.",
            Type = MessageType.System
        };
        state.AddRoomMessage(joinNotice);

        await Clients.Caller.SendAsync("Joined", new
        {
            user.Username,
            user.AvatarColor,
            Room = user.CurrentRoom,
            Rooms = state.GetRooms(),
            History = state.GetRoomHistory(user.CurrentRoom),
            Users = state.GetAllOnlineUsers()
        });

        await Clients.OthersInGroup(user.CurrentRoom).SendAsync("ReceiveMessage", joinNotice);
        await BroadcastPresenceAsync();
    }

    public async Task SwitchRoom(string newRoom)
    {
        var user = state.GetUser(Context.ConnectionId);
        if (user is null)
        {
            return;
        }

        var targetRoom = ChatStateService.NormalizeRoomName(newRoom);
        if (!state.RoomExists(targetRoom) || string.Equals(user.CurrentRoom, targetRoom, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var previousRoom = user.CurrentRoom;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, previousRoom);

        var leaveNotice = new ChatMessage
        {
            Room = previousRoom,
            Sender = "System",
            AvatarColor = "#64748b",
            Content = $"{user.Username} left #{previousRoom}.",
            Type = MessageType.System
        };
        state.AddRoomMessage(leaveNotice);
        await Clients.Group(previousRoom).SendAsync("ReceiveMessage", leaveNotice);

        user.CurrentRoom = targetRoom;
        await Groups.AddToGroupAsync(Context.ConnectionId, targetRoom);

        var joinNotice = new ChatMessage
        {
            Room = targetRoom,
            Sender = "System",
            AvatarColor = "#64748b",
            Content = $"{user.Username} joined #{targetRoom}.",
            Type = MessageType.System
        };
        state.AddRoomMessage(joinNotice);

        await Clients.Caller.SendAsync("RoomSwitched", new
        {
            Room = targetRoom,
            History = state.GetRoomHistory(targetRoom)
        });

        await Clients.OthersInGroup(targetRoom).SendAsync("ReceiveMessage", joinNotice);
        await BroadcastPresenceAsync();
    }

    public async Task CreateRoom(string roomName, string? description)
    {
        var user = state.GetUser(Context.ConnectionId);
        if (user is null)
        {
            return;
        }

        var (created, room, error) = state.CreateRoom(roomName, description);
        if (!created || room is null)
        {
            await Clients.Caller.SendAsync("RoomError", error ?? "Unable to create room.");
            return;
        }

        await Clients.All.SendAsync("RoomsUpdated", state.GetRooms());
        await SwitchRoom(room.Name);
    }

    public async Task SendMessage(string content)
    {
        var user = state.GetUser(Context.ConnectionId);
        if (user is null || string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var trimmed = content.Trim();
        if (trimmed.Length > 2000)
        {
            trimmed = trimmed[..2000];
        }

        var message = new ChatMessage
        {
            Room = user.CurrentRoom,
            Sender = user.Username,
            AvatarColor = user.AvatarColor,
            Content = trimmed,
            Type = MessageType.Text
        };

        state.AddRoomMessage(message);
        await Clients.Group(user.CurrentRoom).SendAsync("ReceiveMessage", message);
    }

    public async Task SendPrivateMessage(string targetUsername, string content)
    {
        var sender = state.GetUser(Context.ConnectionId);
        if (sender is null || string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(targetUsername))
        {
            return;
        }

        var recipient = state.FindUserByName(targetUsername);
        if (recipient is null || string.Equals(sender.ConnectionId, recipient.ConnectionId, StringComparison.Ordinal))
        {
            await Clients.Caller.SendAsync("PrivateError", "User is no longer online.");
            return;
        }

        var trimmed = content.Trim();
        if (trimmed.Length > 2000)
        {
            trimmed = trimmed[..2000];
        }

        var message = new ChatMessage
        {
            Room = $"dm:{recipient.Username}",
            Sender = sender.Username,
            Recipient = recipient.Username,
            AvatarColor = sender.AvatarColor,
            Content = trimmed,
            Type = MessageType.Private
        };

        state.AddPrivateMessage(message);

        await Clients.Client(sender.ConnectionId).SendAsync("ReceivePrivateMessage", message);
        await Clients.Client(recipient.ConnectionId).SendAsync("ReceivePrivateMessage", message);
    }

    public async Task GetPrivateHistory(string otherUsername)
    {
        var sender = state.GetUser(Context.ConnectionId);
        if (sender is null || string.IsNullOrWhiteSpace(otherUsername))
        {
            return;
        }

        var history = state.GetPrivateHistory(sender.Username, otherUsername);
        await Clients.Caller.SendAsync("PrivateHistory", new
        {
            WithUser = otherUsername,
            Messages = history
        });
    }

    public async Task SetTyping(bool isTyping, string? dmRecipient = null)
    {
        var user = state.GetUser(Context.ConnectionId);
        if (user is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(dmRecipient))
        {
            var recipient = state.FindUserByName(dmRecipient);
            if (recipient is not null)
            {
                await Clients.Client(recipient.ConnectionId)
                    .SendAsync("UserTyping", user.Username, isTyping, true);
            }
            return;
        }

        await Clients.OthersInGroup(user.CurrentRoom)
            .SendAsync("UserTyping", user.Username, isTyping, false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var user = state.RemoveConnection(Context.ConnectionId);
        if (user is not null)
        {
            var leaveNotice = new ChatMessage
            {
                Room = user.CurrentRoom,
                Sender = "System",
                AvatarColor = "#64748b",
                Content = $"{user.Username} disconnected.",
                Type = MessageType.System
            };

            state.AddRoomMessage(leaveNotice);
            await Clients.Group(user.CurrentRoom).SendAsync("ReceiveMessage", leaveNotice);
            await BroadcastPresenceAsync();
        }

        await base.OnDisconnectedAsync(exception);
    }

    private Task BroadcastPresenceAsync()
    {
        return Task.WhenAll(
            Clients.All.SendAsync("RoomsUpdated", state.GetRooms()),
            Clients.All.SendAsync("UsersUpdated", state.GetAllOnlineUsers())
        );
    }
}
