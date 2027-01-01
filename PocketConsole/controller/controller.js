const SEAT_COLORS = ["#ff4d4d", "#ffa233", "#ffd633", "#5ad469"];
const pressed = {};

function showScreen(id, data) {
  const target = document.querySelector('[data-screen="' + id + '"]');
  if (!target) return;
  for (const section of document.querySelectorAll("[data-screen]")) section.hidden = section !== target;
  if (data) {
    if (data.mode) document.getElementById("mode").textContent = data.mode;
    document.getElementById("score").textContent = Number(data.points || 0) + " POINTS";
    document.getElementById("revive-label").textContent = data.canRevive
      ? "USE " + Number(data.reviveCost || 50) + " COINS" : "WATCH AD";
  }
}

function send(control, active) {
  pressed[control] = active;
  parent.postMessage({ type: "gamehub:pocket:input", input: { control, pressed: active, buttons: { ...pressed } } }, "*");
}

for (const button of document.querySelectorAll("[data-control]")) {
  const control = button.dataset.control;
  const down = event => {
    event.preventDefault();
    button.classList.add("active");
    try { button.setPointerCapture(event.pointerId); } catch {}
    if (navigator.vibrate) navigator.vibrate(8);
    send(control, true);
  };
  const up = event => {
    event.preventDefault();
    button.classList.remove("active");
    try { button.releasePointerCapture(event.pointerId); } catch {}
    if (pressed[control]) send(control, false);
  };
  button.addEventListener("pointerdown", down);
  button.addEventListener("pointerup", up);
  button.addEventListener("pointercancel", up);
  button.addEventListener("lostpointercapture", () => { button.classList.remove("active"); if (pressed[control]) send(control, false); });
}

window.addEventListener("message", event => {
  const data = event.data;
  if (!data || typeof data !== "object") return;
  if (data.type === "gamehub:pocket:state") { showScreen(data.screen, data.data); return; }
  if (data.type !== "gamehub:pocket:init") return;
  if (data.game && data.game.title) document.getElementById("game-title").textContent = data.game.title;
  if (data.playerSlot) {
    const slot = Math.max(1, Number(data.playerSlot));
    document.getElementById("badge").textContent = "P" + slot;
    document.documentElement.style.setProperty("--seat-color", SEAT_COLORS[(slot - 1) % SEAT_COLORS.length]);
  }
});

document.querySelector("[data-back]").addEventListener("click", () => parent.postMessage({ type: "gamehub:pocket:back" }, "*"));
