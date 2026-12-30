// Inlined at the end of index.html by SitePageRenderer, so the right tab is shown before first paint.
// The page already holds every tab and list; this only switches panels, filters and folds lists, keeps Timeline and
// Plan on the clock, keeps the address on what's open, and wires up the header buttons.
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];
const root = document.documentElement;
const tabs = $$(".tabs [data-go]").map((button) => button.dataset.go);
const panels = new Map($$(".panel").map((panel) => [panel.dataset.panel, panel]));
// Every tab:view there's a button for, the view each tab first opens on (for Upcoming, its first day), and the one
// it's on now.
const knownViews = new Set($$(".panel [data-go]").map((button) => button.dataset.go));
const firstViews = { timeline: "top", weekend: "top", upcoming: document.querySelector(".days [data-go]")?.dataset.go.split(":")[1] };
const views = { ...firstViews };
const archived = "archived" in document.body.dataset;

// Saved on this device: Timeline and Upcoming as cards or a list, and whether they show odds.
root.dataset.layout = localStorage.getItem("andytv-layout") ?? "grid";
root.dataset.odds = localStorage.getItem("andytv-odds") ?? "off";
const phone = matchMedia("(max-width: 719px)");

// Per panel with filters: the picked sport, league, network ("any" = any network listed) and time of day, and the
// search text. "" is all of them.
const nothing = { sport: "", league: "", net: "", part: "", q: "" };
const picks = new Map([...panels.values()].filter((panel) => panel.querySelector("[data-filter]")).map((panel) => [panel, { ...nothing }]));

// Without case or accents, so "atletico" finds Atlético Madrid.
const plain = (text) => text.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

// A game's element with what the filters go by.
const read = (el) => ({
  el,
  sport: el.dataset.sport,
  league: el.dataset.league,
  leagueName: el.querySelector(".league").textContent,
  nets: el.querySelector("[data-nets]")?.dataset.nets.split("|") ?? [],
  ranked: "rank" in el.dataset,
  text: plain($$(".name, .league, .event-name", el).map((part) => part.textContent).join(" ")),
});

// The start times in each schedule list (Timeline, Weekend's Timeline and All, Upcoming) with their games. A game after
// midnight is still late night on the day whose list it's in.
const slots = new Map(
  $$(".schedule").map((panel) => [
    panel,
    $$(".slot", panel).map((el) => {
      const { dateTime, textContent } = el.querySelector("time");
      const { day } = el.closest(".day").dataset;
      const hour = Number(dateTime.slice(11, 13));
      const part = !dateTime ? "" : dateTime.slice(0, 10) > day || hour >= 22 ? "late" : hour < 12 ? "morning" : hour < 17 ? "afternoon" : "evening";
      const slot = { el, day, label: dateTime && ` at ${textContent}`, start: Date.parse(dateTime) };
      slot.games = $$(".event", el).map((game) => ({ ...read(game), slot, part }));
      return slot;
    }),
  ])
);
const games = new Map([...picks.keys()].map((panel) => [panel, slots.get(panel)?.flatMap((slot) => slot.games) ?? $$(".game", panel).map(read)]));

// The open view's own panel (Weekend's Top), or the one panel its tab has.
const panelFor = (tab) => panels.get(`${tab}:${views[tab]}`) ?? panels.get(tab);
const openPanel = () => [...panels.values()].find((panel) => !panel.hidden);

function mark(button, active, current = "true") {
  button.classList.toggle("active", active);
  button.ariaCurrent = active ? current : null;
}

// target is a tab ("plan") or tab:view ("timeline:all"). picked is what a link asks for; opened any other way, a tab
// starts with nothing picked. Another view or day of the open list keeps what's picked where it has games for it.
function show(target, picked) {
  const [tab, view] = target.split(":");
  if (view) views[tab] = view;
  const panel = panelFor(tab);
  if (picked || !view || panel.hidden) for (const s of picks.values()) Object.assign(s, nothing);
  if (picks.has(panel)) dropUnavailable(panel, Object.assign(picks.get(panel), picked), picked);
  showEarlier = false;

  document.body.dataset.tab = tab;
  for (const button of $$(".tabs [data-go]")) mark(button, button.dataset.go === tab, "page");
  for (const section of panels.values()) section.hidden = section !== panel;
  if (tab === "upcoming") document.querySelector(".upcoming-only").textContent = panel.querySelector(`[data-go="upcoming:${views.upcoming}"]`).dataset.date;
  refresh(panel);
  for (const row of $$(".chips", panel)) bringIn(row);
}

function refresh(panel) {
  if (picks.has(panel)) update(panel);
  else if (panel === plan) arrangePlan();
}

// The games in the open view before any filter: the open day's on Upcoming, and only ranked ones unless it's All.
function listed(panel) {
  const tab = panel.dataset.panel;
  if (tab === "upcoming") return games.get(panel).filter((game) => game.slot.day === views.upcoming);
  return slots.has(panel) && views[tab] !== "all" ? games.get(panel).filter((game) => game.ranked) : games.get(panel);
}

const matches = (game, s) =>
  (!s.sport || game.sport === s.sport) &&
  (!s.league || game.league === s.league) &&
  (!s.net || (s.net === "any" ? game.nets.length > 0 : game.nets.includes(s.net))) &&
  (!s.part || game.part === s.part) &&
  plain(s.q).split(/\s+/).every((word) => game.text.includes(word));

// Picks that the list being opened has no games for go back to all: the sport and its league, then the league, the time
// of day and the network. So flipping to a day with games never opens it empty. A link keeps its time and network, and
// a search always stays: the list says there's nothing and offers to clear them. A pick the panel can't show goes too.
function dropUnavailable(panel, s, link) {
  const has = (...keys) => listed(panel).some((game) => matches(game, { ...nothing, ...Object.fromEntries(keys.map((key) => [key, s[key]])) }));
  if (!has("sport")) s.sport = s.league = "";
  if (!has("sport", "league")) s.league = "";
  for (const key of ["part", "net"]) {
    if (!panel.querySelector(`[data-pick="${key}"]`) || (!link && !has("sport", "league", "part", key))) s[key] = "";
  }
  if (!slots.has(panel)) s.q = "";
}

// [key, count] for these games' sports, leagues or networks, the most games first.
function tally(list, keys) {
  const counts = new Map();
  for (const game of list) for (const key of keys(game)) counts.set(key, (counts.get(key) ?? 0) + 1);
  return [...counts].sort(([a, m], [b, n]) => n - m || a.localeCompare(b));
}

const unpicked = { sport: "All sports", league: "All leagues", net: "All networks", part: "All day" };
const parts = { morning: "Morning", afternoon: "Afternoon", evening: "Evening", late: "Late night" };

// Shows the games that match the panel's picks, then recounts each filter for the other picks: sports within the picked
// network, networks within the picked sport and league, and so on.
function update(panel) {
  const s = picks.get(panel);
  const list = listed(panel);
  const left = (cleared) => list.filter((game) => matches(game, { ...s, ...cleared }));
  const shown = left({});
  const set = (chip, count, active) => {
    chip.querySelector(".count").textContent = count;
    chip.classList.toggle("active", active);
    chip.ariaPressed = active;
    chip.classList.toggle("zero", count === 0);
  };

  const tab = panel.dataset.panel.split(":")[0];
  for (const button of $$("[data-go]", panel)) mark(button, button.dataset.go === `${tab}:${views[tab]}`);

  const anySport = left({ sport: "", league: "" });
  for (const chip of $$("[data-filter]", panel)) {
    const sport = chip.dataset.filter;
    chip.hidden = sport !== "" && !list.some((game) => game.sport === sport);
    set(chip, anySport.filter((game) => sport === "" || game.sport === sport).length, sport === s.sport);
  }

  // Top's row of leagues has the picked sport's, or every sport's. Its All chip has no sport of its own, so it goes by
  // the picked one.
  for (const chip of $$(".chips [data-league]", panel)) {
    const { for: sport = s.sport, league } = chip.dataset;
    chip.hidden = s.sport !== "" && sport !== s.sport;
    set(chip, left({ sport, league }).length, sport === s.sport && league === s.league);
  }
  // New counts change a row's content width without resizing the row itself.
  for (const row of $$(".chips", panel)) edge(row);

  // A dropdown lists what its games have, each with the number of them, and what's picked even when there's none left.
  const names = new Map(list.map((game) => [`${game.sport}|${game.league}`, game.leagueName]));
  const fill = (name, from, keys, label = (key) => key, order = []) => {
    const select = panel.querySelector(`[data-pick="${name}"]`);
    if (!select) return;
    // "NCAA" is both football and basketball, so a league goes with its sport.
    const picked = name === "league" && s.league ? `${s.sport}|${s.league}` : s[name];
    const counts = new Map(tally(from, keys).sort(([a], [b]) => order.indexOf(a) - order.indexOf(b)));
    if (picked && !counts.has(picked)) counts.set(picked, 0);
    select.replaceChildren(new Option(unpicked[name], ""), ...[...counts].map(([key, count]) => new Option(`${label(key)} (${count})`, key)));
    select.value = picked;
    const box = select.parentElement;
    box.classList.toggle("on", picked !== "");
    // Top's two have text of their own.
    if (!box.matches(".dropdown")) return;
    box.querySelector(".value").textContent = picked ? label(picked) : unpicked[name];
    box.querySelector(".count").textContent = picked ? counts.get(picked) : from.length;
  };
  fill("sport", anySport, (game) => [game.sport], undefined, $$("[data-filter]", panel).map((chip) => chip.dataset.filter));
  fill("league", left({ league: "" }), (game) => [`${game.sport}|${game.league}`], (key) => names.get(key));
  fill("net", left({ net: "" }), (game) => (game.nets.length ? ["any", ...game.nets] : []), (net) => (net === "any" ? "On TV" : net));
  fill("part", left({ part: "" }), (game) => (game.part ? [game.part] : []), (part) => parts[part], Object.keys(parts));

  if (slots.has(panel)) {
    // A game on several networks names the picked one.
    for (const { el, nets } of list) if (el.querySelector(".plus")) el.querySelector(".net").textContent = nets.includes(s.net) ? s.net : nets[0];
    updateToolbar(panel, s, shown, names);
    arrange(panel);
  } else {
    for (const game of list) game.el.hidden = !shown.includes(game);
    // Top Picks covers every sport, so where it's over the list it steps aside while one is picked.
    panel.classList.toggle("filtered", s.sport !== "");
  }
}

function updateToolbar(panel, s, shown, names) {
  const toolbar = panel.querySelector(".toolbar");
  const search = toolbar.querySelector("[type=search]");
  if (search.value !== s.q) search.value = s.q;
  if (s.q) toolbar.classList.add("searching");
  for (const tool of $$(".tool", toolbar)) tool.ariaExpanded = toolbar.classList.contains(tool.dataset.open);
  toolbar.querySelector('[data-open="filtering"]').classList.toggle("on", Boolean(s.league || s.net || s.part));
  toolbar.querySelector(".reset").hidden = Object.values(s).every((pick) => pick === "");
  const total = toolbar.querySelector(".total");
  if (total) total.textContent = `${shown.length} ${noun(shown)}`;
  for (const button of $$("[data-layout]", toolbar)) mark(button, button.dataset.layout === root.dataset.layout);
  toolbar.querySelector("[type=checkbox]").checked = root.dataset.odds === "on";

  // Say why the list is empty and offer the way out.
  const empty = panel.querySelector(".empty");
  empty.hidden = shown.length > 0;
  if (!listed(panel).length) empty.textContent = "No events scheduled for this day.";
  else if (!shown.length) {
    const what = names.get(`${s.sport}|${s.league}`) ?? s.sport;
    const where = s.net && ` on ${s.net === "any" ? "TV" : s.net}`;
    const when = s.part && ` in the ${parts[s.part].toLowerCase()}`;
    empty.textContent = `No ${what && `${what} `}games${where}${when}${s.q && ` for “${s.q.trim()}”`}.`;
    empty.insertAdjacentHTML("beforeend", ' <button type="button">Clear filters</button>');
  }
}

// "game", "matches" or "events": what these games are called.
function noun(list) {
  const sports = new Set(list.map((game) => game.sport));
  const word = ["Golf", "Racing", "MMA", "Boxing"].some((sport) => sports.has(sport)) ? "event" : sports.size && [...sports].every((sport) => sport === "Soccer" || sport === "Tennis") ? "match" : "game";
  return list.length === 1 ? word : word === "match" ? "matches" : `${word}s`;
}

// Eastern time, like every time on the page. A list is on the clock on its own day, which lasts until 4 AM so that its
// late games still count.
const clock = new Intl.DateTimeFormat("en-US", { timeZone: "America/New_York", hour: "numeric", minute: "2-digit" });
const easternDate = new Intl.DateTimeFormat("sv-SE", { timeZone: "America/New_York" });
const hours = (count) => count * 60 * 60 * 1000;
const today = (days, now) => [now - hours(4), now].map((time) => easternDate.format(time)).find((day) => days.includes(day)) ?? null;

// How long a game usually runs, in hours. The feeds don't say when one ends, so this is only how long it may be on.
const lengths = { Football: 3.5, Hockey: 2.75, Basketball: 2.5, Soccer: 2, Golf: 5, Tennis: 5 };
const mayBeOn = (start, sport, now) => now < start + hours(lengths[sport] ?? 3);

// "in 15 min", "in 1h 15m" or "45 min ago".
function countdown(start, now) {
  const minutes = start > now ? Math.ceil((start - now) / 60000) : Math.floor((now - start) / 60000);
  const text = minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)}h${minutes % 60 ? ` ${minutes % 60}m` : ""}`;
  return start > now ? `in ${text}` : minutes ? `${text} ago` : "starting now";
}

function make(className, html) {
  const el = document.createElement("li");
  el.className = className;
  el.innerHTML = html;
  return el;
}
const nowLine = make("now", '<strong>Now</strong> <time></time> <button type="button" class="earlier"></button>');
const columns = make("columns", "<span>League</span><span>Matchup</span><span>Network</span><span>Spread</span><span>Total</span><span>Rank</span>");
columns.ariaHidden = true;
let showEarlier = false;

// Puts one of those before a start time, or at the end of its list. Moved only when it has to be, since moving it takes
// the focus off its button.
function place(el, list, before = null) {
  if (el.parentElement !== list || el.nextElementSibling !== before) list.insertBefore(el, before);
}

// Lays the matching games out under their start times. On today's list a red line marks the time, and the start times
// above it fold away, except while a ranked game there may still be on. Everything stays if nothing else is left.
// A crowded start time folds to its first few cards. The list layout and a search show them all.
function arrange(panel) {
  const s = picks.get(panel);
  const now = Date.now();
  const days = $$(".day", panel);
  const day = panel.dataset.panel === "upcoming" ? null : today(days.map((section) => section.dataset.day), now);
  const shown = new Set(listed(panel).filter((game) => matches(game, s)));

  const open = [];
  for (const slot of slots.get(panel)) {
    slot.shown = slot.games.filter((game) => shown.has(game));
    slot.el.hidden = !slot.shown.length;
    if (slot.shown.length) open.push(slot);
  }
  const onClock = open.filter((slot) => slot.day === day);
  const next = onClock.find((slot) => !(slot.start <= now));
  const past = onClock.filter((slot) => slot.start <= now && !slot.shown.some((game) => game.ranked && mayBeOn(slot.start, game.sport, now)));
  const folds = !s.q && past.length > 0 && past.length < open.length;

  const limit = phone.matches ? 3 : root.dataset.layout === "list" ? Infinity : 12;
  for (const slot of open) {
    const { el, shown: list } = slot;
    el.hidden = folds && !showEarlier && past.includes(slot);
    el.querySelector(".until").textContent = slot.day === day && slot.start ? countdown(slot.start, now) : "";
    el.querySelector(".count").textContent = `${list.length} ${noun(list)}`;

    // Folding away a single game would save nothing: the button takes its place.
    const crowded = !s.q && list.length > limit + 1;
    const cut = crowded && !slot.open ? limit : list.length;
    for (const game of slot.games) game.el.hidden = !list.slice(0, cut).includes(game);
    if (crowded) slot.more ??= el.appendChild(Object.assign(document.createElement("button"), { type: "button", className: "more" }));
    if (slot.more) slot.more.hidden = !crowded;
    if (crowded) {
      slot.more.ariaExpanded = Boolean(slot.open);
      slot.more.textContent = slot.open ? "Show fewer" : `Show ${list.length - limit} more ${noun(list.slice(limit))}${slot.label}`;
    }

    // Cards go three across where there's room, but one, two or four go in halves.
    el.classList.toggle("halves", cut < 3 || cut === 4);
    el.classList.toggle("next", slot === next && Boolean(slot.start));
  }

  // The list layout's column heads go above the first start time still showing.
  const first = open.find((slot) => !slot.el.hidden);
  if (first) place(columns, first.el.parentElement, first.el);
  if (onClock.length) {
    const [time, earlier] = nowLine.querySelectorAll("time, button");
    const over = past.flatMap((slot) => slot.shown);
    time.textContent = clock.format(now);
    earlier.hidden = !folds;
    earlier.ariaExpanded = showEarlier;
    earlier.textContent = showEarlier ? `Hide earlier ${noun(over)}` : `${over.length} earlier ${noun(over)}`;
    place(nowLine, onClock[0].el.parentElement, next === first ? columns : next?.el);
  } else nowLine.remove();
  for (const section of days) section.hidden = !section.contains(nowLine) && !open.some((slot) => !slot.el.hidden && section.contains(slot.el));
}

const plan = panels.get("plan");
const steps = $$(".slot", plan).map((el) => ({ el, sport: el.dataset.sport, time: el.querySelector("time").dateTime, top: el.matches(".top-pick") }));
let planView = "now";

// On its own day the plan opens on the step to watch now: the No. 1 game while it may still be on, so that a later start
// never hides it, or else the last one to start while that may be, or else the next. The switch to the full day shows once
// that leaves something out.
function arrangePlan() {
  if (!steps.length) return;
  const now = Date.now();
  const pageDay = document.body.dataset.path.slice(1, -1).replaceAll("/", "-");
  const live = today([pageDay], now) !== null;
  const started = (step) => Date.parse(step.time) <= now;
  const on = (step) => started(step) && mayBeOn(Date.parse(step.time), step.sport, now);
  let from = live ? steps.findIndex((step) => step.top && on(step)) : 0;
  if (from < 0) {
    from = steps.findLastIndex(started);
    if (from >= 0 && !on(steps[from])) from++;
  }
  const split = live && from > 0 && from < steps.length;
  const first = split && planView === "now" ? from : 0;
  steps.forEach((step, i) => (step.el.hidden = i < first));

  const evening = steps[first].time.slice(0, 13) >= `${pageDay}T17`;
  plan.querySelector(".plan-head h2").textContent = !live ? "Watch plan" : evening ? "Tonight’s watch plan" : "Today’s watch plan";
  plan.querySelector(".plan-head .subtabs").hidden = !split;
  for (const button of $$("[data-plan]", plan)) mark(button, button.dataset.plan === planView);
}

// Fades a chip row's right edge while more chips are off screen; none at the end or when they all fit.
function edge(bar) {
  const max = bar.scrollWidth - bar.clientWidth;
  bar.classList.toggle("more", max > 1 && bar.scrollLeft < max - 1);
}

// Puts a row of chips back at its start, scrolled just far enough to show the picked one clear of the 40px edge fade.
// Wrapped rows don't scroll, so this only moves a swiped row.
function bringIn(row) {
  row.scrollLeft = 0;
  const picked = row.querySelector(".active");
  if (picked) row.scrollLeft = picked.getBoundingClientRect().right - row.getBoundingClientRect().right + 40;
}

function pick(panel, changes) {
  Object.assign(picks.get(panel), changes);
  update(panel);
  save();
}

// What's picked in the open list; nothing on a tab without chips.
const openPicks = () => picks.get(openPanel()) ?? {};

// The # part of an address: the open view or day and the picks, or "" for a tab as it first opens. A dated page has no
// tab in its path, so that's here too. Upcoming's first day changes daily, so it's left out only while nothing is
// picked on it; a dated link always names it.
function fragment(dated = archived) {
  const { tab } = document.body.dataset;
  const { sport, league, net, part, q } = openPicks();
  const link = new URLSearchParams();
  if (dated && tab !== "top" && tab !== "upcoming") link.set("tab", tab);
  if (views[tab] !== firstViews[tab] || (tab === "upcoming" && (dated || sport || net || part || q))) {
    link.set(tab === "upcoming" ? "day" : "view", views[tab]);
  }
  if (sport) link.set("sport", sport);
  if (league) link.set("league", league);
  if (net) link.set("net", net);
  if (part) link.set("time", part);
  if (q) link.set("q", q.trim());
  const text = link.toString();
  return text && `#${text}`;
}

// Puts what's open in the address, so a refresh, Back or a bookmark returns to it. Only a tab switch adds a Back step,
// and on an archived page, whose tabs share one path, not even that. Only the # changes with a pick: Analytics counts
// any other change as a page view.
function save(push) {
  const { tab } = document.body.dataset;
  const path = archived ? location.pathname : tab === "top" ? "/" : `/${tab}`;
  if (push && !archived) history.pushState(null, "", path + fragment());
  else history.replaceState(null, "", path + location.search + fragment());
}

// Opens what the address says: a shared game (#slug), or a tab with its view or day and its picks, e.g.
// /upcoming#day=2026-12-28&sport=Basketball. Unknown tabs fall back to Top, unknown views to the tab's first.
function route(reloaded) {
  if (reveal()) return;
  const link = new URLSearchParams(location.hash.slice(1));
  let tab = link.get("tab") || (!archived && location.pathname.replace(/^\/+|\/+$/g, "")) || "top";
  let view = link.get("day") ?? link.get("view");

  // Upcoming starts tomorrow, so a day shared from it opens in today's Timeline once it's here, then on its archived
  // page. A page that reloads itself after days away stays on Upcoming instead of leaving for the archive.
  if (tab === "upcoming" && /^\d{4}-\d\d-\d\d$/.test(view) && !knownViews.has(`upcoming:${view}`)) {
    const { path } = document.body.dataset;
    const dayPath = `/${view.replaceAll("-", "/")}/`;
    if (dayPath < path && !reloaded) {
      link.delete("day");
      link.set("tab", "timeline");
      link.set("view", "all");
      location.replace(`${dayPath}#${link}`);
      return;
    }
    if (dayPath === path) [tab, view] = ["timeline", "all"];
  }

  const picked = { ...nothing, sport: link.get("sport") ?? "", league: link.get("league") ?? "", q: link.get("q") ?? "" };
  // A network that some list here has, though not always this one.
  const net = link.get("net");
  if (net === "any" || [...games.values()].flat().some((game) => game.nets.includes(net))) picked.net = net;
  if (link.get("time") in parts) picked.part = link.get("time");
  if (tab in views) views[tab] = knownViews.has(`${tab}:${view}`) ? view : firstViews[tab];
  if (tabs.includes(tab)) show(tab, picked);
  else show("top");
  save();
}

const header = document.querySelector(".site-header");

document.addEventListener("click", (e) => {
  const button = e.target.closest("button");
  const panel = button?.closest(".panel");
  const { go, jump, filter, league, open, layout, plan: planPick } = button?.dataset ?? {};
  if (go) {
    // Scrolled past the header: keep the tab bar pinned and start the new list at its top. Measured first, since
    // show() can briefly empty the page while it swaps panels, which pulls the scroll back to the top.
    const top = Math.min(scrollY, header.offsetTop + header.offsetHeight);
    show(go);
    save(!go.includes(":"));
    scrollTo(0, top);
  } else if (button?.matches(".card-share")) {
    const card = button.closest(".game");
    if (card) shareGame(button, card);
    else sharePlan(button);
  } else if (button?.matches(".plus")) {
    const { nets } = button.parentElement.dataset;
    button.previousElementSibling.textContent = nets.replaceAll("|", ", ");
    button.remove();
  } else if (button?.matches(".sources")) {
    const links = button.closest(".body").querySelector(".source-links");
    links.hidden = !links.hidden;
    button.ariaExpanded = !links.hidden;
  }
  // A sidebar pick or plan step goes to its game in the list beside it, clearing a filter that hides it.
  else if (jump) {
    const card = panel.querySelector(`[data-slug="${jump}"]`);
    if (card.hidden) pick(panel, nothing);
    spotlight(card);
  } else if (filter !== undefined) {
    pick(panel, { sport: filter, league: "" });
    // A new sport changes what's in Top's league row.
    for (const row of $$(".chips:has([data-league])", panel)) bringIn(row);
  } else if (league !== undefined) {
    // With every sport's leagues showing, a league picks its sport too, which may be off screen in the sport row.
    pick(panel, { league, sport: button.dataset.for ?? picks.get(panel).sport });
    for (const row of $$(".chips", panel)) bringIn(row);
  } else if (button?.matches(".reset, .empty button")) {
    pick(panel, nothing);
    // Both hide themselves, so keep keyboard focus on the list's filters.
    panel.querySelector('[data-filter=""]').focus({ preventScroll: true });
    for (const row of $$(".chips", panel)) bringIn(row);
  } else if (button?.matches(".more")) {
    const slot = slots.get(panel).find((other) => other.more === button);
    slot.open = !slot.open;
    arrange(panel);
    // Folding a long one back up would leave the page further down.
    if (!slot.open) button.scrollIntoView({ block: "nearest" });
  } else if (button?.matches(".earlier")) {
    showEarlier = !showEarlier;
    arrange(panel);
  } else if (open) {
    // On a phone the search and the dropdowns each open from a button. Closing the search clears it.
    const opened = button.closest(".toolbar").classList.toggle(open);
    button.ariaExpanded = opened;
    if (open === "searching" && opened) panel.querySelector("[type=search]").focus();
    else if (open === "searching") pick(panel, { q: "" });
  } else if (layout) {
    root.dataset.layout = layout;
    localStorage.setItem("andytv-layout", layout);
    update(panel);
  } else if (planPick) {
    planView = planPick;
    arrangePlan();
  }
});

document.addEventListener("change", ({ target }) => {
  const panel = target.closest(".panel");
  const { pick: name } = target.dataset;
  if (name === "league") {
    const [sport, league = ""] = target.value ? target.value.split("|") : [picks.get(panel).sport];
    pick(panel, { sport, league });
  } else if (name === "sport") pick(panel, { sport: target.value, league: "" });
  else if (name) pick(panel, { [name]: target.value });
  else if (target.type === "checkbox") {
    root.dataset.odds = target.checked ? "on" : "off";
    localStorage.setItem("andytv-odds", root.dataset.odds);
  }
});

// A search looks through every game, so it opens All from a view of only the ranked ones. The address waits for a pause
// in the typing: Safari allows only so many changes to it.
let typing;
document.addEventListener("input", ({ target }) => {
  if (target.type !== "search") return;
  const panel = target.closest(".panel");
  const tab = panel.dataset.panel;
  const q = target.value.trim() && target.value;
  if (q && knownViews.has(`${tab}:all`)) views[tab] = "all";
  Object.assign(picks.get(panel), { q });
  update(panel);
  clearTimeout(typing);
  typing = setTimeout(save, 400);
});

// How many games fit under a start time depends on the width.
phone.addEventListener("change", () => refresh(openPanel()));

// Back and Forward, or another # pasted into the address.
addEventListener("popstate", () => route());
route(performance.getEntriesByType("navigation")[0]?.type === "reload");

// Native share sheet, else copies the link and marks the button for a moment, else shows the link to copy by hand,
// since an in-app browser can allow neither. Only a title goes with it: given a text too, an iPhone's Copy takes the
// text and drops the link (webkit.org/b/203221).
async function shareLink(button, type, title, url) {
  try {
    if ("share" in navigator) await navigator.share({ title, url });
    else {
      await navigator.clipboard.writeText(url);
      button.classList.add("copied");
      setTimeout(() => button.classList.remove("copied"), 1500);
    }
  } catch (e) {
    // Not when the share sheet was closed without sharing (AbortError) or is already open (InvalidStateError).
    if (e.name !== "AbortError" && e.name !== "InvalidStateError") prompt("Copy this link:", url);
    return;
  }
  // Only a share that went through counts. These two fill Analytics' built-in Content type and Content ID.
  gtag("event", "share", { content_type: type, content_id: url.slice(location.origin.length) });
}

// The dated page for this list (body's data-path, /yyyy/mm/dd/, on the homepage too) plus the card's #slug.
// That page is published with the homepage and stays up, so the link opens the card today and after today,
// even when the slug's date is the next day (a game after midnight ET). Sharing doesn't change this page's own URL.
function shareGame(button, card) {
  shareLink(button, "game", card.querySelector(".title").textContent, `${location.origin}${document.body.dataset.path}#${card.dataset.slug}`);
}

// The Plan's own button shares the day it's for, on the dated page like a game.
function sharePlan(button) {
  const headline = plan.querySelector(".plan-banner h2")?.textContent ?? "Game Plan";
  shareLink(button, "plan", `${headline} — AndyTV Watchlist`, `${location.origin}${document.body.dataset.path}#tab=plan`);
}

// The header button shares the game the address opened, or else the open list. Upcoming, Weekend and filtered lists
// belong to a day, so their links keep to it (Upcoming names its day, the rest use the dated page, as games do), and
// their titles say what the # can't show in a link preview: "NBA on ESPN · Monday, December 28". Other lists link the
// live page.
function sharePage(button) {
  const card = linkedCard();
  if (card) return shareGame(button, card);

  const { tab, path } = document.body.dataset;
  const { sport, league, net, q } = openPicks();
  const upcoming = tab === "upcoming";
  if (!upcoming && tab !== "weekend" && !sport && !net && !q) return shareLink(button, tab, document.title, location.href);

  const when = document.querySelector("h1").innerText.trim();
  const what = q ? `“${q.trim()}”` : league || sport || "All sports";
  const title = `${what}${net ? ` on ${net === "any" ? "TV" : net}` : ""} · ${when} — AndyTV Watchlist`;
  shareLink(button, tab, title, `${location.origin}${upcoming ? "/upcoming" : path}${fragment(true)}`);
}
document.getElementById("share-btn").addEventListener("click", (e) => sharePage(e.currentTarget));

// The card the address names (#slug), if it's on this page.
function linkedCard() {
  return document.querySelector(`[data-slug="${CSS.escape(location.hash.slice(1))}"]`);
}

// Scrolls to a card and flashes it.
function spotlight(card) {
  card.classList.add("flash");
  card.addEventListener("animationend", () => card.classList.remove("flash"), { once: true });
  card.scrollIntoView({ block: "center" });
}

// Opens the linked card's tab and spotlights it; false when there isn't one.
function reveal() {
  const card = linkedCard();
  if (!card) return false;
  show(card.closest(".panel").dataset.panel, nothing);
  spotlight(card);
  return true;
}

// Scrolling and resizing (which includes a row or its panel being shown) update the row's edge fade.
const resized = new ResizeObserver((entries) => entries.forEach((entry) => edge(entry.target)));
for (const row of $$(".chips")) {
  row.addEventListener("scroll", () => edge(row), { passive: true });
  resized.observe(row);
}

// Mobile-only install button, once the deferred pwa-add-to-homescreen script has loaded.
addEventListener("DOMContentLoaded", () => {
  const a2hs = window.AddToHomeScreen?.({
    appName: "AndyTV Watchlist",
    appIconUrl: "/img/apple-touch-icon.png",
    assetUrl: "https://cdn.jsdelivr.net/npm/pwa-add-to-homescreen@4.4.0/dist/assets/img/",
    displayOptions: { showMobile: true, showDesktop: false },
  });
  if (a2hs && !a2hs.isStandAlone() && (a2hs.isDeviceIOS() || a2hs.isDeviceAndroid())) {
    const installButton = document.getElementById("install-btn");
    installButton.hidden = false;
    installButton.addEventListener("click", () => a2hs.show());
  }
});

// Timeline and Plan follow the clock, minute by minute.
function tick() {
  const panel = openPanel();
  if (slots.has(panel)) arrange(panel);
  else if (panel === plan) arrangePlan();
}
(function everyMinute() {
  setTimeout(() => {
    tick();
    everyMinute();
  }, 60000 - (Date.now() % 60000));
})();

// An installed home-screen app has no reload button; fetch a fresh page when it resumes after an hour. Before that,
// catch up on the minutes a hidden page's timer missed.
const loadedAt = Date.now();
function resume() {
  if (document.visibilityState !== "visible") return;
  if (Date.now() - loadedAt > hours(1)) location.reload();
  else tick();
}
document.addEventListener("visibilitychange", resume);
addEventListener("pageshow", resume);
