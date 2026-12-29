(() => {
    "use strict";

    const EMOJIS = ["😀", "😂", "🔥", "🚀", "👍", "❤️", "🎉", "😎", "🤔", "👏", "✨", "💡", "🙏", "🙌", "💻", "🎯"];

    const state = {
        connection: null,
        username: "",
        avatarColor: "#6366f1",
        activeMode: "room", // "room" | "dm"
        activeRoom: "general",
        activeDmUser: null,
        rooms: [],
        users: [],
        dmThreads: new Set(),
        unreadCounts: new Map(),
        typingUsers: new Map(),
        typingTimeout: null,
        isTyping: false
    };

    const el = {
        joinScreen: document.getElementById("joinScreen"),
        joinForm: document.getElementById("joinForm"),
        usernameInput: document.getElementById("usernameInput"),
        initialRoomSelect: document.getElementById("initialRoomSelect"),
        joinButton: document.getElementById("joinButton"),
        joinError: document.getElementById("joinError"),
        appShell: document.getElementById("appShell"),
        connectionBadge: document.getElementById("connectionBadge"),
        roomList: document.getElementById("roomList"),
        dmList: document.getElementById("dmList"),
        userList: document.getElementById("userList"),
        memberBadge: document.getElementById("memberBadge"),
        onlineCountLabel: document.getElementById("onlineCountLabel"),
        myAvatar: document.getElementById("myAvatar"),
        myUsername: document.getElementById("myUsername"),
        activeChatTitle: document.getElementById("activeChatTitle"),
        activeChatSubtitle: document.getElementById("activeChatSubtitle"),
        messageList: document.getElementById("messageList"),
        typingIndicator: document.getElementById("typingIndicator"),
        messageForm: document.getElementById("messageForm"),
        messageInput: document.getElementById("messageInput"),
        emojiBtn: document.getElementById("emojiBtn"),
        emojiPicker: document.getElementById("emojiPicker"),
        openCreateRoomBtn: document.getElementById("openCreateRoomBtn"),
        createRoomModal: document.getElementById("createRoomModal"),
        closeCreateRoomBtn: document.getElementById("closeCreateRoomBtn"),
        cancelCreateRoomBtn: document.getElementById("cancelCreateRoomBtn"),
        createRoomForm: document.getElementById("createRoomForm"),
        newRoomName: document.getElementById("newRoomName"),
        newRoomDesc: document.getElementById("newRoomDesc"),
        createRoomError: document.getElementById("createRoomError"),
        leftSidebar: document.getElementById("leftSidebar"),
        rightSidebar: document.getElementById("rightSidebar"),
        mobileMenuBtn: document.getElementById("mobileMenuBtn"),
        mobileUsersBtn: document.getElementById("mobileUsersBtn"),
        toastContainer: document.getElementById("toastContainer")
    };

    function escapeHtml(text) {
        const div = document.createElement("div");
        div.textContent = text;
        return div.innerHTML;
    }

    function formatMessageContent(raw) {
        let safe = escapeHtml(raw);
        // Inline code: `code`
        safe = safe.replace(/`([^`]+)`/g, "<code>$1</code>");
        // Auto-link URLs
        safe = safe.replace(/(https?:\/\/[^\s<]+)/g, '<a href="$1" target="_blank" rel="noopener noreferrer">$1</a>');
        return safe;
    }

    function formatTime(isoString) {
        const date = new Date(isoString);
        if (Number.isNaN(date.getTime())) return "";
        return date.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
    }

    function getInitials(name) {
        if (!name) return "?";
        const parts = name.trim().split(/\s+/);
        return parts.length >= 2
            ? (parts[0][0] + parts[1][0]).toUpperCase()
            : name.slice(0, 2).toUpperCase();
    }

    function showToast(text) {
        const toast = document.createElement("div");
        toast.className = "toast";
        toast.textContent = text;
        el.toastContainer.appendChild(toast);
        setTimeout(() => toast.remove(), 3500);
    }

    function setConnectionStatus(status) {
        el.connectionBadge.className = "status-pill";
        if (status === "connected") {
            el.connectionBadge.classList.add("status-connected");
            el.connectionBadge.textContent = "Live";
        } else if (status === "connecting") {
            el.connectionBadge.classList.add("status-connecting");
            el.connectionBadge.textContent = "Reconnecting";
        } else {
            el.connectionBadge.classList.add("status-disconnected");
            el.connectionBadge.textContent = "Offline";
        }
    }

    function updateChatHeader() {
        if (state.activeMode === "dm" && state.activeDmUser) {
            el.activeChatTitle.textContent = `@ ${state.activeDmUser}`;
            el.activeChatSubtitle.textContent = "Private direct message conversation";
            el.messageInput.placeholder = `Message @${state.activeDmUser}...`;
        } else {
            const room = state.rooms.find(r => r.name.toLowerCase() === state.activeRoom.toLowerCase());
            el.activeChatTitle.textContent = `#${state.activeRoom}`;
            el.activeChatSubtitle.textContent = room ? room.description : "Room conversation";
            el.messageInput.placeholder = `Message #${state.activeRoom}...`;
        }
    }

    function renderRooms() {
        el.roomList.innerHTML = "";
        state.rooms.forEach(room => {
            const li = document.createElement("li");
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "nav-item";
            if (state.activeMode === "room" && state.activeRoom.toLowerCase() === room.name.toLowerCase()) {
                btn.classList.add("active");
            }

            const label = document.createElement("span");
            label.className = "nav-item-label";
            label.textContent = `# ${room.name}`;

            const badge = document.createElement("span");
            badge.className = "badge";
            badge.textContent = String(room.memberCount ?? 0);

            btn.append(label, badge);
            btn.addEventListener("click", () => switchToRoom(room.name));
            li.appendChild(btn);
            el.roomList.appendChild(li);
        });
    }

    function renderDmList() {
        el.dmList.innerHTML = "";
        if (state.dmThreads.size === 0) {
            const empty = document.createElement("li");
            empty.className = "msg-system";
            empty.style.alignSelf = "stretch";
            empty.style.margin = "4px 6px";
            empty.textContent = "Click a member to DM";
            el.dmList.appendChild(empty);
            return;
        }

        state.dmThreads.forEach(peerName => {
            const li = document.createElement("li");
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "nav-item";
            if (state.activeMode === "dm" && state.activeDmUser?.toLowerCase() === peerName.toLowerCase()) {
                btn.classList.add("active");
            }

            const label = document.createElement("span");
            label.className = "nav-item-label";
            label.textContent = `@ ${peerName}`;
            btn.appendChild(label);

            const unread = state.unreadCounts.get(peerName.toLowerCase()) || 0;
            if (unread > 0) {
                const badge = document.createElement("span");
                badge.className = "badge badge-unread";
                badge.textContent = String(unread);
                btn.appendChild(badge);
            }

            btn.addEventListener("click", () => openDirectMessage(peerName));
            li.appendChild(btn);
            el.dmList.appendChild(li);
        });
    }

    function renderUsers() {
        el.userList.innerHTML = "";
        el.memberBadge.textContent = String(state.users.length);
        el.onlineCountLabel.textContent = `${state.users.length} online`;

        state.users.forEach(user => {
            const isSelf = user.username.toLowerCase() === state.username.toLowerCase();
            const li = document.createElement("li");
            li.className = isSelf ? "user-row is-self" : "user-row";
            li.title = isSelf ? "This is you" : `Send a direct message to ${user.username}`;

            const avatar = document.createElement("div");
            avatar.className = "avatar sm";
            avatar.style.backgroundColor = user.avatarColor || "#6366f1";
            avatar.textContent = getInitials(user.username);

            const meta = document.createElement("div");
            meta.className = "user-meta";

            const name = document.createElement("div");
            name.className = "user-name";
            name.textContent = isSelf ? `${user.username} (you)` : user.username;

            const room = document.createElement("div");
            room.className = "user-room";
            room.textContent = `#${user.currentRoom}`;

            meta.append(name, room);
            li.append(avatar, meta);

            if (!isSelf) {
                li.addEventListener("click", () => openDirectMessage(user.username));
            }
            el.userList.appendChild(li);
        });
    }

    function appendMessage(msg) {
        if (msg.type === "System") {
            const div = document.createElement("div");
            div.className = "msg-system";
            div.textContent = msg.content;
            el.messageList.appendChild(div);
            scrollToBottom();
            return;
        }

        const isOwn = msg.sender.toLowerCase() === state.username.toLowerCase();
        const row = document.createElement("div");
        row.className = isOwn ? "msg-row own" : "msg-row";

        const avatar = document.createElement("div");
        avatar.className = "avatar sm";
        avatar.style.backgroundColor = msg.avatarColor || "#6366f1";
        avatar.textContent = getInitials(msg.sender);

        const wrap = document.createElement("div");
        wrap.className = "msg-bubble-wrap";

        const meta = document.createElement("div");
        meta.className = "msg-meta";
        const sender = document.createElement("span");
        sender.className = "msg-sender";
        sender.textContent = isOwn ? "You" : msg.sender;
        const time = document.createElement("span");
        time.textContent = formatTime(msg.timestamp);
        meta.append(sender, time);

        const bubble = document.createElement("div");
        bubble.className = "msg-bubble";
        bubble.innerHTML = formatMessageContent(msg.content);

        wrap.append(meta, bubble);
        row.append(avatar, wrap);
        el.messageList.appendChild(row);
        scrollToBottom();
    }

    function renderHistory(messages) {
        el.messageList.innerHTML = "";
        messages.forEach(appendMessage);
        scrollToBottom();
    }

    function scrollToBottom() {
        el.messageList.scrollTop = el.messageList.scrollHeight;
    }

    function renderTyping() {
        const names = Array.from(state.typingUsers.keys());
        if (names.length === 0) {
            el.typingIndicator.textContent = "";
        } else if (names.length === 1) {
            el.typingIndicator.textContent = `${names[0]} is typing...`;
        } else {
            el.typingIndicator.textContent = `${names.join(", ")} are typing...`;
        }
    }

    async function switchToRoom(roomName) {
        el.leftSidebar.classList.remove("open");
        state.typingUsers.clear();
        renderTyping();

        if (state.activeMode === "room" && state.activeRoom.toLowerCase() === roomName.toLowerCase()) {
            return;
        }

        state.activeMode = "room";
        state.activeDmUser = null;
        if (state.activeRoom.toLowerCase() !== roomName.toLowerCase()) {
            await state.connection.invoke("SwitchRoom", roomName);
        } else {
            await state.connection.invoke("SwitchRoom", roomName);
            updateChatHeader();
            renderRooms();
            renderDmList();
        }
    }

    async function openDirectMessage(username) {
        el.leftSidebar.classList.remove("open");
        el.rightSidebar.classList.remove("open");

        state.activeMode = "dm";
        state.activeDmUser = username;
        state.dmThreads.add(username);
        state.unreadCounts.delete(username.toLowerCase());
        state.typingUsers.clear();
        renderTyping();
        updateChatHeader();
        renderRooms();
        renderDmList();

        await state.connection.invoke("GetPrivateHistory", username);
        el.messageInput.focus();
    }

    function initConnection() {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl("/chathub")
            .withAutomaticReconnect([0, 2000, 5000, 10000])
            .build();

        connection.on("Joined", payload => {
            state.username = payload.username;
            state.avatarColor = payload.avatarColor;
            state.activeRoom = payload.room;
            state.activeMode = "room";
            state.rooms = payload.rooms || [];
            state.users = payload.users || [];

            el.myUsername.textContent = state.username;
            el.myAvatar.style.backgroundColor = state.avatarColor;
            el.myAvatar.textContent = getInitials(state.username);

            el.joinScreen.classList.add("hidden");
            el.appShell.classList.remove("hidden");

            setConnectionStatus("connected");
            updateChatHeader();
            renderRooms();
            renderDmList();
            renderUsers();
            renderHistory(payload.history || []);
            el.messageInput.focus();
        });

        connection.on("RoomSwitched", payload => {
            state.activeMode = "room";
            state.activeRoom = payload.room;
            state.activeDmUser = null;
            updateChatHeader();
            renderRooms();
            renderDmList();
            renderHistory(payload.history || []);
            el.messageInput.focus();
        });

        connection.on("RoomsUpdated", rooms => {
            state.rooms = rooms || [];
            renderRooms();
            updateChatHeader();
        });

        connection.on("UsersUpdated", users => {
            state.users = users || [];
            renderUsers();
        });

        connection.on("ReceiveMessage", msg => {
            if (state.activeMode === "room" && msg.room.toLowerCase() === state.activeRoom.toLowerCase()) {
                appendMessage(msg);
            }
        });

        connection.on("ReceivePrivateMessage", msg => {
            const peer = msg.sender.toLowerCase() === state.username.toLowerCase()
                ? msg.recipient
                : msg.sender;

            state.dmThreads.add(peer);

            if (state.activeMode === "dm" && state.activeDmUser?.toLowerCase() === peer.toLowerCase()) {
                appendMessage(msg);
            } else if (msg.sender.toLowerCase() !== state.username.toLowerCase()) {
                const key = peer.toLowerCase();
                state.unreadCounts.set(key, (state.unreadCounts.get(key) || 0) + 1);
                showToast(`New DM from ${msg.sender}`);
            }
            renderDmList();
        });

        connection.on("PrivateHistory", payload => {
            if (state.activeMode === "dm" && state.activeDmUser?.toLowerCase() === payload.withUser.toLowerCase()) {
                renderHistory(payload.messages || []);
            }
        });

        connection.on("UserTyping", (username, isTyping, isDm) => {
            if (isDm && (state.activeMode !== "dm" || state.activeDmUser?.toLowerCase() !== username.toLowerCase())) {
                return;
            }
            if (!isDm && state.activeMode !== "room") {
                return;
            }

            if (isTyping) {
                state.typingUsers.set(username, true);
            } else {
                state.typingUsers.delete(username);
            }
            renderTyping();
        });

        connection.on("RoomError", error => {
            el.createRoomError.textContent = error;
        });

        connection.on("PrivateError", error => {
            showToast(error);
        });

        connection.onreconnecting(() => setConnectionStatus("connecting"));
        connection.onreconnected(async () => {
            setConnectionStatus("connected");
            showToast("Reconnected to PulseChat");
        });
        connection.onclose(() => setConnectionStatus("disconnected"));

        return connection;
    }

    // Event bindings
    el.joinForm.addEventListener("submit", async e => {
        e.preventDefault();
        const username = el.usernameInput.value.trim();
        const room = el.initialRoomSelect.value;

        if (!username) {
            el.joinError.textContent = "Please enter a display name.";
            return;
        }

        el.joinError.textContent = "";
        el.joinButton.disabled = true;

        try {
            if (!state.connection) {
                state.connection = initConnection();
            }
            if (state.connection.state === signalR.HubConnectionState.Disconnected) {
                await state.connection.start();
            }
            await state.connection.invoke("JoinChat", username, room);
        } catch (err) {
            console.error(err);
            el.joinError.textContent = "Could not connect to server. Please try again.";
            el.joinButton.disabled = false;
        }
    });

    el.messageForm.addEventListener("submit", async e => {
        e.preventDefault();
        const content = el.messageInput.value.trim();
        if (!content || !state.connection) return;

        el.messageInput.value = "";
        el.emojiPicker.classList.add("hidden");
        emitTyping(false);

        try {
            if (state.activeMode === "dm" && state.activeDmUser) {
                await state.connection.invoke("SendPrivateMessage", state.activeDmUser, content);
            } else {
                await state.connection.invoke("SendMessage", content);
            }
        } catch (err) {
            console.error(err);
            showToast("Failed to send message.");
        }
    });

    function emitTyping(typing) {
        if (!state.connection || state.connection.state !== signalR.HubConnectionState.Connected) return;
        if (state.isTyping === typing) return;
        state.isTyping = typing;
        const recipient = state.activeMode === "dm" ? state.activeDmUser : null;
        state.connection.invoke("SetTyping", typing, recipient).catch(() => {});
    }

    el.messageInput.addEventListener("input", () => {
        emitTyping(true);
        clearTimeout(state.typingTimeout);
        state.typingTimeout = setTimeout(() => emitTyping(false), 1800);
    });

    // Emoji picker
    EMOJIS.forEach(emoji => {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "emoji-btn";
        btn.textContent = emoji;
        btn.addEventListener("click", () => {
            el.messageInput.value += emoji;
            el.messageInput.focus();
            el.emojiPicker.classList.add("hidden");
        });
        el.emojiPicker.appendChild(btn);
    });

    el.emojiBtn.addEventListener("click", () => {
        el.emojiPicker.classList.toggle("hidden");
    });

    document.addEventListener("click", e => {
        if (!el.emojiPicker.contains(e.target) && e.target !== el.emojiBtn) {
            el.emojiPicker.classList.add("hidden");
        }
    });

    // Create Room Modal
    function openModal() {
        el.createRoomError.textContent = "";
        el.newRoomName.value = "";
        el.newRoomDesc.value = "";
        el.createRoomModal.classList.remove("hidden");
        el.newRoomName.focus();
    }

    function closeModal() {
        el.createRoomModal.classList.add("hidden");
    }

    el.openCreateRoomBtn.addEventListener("click", openModal);
    el.closeCreateRoomBtn.addEventListener("click", closeModal);
    el.cancelCreateRoomBtn.addEventListener("click", closeModal);

    el.createRoomForm.addEventListener("submit", async e => {
        e.preventDefault();
        const name = el.newRoomName.value.trim();
        const desc = el.newRoomDesc.value.trim();
        if (!name) return;

        el.createRoomError.textContent = "";
        try {
            await state.connection.invoke("CreateRoom", name, desc);
            closeModal();
        } catch (err) {
            console.error(err);
            el.createRoomError.textContent = "Unable to create room.";
        }
    });

    // Mobile drawers
    el.mobileMenuBtn.addEventListener("click", () => {
        el.rightSidebar.classList.remove("open");
        el.leftSidebar.classList.toggle("open");
    });

    el.mobileUsersBtn.addEventListener("click", () => {
        el.leftSidebar.classList.remove("open");
        el.rightSidebar.classList.toggle("open");
    });
})();
