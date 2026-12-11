
console.log("Mini AI Assistant JavaScript loaded successfully!");

const messagesElement = document.getElementById("messages");
const inputElement = document.getElementById("messageInput");
const sendButton = document.getElementById("sendButton");
const welcomeScreen = document.getElementById("welcomeScreen");
const typingIndicator = document.getElementById("typingIndicator");
const chatList = document.getElementById("chatList");

let chats = [];
let activeChatId = null;

// Get the ASP.NET Core antiforgery token.
function getToken() {
    const element = document.querySelector(
        'input[name="__RequestVerificationToken"]'
    );

    return element ? element.value : "";
}

// Common JSON response handler.
async function readResponse(response) {
    const text = await response.text();

    let data = {};

    try {
        data = text ? JSON.parse(text) : {};
    } catch {
        throw new Error(
            `Invalid server response. HTTP ${response.status}: ${text}`
        );
    }

    if (!response.ok) {
        throw new Error(
            data.reply ||
            data.message ||
            data.error ||
            `HTTP ${response.status}`
        );
    }

    return data;
}

// Find the currently active conversation.
function getActiveChat() {
    return chats.find(
        chat => Number(chat.id) === Number(activeChatId)
    );
}

// Load conversations from SQLite.
async function loadChats() {
    try {
        const response = await fetch("/Chat/List");
        const data = await readResponse(response);

        chats = data.map(chat => ({
            id: chat.id,
            title: chat.title,
            messages: []
        }));

        renderChatList();

        // Automatically reopen the latest conversation.
        if (chats.length > 0) {
            await openChat(chats[0].id);
        } else {
            activeChatId = null;
            renderMessages();
        }

        console.log("Loaded conversations:", chats.length);

    } catch (error) {
        console.error("Could not load conversations:", error);
    }
}

// Create a new conversation in SQLite.
async function createChat() {
    const response = await fetch("/Chat/Create", {
        method: "POST",
        headers: {
            "RequestVerificationToken": getToken()
        }
    });

    const data = await readResponse(response);

    const chat = {
        id: data.id,
        title: data.title,
        messages: []
    };

    chats.unshift(chat);
    activeChatId = data.id;

    renderChatList();
    renderMessages();

    console.log("Created SQLite chat:", activeChatId);

    inputElement.focus();

    return chat;
}

// Called by the New Chat button.
async function newChat() {
    if (sendButton.disabled) {
        return;
    }

    try {
        await createChat();
    } catch (error) {
        console.error("New chat error:", error);
        alert("Could not create a new chat: " + error.message);
    }
}

// Open an existing conversation from SQLite.
async function openChat(chatId) {
    try {
        const response = await fetch(`/Chat/${chatId}`);
        const data = await readResponse(response);

        let chat = chats.find(
            item => Number(item.id) === Number(chatId)
        );

        if (!chat) {
            chat = {
                id: data.id,
                title: data.title,
                messages: []
            };

            chats.unshift(chat);
        }

        chat.title = data.title;

        chat.messages = (data.messages || []).map(message => ({
            role: message.role,
            text: message.text,

            // Restore token usage from the database
            usage: message.totalTokens != null ? {
                promptTokens: message.promptTokens,
                outputTokens: message.outputTokens,
                thoughtsTokens: message.thoughtsTokens,
                totalTokens: message.totalTokens
            } : null,

            sources: message.sources ?? []
        }));

        activeChatId = data.id;

        renderChatList();
        renderMessages();

        console.log("Opened conversation:", activeChatId);

        inputElement.focus();

    } catch (error) {
        console.error("Could not open conversation:", error);
        alert("Could not load conversation: " + error.message);
    }
}

// Display conversation list in the sidebar.

function renderChatList() {
    chatList.replaceChildren();

    if (chats.length === 0) {
        const empty = document.createElement("div");
        empty.className = "empty-history";
        empty.textContent = "No previous chats";
        chatList.appendChild(empty);
        return;
    }

    chats.forEach(chat => {
        const row = document.createElement("div");
        row.className = "chat-history-row";

        const titleButton = document.createElement("button");
        titleButton.className = "chat-history-item";
        titleButton.textContent = chat.title || "New chat";
        titleButton.title = chat.title || "New chat";

        if (Number(chat.id) === Number(activeChatId)) {
            titleButton.style.background = "#eaeaec";
        }

        titleButton.addEventListener("click", () => {
            openChat(chat.id);
        });

        // Rename button
        const renameButton = document.createElement("button");
        renameButton.className = "chat-action-button";
        renameButton.textContent = "✎";
        renameButton.title = "Rename conversation";

        renameButton.addEventListener("click", event => {
            event.stopPropagation();
            renameChat(chat.id);
        });

        // Delete button
        const deleteButton = document.createElement("button");
        deleteButton.className = "chat-action-button delete";
        deleteButton.textContent = "×";
        deleteButton.title = "Delete conversation";

        deleteButton.addEventListener("click", event => {
            event.stopPropagation();
            deleteChat(chat.id);
        });

        row.appendChild(titleButton);
        row.appendChild(renameButton);
        row.appendChild(deleteButton);

        chatList.appendChild(row);
    });
}

// Rename a conversation.
async function renameChat(chatId) {
    const chat = chats.find(
        item => Number(item.id) === Number(chatId)
    );

    if (!chat) return;

    const newTitle = prompt(
        "Enter conversation name:",
        chat.title
    );

    if (newTitle === null) return;

    if (!newTitle.trim()) {
        alert("Conversation name cannot be empty.");
        return;
    }

    try {
        const response = await fetch(`/Chat/${chatId}/Rename`, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": getToken()
            },
            body: JSON.stringify({
                title: newTitle.trim()
            })
        });

        const data = await readResponse(response);

        chat.title = data.title;

        renderChatList();

        console.log("Conversation renamed:", data.title);

    } catch (error) {
        console.error("Rename error:", error);
        alert("Could not rename conversation: " + error.message);
    }
}

// Delete a conversation.
async function deleteChat(chatId) {
    const chat = chats.find(
        item => Number(item.id) === Number(chatId)
    );

    if (!chat) return;

    const confirmed = confirm(
        `Delete "${chat.title}"?\n\nThis will permanently delete the conversation and its messages.`
    );

    if (!confirmed) return;

    try {
        const response = await fetch(`/Chat/${chatId}/Delete`, {
            method: "POST",
            headers: {
                "RequestVerificationToken": getToken()
            }
        });

        await readResponse(response);

        chats = chats.filter(
            item => Number(item.id) !== Number(chatId)
        );

        if (Number(activeChatId) === Number(chatId)) {
            activeChatId = null;

            if (chats.length > 0) {
                await openChat(chats[0].id);
            } else {
                renderChatList();
                renderMessages();
            }
        } else {
            renderChatList();
        }

        console.log("Conversation deleted:", chatId);

    } catch (error) {
        console.error("Delete error:", error);
        alert("Could not delete conversation: " + error.message);
    }
}

// Display messages in the chat window.
function renderMessages() {
    messagesElement.replaceChildren();

    const chat = getActiveChat();
    const hasMessages = chat && chat.messages.length > 0;

    welcomeScreen.classList.toggle("hidden", !!hasMessages);

    if (!chat) {
        return;
    }

    chat.messages.forEach(message => {
        const row = document.createElement("div");
        row.className = `message ${message.role}`;

        if (message.role === "assistant") {
            const avatar = document.createElement("div");
            avatar.className = "message-avatar";
            avatar.textContent = "✦";
            row.appendChild(avatar);
        }

        const content = document.createElement("div");
        content.className = "message-content";
        content.textContent = message.text;

        row.appendChild(content);

        // Display token usage below assistant messages
        if (message.role === "assistant" && message.usage) {
            const usage = message.usage;

            const usageElement = document.createElement("div");
            usageElement.className = "token-usage";

            const formatTokens = value =>
                Number(value ?? 0).toLocaleString("en-IN");

            usageElement.textContent =
                `Input: ${formatTokens(usage.promptTokens)} | ` +
                `Output: ${formatTokens(usage.outputTokens)} | ` +
                `Thinking: ${formatTokens(usage.thoughtsTokens)} | ` +
                `Total: ${formatTokens(usage.totalTokens)}`;

            row.appendChild(usageElement);
        }

        if (message.role === "assistant" &&
            message.sources?.length > 0) {

            const sourcesElement = document.createElement("div");
            sourcesElement.className = "message-sources";

            const heading = document.createElement("div");
            heading.className = "sources-heading";
            heading.textContent = "📚 Sources";

            sourcesElement.appendChild(heading);

            message.sources.forEach(source => {
                const sourceItem = document.createElement("div");

                sourceItem.className = "source-item";

                sourceItem.textContent =
                    `${source.fileName} · Chunk ${source.chunkIndex + 1}`;

                sourcesElement.appendChild(sourceItem);
            });

            row.appendChild(sourcesElement);
        }

        messagesElement.appendChild(row);
    });

    const container = document.querySelector(".chat-container");

    if (container) {
        container.scrollTop = container.scrollHeight;
    }
}

// Add a message to a particular local conversation.
function addMessage(chatId, role, text, usage= null, sources = []) {
    const chat = chats.find(
        item => Number(item.id) === Number(chatId)
    );

    if (!chat) {
        return;
    }

    chat.messages.push({ role, text , usage, sources});

    // Update local title immediately.
    if (chat.messages.length === 1 && role === "user") {
        chat.title = text.length > 45
            ? text.substring(0, 45) + "..."
            : text;
    }

    renderChatList();

    if (Number(activeChatId) === Number(chatId)) {
        renderMessages();
    }
}

// Send a message to Gemini through the backend.
async function sendMessage() {
    console.log("Active Chat ID before sending:", activeChatId);
    console.log("Existing chats:", chats);

    const message = inputElement.value.trim();

    if (!message || sendButton.disabled) {
        return;
    }

    sendButton.disabled = true;

    try {
        // Create a database conversation if none is active.
        if (!activeChatId) {
            await createChat();

            console.log("New chat created. Active ID:", activeChatId);
        }

        const chatId = activeChatId;

        // Display the user's message immediately.
        addMessage(chatId, "user", message);

        inputElement.value = "";
        inputElement.style.height = "auto";

        typingIndicator.classList.remove("hidden");

        console.log("Sending message to chat:", chatId);

        const response = await fetch(`/Chat/${chatId}/Send`, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": getToken()
            },
            body: JSON.stringify({
                message: message
            })
        });

        const data = await readResponse(response);

        // Add Gemini's response exactly once.
        addMessage(chatId, "assistant", data.reply || "No response received.", data.usage, data.sources);

        // Use the title returned by the database.
        const chat = chats.find(
            item => Number(item.id) === Number(chatId)
        );

        if (chat) {
            // Preserve the title generated from the first user message.
            if (data.title && data.title !== "New chat") {
                chat.title = data.title;
            }

            renderChatList();
        }

        console.log("Gemini response saved successfully.");

    } catch (error) {
        console.error("Chat error:", error);

        alert("Sorry, something went wrong: " + error.message);

    } finally {
        typingIndicator.classList.add("hidden");
        sendButton.disabled = false;
        inputElement.focus();
    }
}

// Suggestion cards.
function useSuggestion(text) {
    inputElement.value = text;
    sendMessage();
}

// Mobile sidebar.
function toggleSidebar() {
    document.getElementById("sidebar").classList.toggle("open");
}

// Enter sends; Shift + Enter creates a new line.
inputElement.addEventListener("keydown", event => {
    if (event.key === "Enter" && !event.shiftKey) {
        event.preventDefault();
        sendMessage();
    }
});

// Automatically grow the input.
inputElement.addEventListener("input", () => {
    inputElement.style.height = "auto";

    inputElement.style.height =
        Math.min(inputElement.scrollHeight, 150) + "px";
});

// Initialize the application from SQLite.
// Do NOT automatically create a new database conversation here.
loadChats();
