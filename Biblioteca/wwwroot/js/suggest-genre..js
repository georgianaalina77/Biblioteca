document.getElementById("suggest").addEventListener("click", async () => {
    const description = document.getElementById("Description").value;
    const r = await fetch("/Books/SuggestGenre", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ description: description })
    });
    if (!r.ok) {
        document.getElementById("suggestion").textContent = "Scrieți o descriere.";
        return;
    }
    const d = await r.json();
    document.getElementById("suggestion").textContent =
        d.genre + " (" + Math.round(d.confidence * 100) + "% încredere)";
});