# PulseChat — Real-Time Chat Application (.NET & SignalR)

A modern, responsive real-time chat application built with **ASP.NET Core 9.0** and **SignalR**. Supports multi-room group chat, dynamic room creation, private direct messages (DMs), live typing indicators, online presence tracking, automatic reconnection, and a clean dark-mode UI.

## Features

- **Real-Time Group Rooms**: Join default rooms (`#general`, `#tech`, `#random`, `#announcements`) and switch seamlessly with live message history.
- **Dynamic Room Creation**: Create custom chat rooms on the fly; all connected clients receive instant updates.
- **Private Direct Messages (DMs)**: Click any online member to start a private 1-on-1 conversation with unread notification badges and toast alerts.
- **Live Presence & Typing Indicators**: Real-time online user lists, per-room member counts, and debounced typing indicators for both rooms and DMs.
- **Automatic Reconnection**: Built-in SignalR reconnect strategy with live connection status badge (`Live` / `Reconnecting` / `Offline`).
- **Safe Rich Formatting**: HTML-escaped messages with inline `` `code` `` rendering, auto-linked URLs, and a quick emoji picker.
- **REST Diagnostics Endpoints**:
  - `GET /health` — Health check endpoint
  - `GET /api/stats` — Live online users, room count, and message totals
  - `GET /api/rooms` — Active room directory and member counts
- **Responsive UI**: Works cleanly on desktop and mobile with slide-out sidebars.

## Tech Stack

- **Backend**: ASP.NET Core 9.0 (`net9.0`), SignalR, `System.Collections.Concurrent` thread-safe state store
- **Frontend**: Vanilla HTML5, CSS3 (modern dark theme), ES6 JavaScript, `@microsoft/signalr` client
- **Containerization**: Multi-stage `Dockerfile` ready for deployment

## Project Structure

```text
├── Hubs/
│   └── ChatHub.cs              # SignalR hub (rooms, DMs, typing, presence)
├── Models/
│   ├── ChatMessage.cs          # Message record & MessageType enum
│   ├── RoomInfo.cs             # Room metadata record
│   └── UserConnection.cs       # Active client connection state
├── Services/
│   └── ChatStateService.cs     # Thread-safe in-memory store & history manager
├── wwwroot/
│   ├── index.html              # Join overlay & 3-column chat shell
│   ├── css/styles.css          # Dark glassmorphic responsive styling
│   └── js/chat.js              # SignalR client & UI controller
├── Dockerfile                  # Multi-stage production container build
├── Program.cs                  # Minimal API & SignalR hub wiring
└── RealTimeChatApp.csproj
```

## Getting Started

### Prerequisites

- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

### Run Locally

```bash
dotnet restore
dotnet run
```

Open the URL printed in the terminal (e.g. `http://localhost:5000` or `https://localhost:7xxx`) in two or more browser tabs to test real-time messaging, room switching, typing indicators, and private DMs.

### Run with Docker

```bash
docker build -t pulsechat .
docker run -p 8080:8080 pulsechat
```

Then visit `http://localhost:8080`.

## SignalR Hub Events (`/chathub`)

| Direction | Event | Description |
| --- | --- | --- |
| Client → Server | `JoinChat(username, room)` | Registers the user, assigns an avatar color, and loads history |
| Client → Server | `SwitchRoom(newRoom)` | Moves the user between SignalR groups and sends room history |
| Client → Server | `CreateRoom(roomName, description)` | Creates a new room and broadcasts the updated list |
| Client → Server | `SendMessage(content)` | Broadcasts a message to the user's active room group |
| Client → Server | `SendPrivateMessage(targetUsername, content)` | Sends a direct message to a specific online user |
| Client → Server | `GetPrivateHistory(otherUsername)` | Retrieves prior DMs between two users |
| Client → Server | `SetTyping(isTyping, dmRecipient)` | Broadcasts real-time typing status |
| Server → Client | `Joined`, `RoomSwitched`, `RoomsUpdated`, `UsersUpdated`, `ReceiveMessage`, `ReceivePrivateMessage`, `PrivateHistory`, `UserTyping`, `RoomError`, `PrivateError` | Real-time state & message updates |

## License

MIT
