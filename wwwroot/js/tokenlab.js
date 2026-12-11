
console.log("Token Lab JavaScript loaded!");

const tokenInput = document.getElementById("tokenInput");
const characterCount = document.getElementById("characterCount");
const wordCount = document.getElementById("wordCount");
const tokenCount = document.getElementById("tokenCount");
const tokenError = document.getElementById("tokenError");

const contextBudget = document.getElementById("contextBudget");
const contextProgress = document.getElementById("contextProgress");
const contextPercentage = document.getElementById("contextPercentage");

const usedTokens = document.getElementById("usedTokens");
const remainingTokens = document.getElementById("remainingTokens");
const budgetTokens = document.getElementById("budgetTokens");
const contextMessage = document.getElementById("contextMessage");

let latestTokenCount = null;

const countButton = document.querySelector(
    'button[onclick="countTokens()"]'
);

// Get ASP.NET Core antiforgery token
function getTokenLabAntiForgeryToken() {
    return document.querySelector(
        'input[name="__RequestVerificationToken"]'
    )?.value;
}

// Update character and word counts while typing
function updateTextMetrics() {
    const text = tokenInput.value;

    characterCount.textContent = text.length;

    const words = text.trim()
        ? text.trim().split(/\s+/).length
        : 0;

    wordCount.textContent = words;
}

tokenInput.addEventListener("input", () => {
    latestTokenCount = null;
    updateContextWindow();
    updateTextMetrics();

    // Token count becomes stale when the text changes
    tokenCount.textContent = "-";
    tokenError.textContent = "";
});

// Call Gemini CountTokens API
async function countTokens() {
    const text = tokenInput.value.trim();

    tokenError.textContent = "";

    if (!text) {
        tokenError.textContent = "Please enter some text.";
        tokenInput.focus();
        return;
    }

    try {
        countButton.disabled = true;
        countButton.textContent = "Counting...";

        const response = await fetch("/Chat/CountTokens", {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken":
                    getTokenLabAntiForgeryToken() || ""
            },
            body: JSON.stringify({ text: text })
        });

        const responseText = await response.text();

        let data;

        try {
            data = responseText ? JSON.parse(responseText) : {};
        } catch {
            throw new Error("Server returned an invalid response.");
        }

        if (!response.ok) {
            throw new Error(
                data.error || `Request failed: ${response.status}`
            );
        }

        characterCount.textContent = data.textLength;
        wordCount.textContent = data.wordCount;
        tokenCount.textContent = data.tokenCount.toLocaleString("en-IN");
        latestTokenCount = data.tokenCount;

        updateContextWindow();

        console.log("Token analysis:", data);

    } catch (error) {
        console.error("Token counting failed:", error);
        tokenError.textContent = error.message;

    } finally {
        countButton.disabled = false;
        countButton.textContent = "Count Tokens";
    }
}

function updateContextWindow() {

    const budget = Number(contextBudget.value);

    if (!Number.isFinite(budget) || budget <= 0) {
        contextMessage.textContent =
            "Please enter a valid token budget.";
        return;
    }

    const used = latestTokenCount ?? 0;

    const remaining = Math.max(0, budget - used);

    const percentage = (used / budget) * 100;

    const displayPercentage = percentage.toFixed(1);

    usedTokens.textContent =
        used.toLocaleString("en-IN");

    remainingTokens.textContent =
        remaining.toLocaleString("en-IN");

    budgetTokens.textContent =
        budget.toLocaleString("en-IN");

    contextPercentage.textContent =
        displayPercentage + "%";

    contextProgress.style.width =
        Math.min(percentage, 100) + "%";

    contextProgress.textContent =
        displayPercentage + "%";

    if (percentage >= 100) {

        contextProgress.className =
            "progress-bar bg-danger";

        contextMessage.textContent =
            "Budget exceeded! Your prompt is larger than the configured budget.";

    } else if (percentage >= 80) {

        contextProgress.className =
            "progress-bar bg-warning";

        contextMessage.textContent =
            "Warning: You are approaching your configured token budget.";

    } else {

        contextProgress.className =
            "progress-bar bg-success";

        contextMessage.textContent =
            "Your current prompt is within the configured token budget.";
    }
}

// Initial metrics
updateTextMetrics();
contextBudget.addEventListener("input", updateContextWindow);

updateContextWindow();
