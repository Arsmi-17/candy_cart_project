// Candy Karts phone pad (Pocket Console controller).
// Messages in:  gamehub:pocket:init {playerSlot, game}, gamehub:pocket:state {screen, data}
// Messages out: gamehub:pocket:input {input:{control, pressed, buttons}}, gamehub:pocket:back
// Screen ids and control ids come from ../pocket.controller.json (Unity: PocketScreens.cs).
// Screens and controls share some names (e.g. "left"), so they live in separate maps.

// Same colours as PartyRules.cs SeatColors and Tools/pocket/render_heroes.py. Keep them equal.
const SEAT_COLORS = ["#FF4D4D", "#FFA233", "#FFD633", "#5AD469"];
const SEAT_WORDS = ["RED", "ORANGE", "YELLOW", "GREEN"];
const KARTS = {
  body_tub: { file: "tub", name: "CANDY CLASSIC" },
  body_scooter: { file: "scooter", name: "SKY SCOOTER" },
  body_buggy: { file: "buggy", name: "BERRY BUGGY" },
  body_pod: { file: "pod", name: "MOCHI POD" },
  body_luxe: { file: "luxe", name: "LICORICE LUXE" },
};
const KART_ORDER = Object.keys(KARTS);
const FREE_IN_PARTY = ["body_tub", "body_scooter", "body_buggy"];
const HOST_ONLY = ["start", "pause", "resume", "home", "again"];
const SOLO_SCREENS = ["playing", "paused", "wait", "revive", "over"];
const LEAVE_FALLBACK_MS = 1500;
// Pocket Console keeps a phone's seat when it goes back to the menu; its button reopens the controls.
const COME_BACK = 'Tap "Open Candy Karts controls" to come back.';

const pressed = {};
const held = new Map(); // pointerId -> {button, control}
let playerSlot = 1;
let screen = "lobby";
let data = {};
let leaving = false;
let backPosted = false;
let leaveTimer = 0;
const rendered = {};

// ---------- small helpers ----------

const esc = value => String(value == null ? "" : value).replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const num = value => Number(value || 0).toLocaleString("en-US");
const seatColor = slot => SEAT_COLORS[(Math.max(1, slot) - 1) % SEAT_COLORS.length];
const seatWord = slot => SEAT_WORDS[(Math.max(1, slot) - 1) % SEAT_WORDS.length];
const kartOf = id => KARTS[id] || KARTS.body_tub;
// The published controller is one HTML file: its build puts each picture in window.POCKET_ASSETS as a data URL.
const asset = path => (window.POCKET_ASSETS && window.POCKET_ASSETS[path]) || path;
const kartImg = (id, slot) => asset("img/" + kartOf(id).file + "_p" + Math.max(1, Math.min(4, slot)) + ".png");
const dizzyImg = slot => asset("img/dizzy_p" + Math.max(1, Math.min(4, slot)) + ".png");
const players = () => Array.isArray(data.players) ? data.players : [];
const isHost = () => typeof data.host === "boolean" ? data.host : playerSlot === 1;
const mySlot = () => Number(data.slot) || playerSlot;
// The seat that runs the show: the first one that is here (seat 1 from an older game).
const hostSlot = () => Number(data.hostSlot) || 1;
const ordinal = n => n + (n % 100 >= 11 && n % 100 <= 13 ? "TH" : ["TH", "ST", "ND", "RD"][n % 10] || "TH");
const isDefaultName = (name, slot) => !name || String(name).trim().toUpperCase() === "P" + slot;
const nameOf = (slot, fallback) => {
  const p = players().find(x => Number(x.slot) === slot);
  return p && p.name ? p.name : fallback || "P" + slot;
};
// What the seat pill says: the player's own name, or the seat colour while they have none.
const label = () => isDefaultName(data.name, mySlot()) ? seatWord(mySlot()) : data.name;
// The kart a seat drives: from the players list or the ranks; the Candy Classic if neither says.
const kartFor = slot => {
  if (slot === mySlot() && KARTS[data.kart]) return data.kart;
  const entries = players().concat(Array.isArray(data.ranks) ? data.ranks : []);
  const entry = entries.find(e => Number(e.slot) === slot && KARTS[e.kart]);
  return entry ? entry.kart : "body_tub";
};
// A name that shortens with "…" while its suffix (" · YOU", " · HOST") stays visible.
const named = (name, suffix) => `<span style="display:flex;min-width:0"><span class="seat-name">${esc(name)}</span>${suffix ? `<span style="flex:none;white-space:pre">${suffix}</span>` : ""}</span>`;
const listNames = names => names.length <= 1 ? names.join("") : names.slice(0, -1).join(", ") + " and " + names[names.length - 1];

const ICON = {
  coin: s => `<svg width="${s}" height="${s}" viewBox="0 0 30 30" aria-hidden="true"><circle cx="15" cy="15" r="12" fill="#FFD43B" stroke="#2C2641" stroke-width="3"/><circle cx="15" cy="15" r="6" fill="none" stroke="#2C2641" stroke-width="2.5"/></svg>`,
  xp: s => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 2l2.9 6.2 6.6.8-4.9 4.6 1.3 6.6L12 17l-5.9 3.2 1.3-6.6L2.5 9l6.6-.8z" fill="#A592FF" stroke="#fff" stroke-width="2" stroke-linejoin="round"/></svg>`,
  check: (s, w) => `<svg width="${s}" height="${s}" viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8.5l3.2 3L13 4.5" fill="none" stroke="#2C2641" stroke-width="${w || 3}" stroke-linecap="round" stroke-linejoin="round"/></svg>`,
  lock: s => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" aria-hidden="true"><rect x="4" y="10" width="16" height="12" rx="3" fill="#2C2641"/><path d="M8 10V7a4 4 0 0 1 8 0v3" fill="none" stroke="#2C2641" stroke-width="3"/><circle cx="12" cy="16" r="2" fill="#FFF8E1"/></svg>`,
  x: () => `<svg width="18" height="18" viewBox="0 0 18 18" aria-hidden="true"><path d="M4 4l10 10M14 4L4 14" stroke="#2C2641" stroke-width="3" stroke-linecap="round"/></svg>`,
  prev: s => `<svg width="${s}" height="${s}" viewBox="0 0 44 44" aria-hidden="true"><path d="M28 8L14 22l14 14" fill="none" stroke="#2C2641" stroke-width="7" stroke-linecap="round" stroke-linejoin="round"/></svg>`,
  next: s => `<svg width="${s}" height="${s}" viewBox="0 0 44 44" aria-hidden="true"><path d="M16 8l14 14-14 14" fill="none" stroke="#2C2641" stroke-width="7" stroke-linecap="round" stroke-linejoin="round"/></svg>`,
  pause: () => `<svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true"><rect x="3" y="2" width="3.6" height="12" rx="1.5" fill="#2C2641"/><rect x="9.4" y="2" width="3.6" height="12" rx="1.5" fill="#2C2641"/></svg>`,
  crown: () => `<svg width="68" height="68" viewBox="0 0 100 86" aria-hidden="true"><path d="M14 34l20 14 16-30 16 30 20-14-8 42H22z" fill="#2C2641" opacity=".25" transform="translate(3 6)"/><path d="M14 34l20 14 16-30 16 30 20-14-8 42H22z" fill="#fff" stroke="#fff" stroke-width="14" stroke-linejoin="round"/><path d="M14 34l20 14 16-30 16 30 20-14-8 42H22z" fill="#FFD43B" stroke="#2C2641" stroke-width="4" stroke-linejoin="round"/><path d="M25 66h50v8H25z" fill="#F5A623"/><path d="M22 40l10 7" stroke="#FFF3A0" stroke-width="4" stroke-linecap="round"/><circle cx="50" cy="16" r="7" fill="#FF4D8D" stroke="#2C2641" stroke-width="3.5"/><circle cx="14" cy="32" r="6" fill="#43D9AD" stroke="#2C2641" stroke-width="3.5"/><circle cx="86" cy="32" r="6" fill="#2EC5FF" stroke="#2C2641" stroke-width="3.5"/><circle cx="50" cy="58" r="6" fill="#FF4D8D" stroke="#2C2641" stroke-width="3"/><circle cx="48" cy="56" r="1.8" fill="#fff"/></svg>`,
};

// ---------- shared pieces ----------

const head = (slot, size, bg) =>
  `<div class="head" style="width:${size}px;height:${size}px;background:${bg || seatColor(slot)}"><img src="${kartImg(kartFor(slot), slot)}" alt=""></div>`;

// A kart on its tinted disc with a floor shadow.
function stage(o) {
  return `<div class="stage${o.cls ? " " + o.cls : ""}" style="width:${o.w}px;height:${o.h}px">` +
    `<div class="disc" style="width:${o.disc}px;height:${o.disc}px;background:${o.discColor || "var(--seat)"}"></div>` +
    `<div class="floor" style="bottom:${o.floorBottom}px;width:${o.floorW}px"></div>` +
    `<img src="${o.src}" alt="${esc(o.alt || "")}" style="${o.maxH ? `width:auto;max-width:${o.img}px;max-height:${o.maxH}px` : `width:${o.img}px`};${o.imgStyle || ""}">${o.extra || ""}</div>`;
}

function topBar() {
  const slot = mySlot();
  const host = isHost() && !SOLO_SCREENS.includes(screen) ? " · HOST" : "";
  return `<div class="top">` +
    `<div class="pill seat-pill"><span>P${slot}</span>${named(label(), host)}</div>` +
    `<div class="spacer"></div>` +
    `<div class="pill coins" aria-label="Your coins: ${num(data.coins)}">${ICON.coin(22)}${num(data.coins)}</div>` +
    `<button type="button" class="pill close" data-action="leave" aria-label="Leave the game">${ICON.x()}</button>` +
    `</div>`;
}

const rewardPills = (coins, xp) =>
  `<div class="center" style="gap:10px"><div class="pill reward" style="background:#FFD43B">${ICON.coin(22)}+${num(coins)}</div>` +
  `<div class="pill reward" style="background:#E9E3FF">${ICON.xp(22)}+${num(xp)} XP</div></div>`;

// saved (PocketScreens.cs SeatScreen.saved) is false while a reward is held: the save has not
// arrived yet or cannot be read, so the reward is not on the profile yet.
const unsaved = () => data.signedIn && data.saved === false;
const savedLine = () => !data.signedIn
  ? `<span class="sub saved">SIGN IN TO ARSMI TO KEEP YOUR REWARDS</span>`
  : unsaved()
    ? `<span class="sub saved">SAVING…</span>`
    : `<span class="sub saved"><span>${ICON.check(10, 3.5)}</span>SAVED TO YOUR ARSMI PROFILE</span>`;

const titleTag = text => `<div class="center"><div class="pill tag">${esc(text)}</div></div>`;

// ---------- screens (keys are Pocket screen ids) ----------

function lobbyScreen() {
  const slot = mySlot();
  const list = players();
  const count = Math.max(1, list.length);
  const letters = (word, colors, turns) => `<div>${[...word].map((c, i) => `<span style="color:${colors[i]};transform:rotate(${turns[i]}deg)">${c}</span>`).join("")}</div>`;
  const logo = `<div class="logo" role="img" aria-label="Candy Karts">` +
    letters("CANDY", ["#FF4D8D", "#FFD43B", "#43D9AD", "#2EC5FF", "#A592FF"], [-5, 4, -3, 5, -4]) +
    letters("KARTS", ["#43D9AD", "#2EC5FF", "#A592FF", "#FF4D8D", "#FFD43B"], [-3, 5, -4, -5, 4]) + `</div>`;
  let seats = "";
  for (let s = 1; s <= 4; s++) {
    const p = list.find(x => Number(x.slot) === s);
    if (!p && s === slot) { // the phone's own seat before the game lists it
      seats += seatCard(s, data.name || "P" + s, isHost() ? "host" : "joined");
    } else if (p) {
      seats += seatCard(s, p.name, p.state);
    } else {
      seats += `<div class="seat free"><div class="dot-free" style="background:${seatColor(s)}"></div><div class="who"><span style="font-size:17px">P${s}</span><span class="sub" style="font-size:11px">FREE SEAT</span></div></div>`;
    }
  }
  const hostName = nameOf(hostSlot(), "P" + hostSlot());
  const waiting = isHost() ? "" :
    `<div class="center"><div class="pill" style="height:52px;padding:0 20px;background:#FFF8E1;font-size:20px;gap:10px;max-width:100%">` +
    `<span class="dots"><span></span><span style="opacity:.6"></span><span style="opacity:.3"></span></span>` +
    `<span class="seat-name">WAITING FOR ${esc(hostName)} TO START</span></div></div>`;
  const word = seatWord(slot);
  const bottom = isHost()
    ? `<button type="button" class="btn" data-control="start" data-solo-check style="min-height:72px;background:#FFD43B">START</button>`
    : `<div class="card" style="padding:12px 14px;display:flex;align-items:center;gap:10px">` +
      `<span style="width:40px;height:40px;border-radius:50%;background:var(--seat);border:3px solid #fff;flex:none;box-sizing:border-box"></span>` +
      `<span class="sub" style="font-size:14px;line-height:1.35">${word[0] + word.slice(1).toLowerCase()} is yours for this party: your driver wears it on the big screen.</span></div>`;
  return topBar() + `<div class="body">` + logo +
    `<div class="center">${stage({ w: 280, h: 190, disc: 190, floorBottom: 11, floorW: 184, img: 230, src: kartImg(kartFor(slot), slot), alt: "Your driver in the " + kartOf(kartFor(slot)).name, cls: "shrink" })}</div>` +
    waiting +
    `<div class="card" style="padding:12px;display:flex;flex-direction:column;gap:10px">` +
    `<div style="display:flex;justify-content:space-between;align-items:baseline;padding:0 4px"><span style="font-size:20px">PLAYERS</span><span class="sub" style="font-size:13px">${count} of 4 joined</span></div>` +
    `<div class="seats">${seats}</div></div>` +
    `<div class="spacer"></div>` + bottom + `</div>`;
}

function seatCard(slot, name, state) {
  const me = slot === mySlot();
  // "away": the phone stepped out of the controls; it keeps its seat until it comes back.
  const role = state === "away" ? "AWAY" : state === "host" || (!state && slot === hostSlot()) ? "HOST" : "JOINED";
  // The board's "P2 · YOU" fits a seat tile; a longer name moves YOU to the line below.
  const short = isDefaultName(name, slot);
  const title = short && me ? esc(name) + " · YOU" : esc(name);
  const line = !short && me ? "YOU · " + role : role;
  // Names are up to 12 letters: a longer one steps down in size and may take two lines, never "ars…".
  const size = name.length <= 6 ? 17 : name.length <= 9 ? 14 : 12;
  return `<div class="seat${state === "away" ? " away" : ""}">${head(slot, 44)}<div class="who"><span class="seat-title" style="font-size:${size}px">${title}</span><span class="sub" style="font-size:11px">${line}</span></div></div>`;
}

function garageScreen() {
  const slot = mySlot();
  const kart = KARTS[data.kart] ? data.kart : "body_tub";
  const state = data.kartState || (FREE_IN_PARTY.includes(kart) ? "free" : "locked");
  const locked = state === "locked";
  const ready = data.ready === true;
  const shop = Array.isArray(data.shop) ? data.shop : [];
  const shopItem = id => shop.find(x => x.id === id);

  const racers = players().filter(p => p.state === "ready" || p.state === "picking");
  const readyCount = racers.filter(p => p.state === "ready").length;
  const heads = racers.map(p => {
    const ok = p.state === "ready";
    const badge = ok ? `<span class="badge" style="background:#43D9AD">${ICON.check(16)}</span>` : `<span class="badge" style="background:#FFD43B">…</span>`;
    return `<div style="position:relative">${head(Number(p.slot), 42)}${badge}</div>`;
  }).join("");
  const headsRow = racers.length
    ? `<div style="display:flex;align-items:center;justify-content:center;gap:12px">${heads}<span class="sub" style="font-size:14px;margin-left:4px">${readyCount} of ${racers.length} ready</span></div>`
    : "";

  const stamp = ready
    ? `<div class="pill" style="position:absolute;right:16px;top:18px;height:58px;padding:0 20px;background:#43D9AD;font-size:30px;transform:rotate(8deg)">READY!</div>`
    : locked
      ? `<div class="pill" style="position:absolute;top:50%;left:50%;transform:translate(-50%,-50%) rotate(-6deg);height:52px;padding:0 18px;background:#FFF8E1;font-size:22px">${ICON.lock(24)} LOCKED</div>`
      : "";
  const arrows = ready ? "" :
    `<button type="button" class="pill arrow" data-control="kart_prev" aria-label="Previous kart" style="left:10px">${ICON.prev(44)}</button>` +
    `<button type="button" class="pill arrow" data-control="kart_next" aria-label="Next kart" style="right:10px">${ICON.next(44)}</button>`;
  const show = `<div class="card show">` + stage({
    w: 310, h: 250, disc: 250, floorBottom: 15, floorW: 208, img: 260, src: kartImg(kart, slot),
    discColor: locked ? "#E3DDDB" : "var(--seat)", imgStyle: locked ? "filter:grayscale(1);opacity:.4;" : "",
    alt: kartOf(kart).name + (locked ? ", locked" : ""), extra: stamp,
  }) + arrows + `</div>`;

  const status = state === "free"
    ? `<div class="pill" style="height:34px;padding:0 14px;background:#43D9AD;font-size:15px">FREE IN PARTY</div>`
    : state === "owned"
      ? `<div class="pill" style="height:34px;padding:0 14px;background:#A592FF;font-size:15px">${ICON.check(16)} IN YOUR GARAGE</div>`
      : `<div class="pill" style="height:34px;padding:0 14px;background:#E3DDDB;font-size:15px">${ICON.lock(16)} NOT IN YOUR GARAGE</div>`;

  const thumbs = ready ? "" : `<div class="thumbs">` + KART_ORDER.map(id => {
    const item = shopItem(id);
    const owned = id === kart ? state === "owned" : item ? item.state === "owned" : false;
    const free = FREE_IN_PARTY.includes(id);
    const isLocked = id === kart ? locked : !free && !owned;
    const corner = isLocked
      ? `<div class="corner" style="background:#fff;box-shadow:0 2px 0 rgba(44,38,65,.2)">${ICON.lock(14)}</div>`
      : !free && owned ? `<div class="corner" style="background:#A592FF;border:3px solid #fff">${ICON.check(16)}</div>` : "";
    return `<div class="thumb${id === kart ? " on" : ""}${isLocked ? " locked" : ""}" role="img" aria-label="${kartOf(id).name}${isLocked ? ", locked" : ""}"><img src="${kartImg(id, slot)}" alt="">${corner}</div>`;
  }).join("") + `</div>`;

  let note = "";
  if (ready) {
    const waitingFor = players().filter(p => p.state === "picking").map(p => p.name || "P" + p.slot);
    note = waitingFor.length
      ? `Waiting for ${esc(listNames(waitingFor))}. The race starts when everyone is ready.`
      : "Everyone is ready. The race is starting!";
  } else if (locked) {
    const item = shopItem(kart);
    note = item && item.price
      ? `Buy it in the Shop for ${ICON.coin(14)} ${num(item.price)}. You have ${num(data.coins)}.`
      : "Buy it in the Shop to race it.";
  }

  const button = ready
    ? `<button type="button" class="btn2" data-control="unready" style="min-height:64px">CHANGE KART</button>`
    : locked
      ? `<button type="button" class="btn" disabled style="min-height:78px">PICK ANOTHER KART</button>`
      : `<button type="button" class="btn" data-control="ready" style="min-height:78px;background:var(--seat)">READY!</button>`;

  return topBar() + `<div class="body" style="padding-top:12px">` + titleTag("GARAGE") + headsRow + show +
    `<div style="display:flex;flex-direction:column;align-items:center;gap:8px"><div class="halo" style="font-size:30px;line-height:1">${kartOf(kart).name}</div>${status}</div>` +
    thumbs + (note ? `<div class="sub" style="font-size:14px;text-align:center">${note}</div>` : "") +
    `<div class="spacer"></div>` + button + `</div>`;
}

function raceFill() {
  const slot = mySlot();
  const inRound = players().filter(p => p.state === "racing" || p.state === "out");
  const racing = players().filter(p => p.state === "racing");
  const title = isDefaultName(data.name, slot) ? "P" + slot + " · " + seatWord(slot) : data.name;
  const pause = isHost()
    ? `<button type="button" class="pill close" data-control="pause" aria-label="Pause the race">${ICON.pause()}</button>` : "";
  return `<div class="race-top">` + `<div class="head" style="width:58px;height:58px;background:#fff"><img src="${kartImg(kartFor(slot), slot)}" alt=""></div>` +
    `<div style="flex:1;display:flex;flex-direction:column;gap:2px;min-width:0"><span class="seat-name" style="font-size:24px;line-height:1">${esc(title)}</span>` +
    `<span class="sub" style="font-size:13px">${racing.length} of ${Math.max(inRound.length, racing.length)} still racing</span></div>` +
    `<div class="pill gates"><span style="font-size:11px;letter-spacing:1px">GATES</span><span style="font-size:30px">${num(data.gates)}</span></div>` +
    `</div>` +
    `<div style="position:absolute;right:16px;top:92px;z-index:1;display:flex;flex-direction:column;gap:10px">` +
    `<button type="button" class="pill close" data-action="leave" aria-label="Leave the game">${ICON.x()}</button>${pause}</div>` +
    `<div class="col" style="flex:1;display:flex;flex-direction:column;align-items:center;gap:12px;padding:18px 16px 24px;min-height:0;overflow:hidden">` +
    stage({ w: 270, h: 300, disc: 240, floorBottom: 18, floorW: 176, img: 220, src: kartImg(kartFor(slot), slot), alt: "Your driver in the " + kartOf(kartFor(slot)).name, cls: "shrink" }) +
    `<div style="display:flex;align-items:center;gap:8px">${racing.map(p => head(Number(p.slot), 36)).join("")}<span class="sub" style="font-size:13px;margin-left:4px">STILL RACING</span></div>` +
    `<div class="pill" style="height:40px;padding:0 16px;background:#FFF8E1;font-size:16px">EYES UP! READ THE BIG SCREEN</div>` +
    `</div>`;
}

function outScreen() {
  const slot = mySlot();
  const place = Number(data.place) || 0;
  const rewarded = Number(data.rewardCoins) > 0 || Number(data.rewardXp) > 0;
  const racing = players().filter(p => p.state === "racing" && Number(p.slot) !== slot);
  const mates = racing.length
    ? `<div class="card" style="width:100%;padding:12px;display:flex;flex-direction:column;gap:10px"><span style="font-size:17px;padding:0 4px">STILL RACING</span>` +
      `<div style="display:flex;gap:10px;flex-wrap:wrap">${racing.map(p =>
        `<div class="mate">${head(Number(p.slot), 40)}<span class="seat-name" style="font-size:18px">${esc(p.name)}</span><span class="sub" style="font-size:12px;margin-left:auto;flex:none">${num(p.gates)} ${Number(p.gates) === 1 ? "gate" : "gates"}</span></div>`).join("")}</div></div>`
    : "";
  return topBar() + `<div class="body" style="align-items:center;padding:12px 18px 48px">` +
    `<div class="pill tag" style="transform:rotate(-4deg);letter-spacing:0">OOPS!</div>` +
    stage({ w: 270, h: 170, disc: 170, discColor: "#A592FF", floorBottom: 10, floorW: 176, img: 220, src: dizzyImg(slot), alt: "Your dizzy driver", cls: "shrink" }) +
    `<div class="halo3" style="font-size:40px;line-height:1">YOU'RE OUT</div>` +
    `<div class="card" style="width:100%;padding:10px 16px;display:flex;flex-direction:column;gap:8px;align-items:center">` +
    `<div style="width:100%;display:flex;justify-content:space-around;text-align:center">` +
    `<div><div style="font-size:30px">${num(data.gates)}</div><div class="sub" style="font-size:12px">GATES</div></div>` +
    `<div><div style="font-size:30px">${place ? ordinal(place) : "…"}</div><div class="sub" style="font-size:12px">PLACE</div></div></div>` +
    (rewarded ? rewardPills(data.rewardCoins, data.rewardXp) + savedLine() : "") +
    `</div>` + mates +
    `<div class="spacer"></div>` +
    `<button type="button" class="btn" data-control="shop" style="min-height:76px;background:#FFD43B">SHOP</button>` +
    `<div class="sub" style="font-size:13px;text-align:center">Results show here when the race ends.</div></div>`;
}

function shopScreen() {
  const slot = mySlot();
  const shop = Array.isArray(data.shop) && data.shop.length ? data.shop : KART_ORDER.map(id => ({ id, price: 0, state: "owned" }));
  const racing = players().filter(p => p.state === "racing");
  const racingPill = racing.length
    ? `<div class="pill" style="height:40px;padding:0 10px 0 6px;background:#FFF8E1;font-size:13px;gap:4px">${racing.slice(0, 3).map(p => head(Number(p.slot), 30)).join("")}<span style="margin-left:4px">RACING</span></div>` : "";
  const card = (item, wide) => {
    const k = kartOf(item.id);
    let action;
    if (item.state === "owned") {
      action = `<div class="pill" style="height:32px;padding:0 12px;background:#43D9AD;font-size:14px;border-width:3px">${ICON.check(16)} OWNED</div>`;
    } else if (item.state === "locked") { // below the kart's unlock level: nothing to send
      action = `<div class="pill lv" role="img" aria-label="${k.name} unlocks at level ${num(item.level)}">${ICON.lock(14)} LV ${num(item.level)}</div>`;
    } else if (item.state === "buy") {
      action = `<button type="button" class="pill" data-control="buy_${esc(item.id)}" aria-label="Buy ${k.name} for ${num(item.price)} coins" style="height:36px;padding:0 12px;background:#FFD43B;font-size:16px;border-width:3px">${ICON.coin(16)} ${num(item.price)}</button>`;
    } else {
      action = `<div class="pill" style="height:32px;padding:0 12px;background:#E3DDDB;color:#6E6A6E;font-size:14px;border-width:3px">${ICON.coin(14)} ${num(item.price)}</div>` +
        `<span class="sub" style="font-size:12px">You need ${num(Number(item.price) - Number(data.coins || 0))} more</span>`;
    }
    return `<div class="card item${wide ? " wide" : ""}"><img src="${kartImg(item.id, slot)}" alt="${k.name}">` +
      `<div class="info"><span style="font-size:15px">${k.name}</span>${action}</div></div>`;
  };
  const items = shop.filter(x => KARTS[x.id]);
  const cards = items.map((item, i) => card(item, items.length % 2 === 1 && i === items.length - 1)).join("");
  return topBar() + `<div class="body" style="padding:12px 14px 44px">` +
    `<div style="display:flex;align-items:center;gap:10px">` +
    `<button type="button" class="pill" data-control="back" aria-label="Back to your results" style="width:48px;height:48px;padding:0;background:#FF8FBE">${ICON.prev(26)}</button>` +
    `<div class="pill tag" style="letter-spacing:0">SHOP</div><div class="spacer"></div>${racingPill}</div>` +
    `<div style="display:flex;gap:8px"><button type="button" class="pill tab on">KARTS</button>` +
    `<button type="button" class="pill tab" disabled aria-disabled="true">TRAILS</button><button type="button" class="pill tab" disabled aria-disabled="true">BOOSTS</button></div>` +
    `<div class="grid2">${cards}</div>` +
    `<div class="sub" style="font-size:13px;text-align:center">Paid with your own coins. A new kart is in your garage next round.</div></div>`;
}

function resultsScreen() {
  const slot = mySlot();
  const winner = Number(data.winner) || 0;
  const ranks = Array.isArray(data.ranks) ? data.ranks : [];
  const mine = ranks.find(r => Number(r.slot) === slot);
  const coins = mine ? mine.coins : data.rewardCoins;
  const xp = mine ? mine.xp : data.rewardXp;
  const winnerName = winner ? (ranks.find(r => Number(r.slot) === winner) || {}).name || nameOf(winner) : "";
  const title = winner === 0 ? "DRAW!" : winner === slot ? "YOU WIN!" : winnerName + " WINS!";
  const heroSlot = winner || slot;
  const crown = winner
    ? `<div style="position:absolute;top:-26px;left:50%;transform:translateX(-2%) rotate(12deg)">${ICON.crown()}</div>` : "";
  const placeColor = p => ["#FFD43B", "#DCE3EA", "#FFB27A"][p - 1] || "#FFF1C9";
  const rows = ranks.map(r => {
    const s = Number(r.slot);
    return `<div class="row${s === slot ? " me" : ""}"><span class="place" style="background:${placeColor(Number(r.place))}">${Number(r.place) || "–"}</span>${head(s, 40)}` +
      `<div class="who"><span style="font-size:18px">${named(r.name || "P" + s, s === slot ? " · YOU" : "")}</span><span class="sub" style="font-size:11px">+${num(r.coins)} COINS · +${num(r.xp)} XP</span></div>` +
      `<span style="font-size:18px">${num(r.gates)}</span><span class="sub" style="font-size:11px">GATES</span></div>`;
  }).join("");
  const hostName = nameOf(hostSlot(), "P" + hostSlot());
  const bottom = isHost()
    ? `<button type="button" class="btn" data-control="again" style="min-height:76px;background:#FFD43B">PLAY AGAIN</button>` +
      `<button type="button" class="btn2" data-control="home" style="background:#FFF8E1">HOME</button>`
    : `<div class="center"><div class="pill" style="height:48px;padding:0 18px;background:#FFF8E1;font-size:17px;max-width:100%"><span class="seat-name">WAITING FOR ${esc(hostName)}: PLAY AGAIN OR HOME</span></div></div>` +
      `<button type="button" class="btn2" data-control="shop">SHOP</button>`;
  return topBar() + `<div class="body" style="align-items:center;gap:10px;padding:8px 16px 46px">` +
    `<div style="position:relative;display:flex;align-items:center;justify-content:center">` +
    stage({ w: 220, h: 132, disc: 132, discColor: seatColor(heroSlot), floorBottom: 7, floorW: 136, img: 170, src: kartImg(kartFor(heroSlot), heroSlot), alt: winner ? "The winner" : "Your kart" }) + crown + `</div>` +
    `<div class="halo4" style="font-size:${title.length > 16 ? 28 : title.length > 11 ? 36 : 46}px;line-height:.95;transform:rotate(-3deg);max-width:100%;text-align:center;overflow-wrap:anywhere">${esc(title)}</div>` +
    (rows ? `<div class="card" style="width:100%;padding:10px;display:flex;flex-direction:column;gap:7px">${rows}</div>` : "") +
    `<div class="card" style="width:100%;padding:8px 12px;display:flex;flex-direction:column;align-items:center;gap:6px"><span style="font-size:15px">YOUR REWARDS</span>${rewardPills(coins, xp)}</div>` +
    `<div class="center" style="margin-top:-4px">${savedLine()}</div>` +
    `<div class="spacer"></div>` + bottom + `</div>`;
}

// A title pill, a kart and a message card: the screens without their own board.
function simpleScreen(tag, tagColor, title, text, img, buttons) {
  return topBar() + `<div class="body" style="align-items:center">` +
    `<div class="pill tag" style="background:${tagColor}">${esc(tag)}</div>` +
    stage({ w: 280, h: 210, disc: 200, floorBottom: 12, floorW: 184, img: 230, src: img, alt: "", cls: "shrink" }) +
    `<div class="card" style="width:100%;padding:16px;display:flex;flex-direction:column;align-items:center;gap:8px">` +
    `<div class="halo" style="font-size:28px;line-height:1.1;text-align:center">${title}</div>` +
    (text ? `<div class="sub" style="font-size:14px;text-align:center;line-height:1.35">${text}</div>` : "") + `</div>` +
    `<div class="spacer"></div>` + (buttons || "") + `</div>`;
}

const waitForHost = what => `<div class="center"><div class="pill" style="height:48px;padding:0 18px;background:#FFF8E1;font-size:17px;max-width:100%"><span class="seat-name">WAITING FOR ${esc(nameOf(hostSlot(), "P" + hostSlot()))}${what}</span></div></div>`;

function playingFill() {
  return topBar() + `<div class="body" style="align-items:center;padding-bottom:24px">` +
    `<div style="display:flex;align-items:center;gap:10px"><div class="pill tag">${esc((data.mode || "CLASSIC").toUpperCase())}</div>` +
    `<div class="pill gates" style="height:58px"><span style="font-size:11px;letter-spacing:1px">POINTS</span><span style="font-size:26px">${num(data.points)}</span></div></div>` +
    stage({ w: 270, h: 260, disc: 230, floorBottom: 6, floorW: 176, img: 220, src: kartImg(kartFor(mySlot()), mySlot()), alt: "", cls: "shrink" }) +
    `<div class="pill" style="height:40px;padding:0 16px;background:#FFF8E1;font-size:16px">MATCH THE WORD ON THE SIGN</div>` +
    `<div class="spacer"></div>` +
    (isHost() ? `<button type="button" class="pill mini" data-control="pause" style="height:44px;padding:0 18px;font-size:16px">${ICON.pause()} PAUSE</button>` : "") +
    `</div>`;
}

const SCREENS = {
  lobby: lobbyScreen,
  party_garage: garageScreen,
  party_race: raceFill,
  party_out: outScreen,
  party_shop: shopScreen,
  party_over: resultsScreen,
  party_wait: () => simpleScreen("NEXT ROUND", "#2EC5FF", "A race is on!", "Watch the big screen. You'll pick your kart in the garage when it ends.", kartImg(kartFor(mySlot()), mySlot())),
  party_paused: () => simpleScreen("PAUSED", "#A592FF", "Race paused", isHost() ? "Everyone is waiting for you." : "Waiting for " + esc(nameOf(hostSlot(), "P" + hostSlot())) + " to resume.",
    kartImg(kartFor(mySlot()), mySlot()),
    isHost() ? `<button type="button" class="btn" data-control="resume" style="min-height:76px;background:#FFD43B">RESUME</button>` : ""),
  left: () => simpleScreen("BYE!", "#FF4D8D", "See you next time!", COME_BACK, kartImg(kartFor(mySlot()), mySlot())),
  playing: playingFill,
  paused: () => simpleScreen("PAUSED", "#A592FF", "Your run is waiting", "", kartImg(kartFor(mySlot()), mySlot()),
    isHost() ? `<button type="button" class="btn" data-control="resume" style="min-height:76px;background:#FFD43B">RESUME</button>` +
      `<button type="button" class="btn2" data-control="home" style="background:#FFF8E1">MENU / FINISH ZEN</button>` : waitForHost(" TO RESUME")),
  wait: () => simpleScreen("GET READY", "#2EC5FF", "Eyes on the big screen", "", kartImg(kartFor(mySlot()), mySlot())),
  revive: () => simpleScreen("CONTINUE?", "#FF4D8D", "Keep your run going?", "The offer ends on the big screen.", dizzyImg(mySlot()),
    (data.canRevive || data.canWatchAd || !("canRevive" in data)
      ? `<button type="button" class="btn" data-control="revive" style="min-height:76px;background:#FFD43B">${data.canRevive || !("canRevive" in data) ? `${ICON.coin(26)} USE ${num(data.reviveCost || 50)} COINS` : "WATCH AD"}</button>` : "") +
    `<button type="button" class="btn2" data-control="decline">FINISH RUN</button>`),
  over: () => simpleScreen("RUN OVER", "#FF4D8D", num(data.points) + " POINTS", "", dizzyImg(mySlot()),
    isHost() ? `<button type="button" class="btn" data-control="again" style="min-height:76px;background:#FFD43B">PLAY AGAIN</button>` +
      `<button type="button" class="btn2" data-control="home" style="background:#FFF8E1">MENU</button>` : waitForHost(": PLAY AGAIN OR MENU")),
};

// ---------- leave confirm (PadLeave) ----------

function leaveSheet() {
  const slot = mySlot();
  const solo = SOLO_SCREENS.includes(screen);
  const rewarded = Number(data.rewardCoins) > 0 || Number(data.rewardXp) > 0;
  let title, text;
  if (solo && isHost() && (screen === "playing" || screen === "paused")) {
    title = "Your run pauses on the big screen.";
    text = "";
  } else if (solo) {
    title = "See you next time!";
    text = COME_BACK;
  } else if (rewarded) {
    title = unsaved() ? "SAVING…" : "Your rewards are already<br>on your profile";
    text = screen === "party_over" ? COME_BACK : "The others keep racing. " + COME_BACK;
  } else if (screen === "party_race") {
    title = "You're still racing!";
    text = "Leaving counts as out: you keep the rewards for your place. The others keep racing.";
  } else {
    title = "See you next time!";
    text = COME_BACK;
  }
  return `<div class="pill sheet-tag">${solo ? "LEAVE THE GAME?" : "LEAVE THE PARTY?"}</div>` +
    stage({ w: 230, h: 140, disc: 140, floorBottom: 8, floorW: 144, img: 180, maxH: 185, src: kartImg(kartFor(slot), slot), alt: "Your driver waving goodbye" }) +
    `<div class="halo" style="font-size:22px;text-align:center;line-height:1.15">${title}</div>` +
    (rewarded && !solo ? rewardPills(data.rewardCoins, data.rewardXp) + savedLine() : "") +
    (text ? `<div class="sub" style="font-size:13px;text-align:center;line-height:1.35">${text}</div>` : "") +
    `<button type="button" class="btn" data-control="leave" style="min-height:72px;background:#FF8FBE">LEAVE</button>` +
    `<button type="button" class="btn2" data-action="close">STAY</button>`;
}

// Rebuilds the open sheet only when it changed, so a push mid-tap keeps STAY in place.
function fillLeave() {
  const fill = document.querySelector("[data-leave-fill]");
  const html = leaveSheet();
  if (fill.dataset.html !== html) { fill.innerHTML = html; fill.dataset.html = html; }
  // The race screens have a taller top bar without the coins, so dim all of it there.
  document.getElementById("leave").classList.toggle("full", screen === "party_race" || screen === "playing");
}

function openLeave() {
  fillLeave();
  document.getElementById("leave").hidden = false;
  queueFit();
}

function closePopups() {
  document.getElementById("solo").hidden = true;
  document.getElementById("leave").hidden = true;
}

function postBack() {
  if (backPosted) return;
  backPosted = true;
  clearTimeout(leaveTimer);
  parent.postMessage({ type: "gamehub:pocket:back" }, "*");
}

function beginLeave() {
  if (leaving) return;
  leaving = true;
  leaveTimer = setTimeout(postBack, LEAVE_FALLBACK_MS);
}

// ---------- rendering ----------

function render() {
  document.documentElement.style.setProperty("--seat", seatColor(mySlot()));
  const target = document.querySelector('[data-screen="' + screen + '"]');
  if (!target) return;
  for (const section of document.querySelectorAll("[data-screen]")) section.hidden = section !== target;
  const build = SCREENS[screen];
  const fill = target.querySelector("[data-fill]");
  if (build && fill) {
    const html = build();
    if (rendered[screen] !== html) { fill.innerHTML = html; rendered[screen] = html; }
  }
  // The solo check only belongs to the host's lobby with no one else joined.
  if (screen !== "lobby" || players().length > 1) document.getElementById("solo").hidden = true;
  if (!document.getElementById("leave").hidden) fillLeave();
  fit();
}

// ---------- fitting the boards to the phone ----------
// The boards are drawn for 390 x 844. The pad is laid out at that width and zoomed to the phone;
// a screen taller than the phone is zoomed down just enough to fit (its spare width goes to the
// layout), so no button ever lands below the fold or needs a scroll.
const DESIGN_W = 390;
const ZOOM_MIN = 0.5;
const ZOOM_MAX = 1.6;

function visibleParts() {
  const parts = [];
  for (const section of document.querySelectorAll("[data-screen]")) {
    if (section.hidden) continue;
    parts.push(section, ...section.querySelectorAll(".body, .col"));
  }
  return parts;
}

function overflows(pad) {
  for (const el of visibleParts()) if (el.scrollHeight > el.clientHeight + 1) return true;
  const top = pad.getBoundingClientRect().top;
  for (const sheet of document.querySelectorAll(".overlay:not([hidden]) .sheet")) {
    if (sheet.getBoundingClientRect().top < top - 1) return true;
  }
  return false;
}

function fit() {
  const pad = document.getElementById("pad");
  if (!pad) return;
  const w = document.documentElement.clientWidth || innerWidth;
  const h = document.documentElement.clientHeight || innerHeight;
  if (!w || !h) return;
  const apply = z => { pad.style.zoom = z; pad.style.width = w / z + "px"; pad.style.height = h / z + "px"; };
  let hi = Math.max(ZOOM_MIN, Math.min(ZOOM_MAX, w / DESIGN_W));
  pad.classList.remove("tight");
  apply(hi);
  if (!overflows(pad)) return;
  pad.classList.add("tight");
  if (!overflows(pad)) return;
  let lo = ZOOM_MIN;
  apply(lo);
  if (overflows(pad)) return; // very small: the column scrolls as a last resort
  for (let i = 0; i < 8; i++) {
    const mid = (lo + hi) / 2;
    apply(mid);
    if (overflows(pad)) hi = mid; else lo = mid;
  }
  apply(lo);
  for (const body of document.querySelectorAll(".body")) body.scrollTop = 0;
}

let fitQueued = false;
function queueFit() {
  if (fitQueued) return;
  fitQueued = true;
  requestAnimationFrame(() => { fitQueued = false; fit(); });
}
addEventListener("resize", queueFit);
document.addEventListener("load", event => { if (event.target.tagName === "IMG") queueFit(); }, true);
if (document.fonts && document.fonts.ready) document.fonts.ready.then(queueFit);

function showScreen(id, payload) {
  if (typeof id !== "string") return;
  if (!document.querySelector('[data-screen="' + id + '"]')) return;
  screen = id;
  if (payload && typeof payload === "object") data = payload;
  if (id === "left") {
    closePopups();
    render();
    // Only this page's own LEAVE goes back to the menu. A reopened controller first gets the
    // platform's copy of the last screen ("left"), and the game sends a fresh one at once.
    if (leaving) postBack();
    return;
  }
  render();
}

// ---------- input ----------

function send(control, active) {
  if (!isHost() && HOST_ONLY.includes(control)) return;
  pressed[control] = active;
  parent.postMessage({ type: "gamehub:pocket:input", input: { control, pressed: active, buttons: { ...pressed } } }, "*");
}

function release(pointerId) {
  const entry = held.get(pointerId);
  if (!entry) return;
  held.delete(pointerId);
  entry.button.classList.remove("active");
  if (pressed[entry.control]) send(entry.control, false);
  if (entry.control === "leave") beginLeave();
}

document.addEventListener("pointerdown", event => {
  const button = event.target.closest("[data-control]");
  if (!button || button.disabled) return;
  event.preventDefault();
  const control = button.dataset.control;
  if (control === "start" && button.hasAttribute("data-solo-check") && players().length < 2) {
    document.getElementById("solo").hidden = false;
    queueFit();
    return;
  }
  if (control === "leave" && screen === "lobby") { // no leave control in the lobby: just go
    closePopups();
    postBack();
    return;
  }
  if (control === "start") document.getElementById("solo").hidden = true;
  button.classList.add("active");
  try { button.setPointerCapture(event.pointerId); } catch {}
  if (navigator.vibrate) navigator.vibrate(8);
  held.set(event.pointerId, { button, control });
  send(control, true);
});

const up = event => { if (held.has(event.pointerId)) { event.preventDefault(); release(event.pointerId); } };
document.addEventListener("pointerup", up);
document.addEventListener("pointercancel", up);
// Also fires when a held button is removed from the page by a re-render.
document.addEventListener("lostpointercapture", event => release(event.pointerId), true);

// ✕, STAY and WAIT FOR FRIENDS act on pointerdown, like the controls: a click needs the press and
// the release on the same element, and a push that re-renders mid-tap would lose it. The click
// that follows a handled press is skipped; a click on its own (keyboard) still acts.
let actedOn = null;
function act(button) {
  if (button.dataset.action === "leave") openLeave();
  else if (button.dataset.action === "close") closePopups();
}
document.addEventListener("pointerdown", event => {
  const button = event.target.closest("[data-action]");
  if (!button || button.disabled) return;
  actedOn = button;
  act(button);
});
document.addEventListener("click", event => {
  const button = event.target.closest("[data-action]");
  const skip = button && button === actedOn;
  actedOn = null;
  if (button && !skip) act(button);
});

window.addEventListener("message", event => {
  const msg = event.data;
  if (!msg || typeof msg !== "object") return;
  if (msg.type === "gamehub:pocket:state") { showScreen(msg.screen, msg.data); return; }
  if (msg.type !== "gamehub:pocket:init") return;
  if (msg.playerSlot) {
    playerSlot = Math.max(1, Number(msg.playerSlot) || 1);
    document.documentElement.style.setProperty("--seat", seatColor(playerSlot));
    for (const key of Object.keys(rendered)) delete rendered[key];
  }
  render();
});

render();
