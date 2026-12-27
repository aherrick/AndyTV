// Inlined at the end of index.html by SitePageRenderer, so the right tab is shown before first paint.
// The page already holds every tab and list; this only switches panels, filters lists by sport,
// league and network, keeps the address on what's open, and wires up the header buttons.
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];
const tabs = $$(".tabs [data-go]").map((button) => button.dataset.go);
const panels = new Map($$(".panel").map((panel) => [panel.dataset.panel, panel]));
// The view each tab first opens on (for Upcoming, its first day), and the one it's on now.
const firstViews = { timeline: "top", weekend: "top", upcoming: [...panels.keys()].find((key) => key.startsWith("upcoming:"))?.split(":")[1] };
const views = { ...firstViews };
const archived = "archived" in document.body.dataset;

// Per panel with chips: the picked sport, league and network ("" = all, net "any" = any network listed),
// and whether its network row is open. A tab switch clears the picks but leaves the row open or closed.
// The Upcoming days share one, so flipping days keeps what's picked where the new day has it.
const week = { sport: "", league: "", net: "", open: false, rowKey: "" };
const picks = new Map(
  $$(".panel")
    .filter((panel) => panel.querySelector(".sport-filter"))
    .map((panel) => [panel, panel.dataset.panel.startsWith("upcoming:") ? week : { sport: "", league: "", net: "", open: false, rowKey: "" }])
);

// target is a tab ("plan") or tab:view ("timeline:all"). picked is the sport, league and network a link asks for;
// opened any other way, a tab starts with nothing picked.
function show(target, picked) {
  const [tab, view] = target.split(":");
  if (view) views[tab] = view;
  const panel = panels.get(tab in views ? `${tab}:${views[tab]}` : tab);
  const sameWeek = !picked && tab === "upcoming" && document.body.dataset.tab === "upcoming";
  if (!sameWeek) for (const s of picks.values()) s.sport = s.league = s.net = "";
  // An Upcoming day without chips isn't in picks, but still resets what the week has picked.
  resetUnavailable(panel, Object.assign(picks.get(panel) ?? week, picked), picked);

  document.body.dataset.tab = tab;
  for (const button of $$(".tabs [data-go]")) {
    button.classList.toggle("active", button.dataset.go === tab);
    button.ariaCurrent = button.dataset.go === tab ? "page" : null;
  }
  for (const section of panels.values()) {
    section.hidden = section !== panel;
    if (picks.has(section)) update(section);
  }
  for (const row of $$(".days, .sport-filter", panel)) bringIn(row);
}

// A panel's games with what the chips filter on, and whether one matches the picked network, or sport and league.
const itemsIn = (panel) =>
  $$("[data-sport]", panel).map((el) => ({
    el,
    sport: el.dataset.sport,
    league: el.dataset.league,
    nets: el.dataset.nets?.split("|") ?? [],
  }));
const onNet = (item, s) => s.net === "" || (s.net === "any" ? item.nets.length > 0 : item.nets.includes(s.net));
const inSport = (item, s) => (s.sport === "" || item.sport === s.sport) && (s.league === "" || item.league === s.league);

// Picks that the list being opened (another Upcoming day, or a link's) has no games for go back to All: the sport
// and its league, then the league, then the network. So flipping to a day with games never opens it empty. A link
// keeps its network, and the list says there's nothing on it, unless the list has no network chips to clear it with.
function resetUnavailable(panel, s, link) {
  const items = itemsIn(panel);
  if (!items.some((item) => item.sport === s.sport)) s.sport = s.league = "";
  if (!items.some((item) => inSport(item, s))) s.league = "";
  if (link ? !panel.querySelector(".network-filter") : !items.some((item) => inSport(item, s) && onNet(item, s))) s.net = "";
}

// Shows the items that match the panel's picks, then recounts each chip row for the other picks: sports and
// leagues within the picked network, networks within the picked sport and league. The league row always shows, with
// only the picked sport's leagues; the network row (All lists only) opens from the TV toggle.
function update(panel) {
  const s = picks.get(panel);
  const items = itemsIn(panel);
  const set = (chip, count, active) => {
    chip.querySelector(".count").textContent = count;
    chip.classList.toggle("active", active);
    chip.ariaPressed = active;
    chip.classList.toggle("zero", count === 0);
  };

  let shown = 0;
  for (const item of items) {
    item.el.hidden = !(onNet(item, s) && inSport(item, s));
    if (!item.el.hidden) shown++;
  }
  // Top Picks covers every sport, so it steps aside while one is picked.
  const topPicks = panel.querySelector(".top-picks");
  if (topPicks) topPicks.hidden = s.sport !== "";

  const onNetItems = items.filter((item) => onNet(item, s));
  for (const chip of $$("[data-filter]", panel)) {
    const sport = chip.dataset.filter;
    set(chip, onNetItems.filter((item) => sport === "" || item.sport === sport).length, sport === s.sport);
  }
  // The row's All chip has no sport of its own, so it goes by the picked one.
  for (const chip of $$(".league-filter button", panel)) {
    const { for: sport = s.sport, league } = chip.dataset;
    chip.hidden = s.sport !== "" && sport !== s.sport;
    set(chip, onNetItems.filter((item) => inSport(item, { sport, league })).length, sport === s.sport && league === s.league);
  }
  panel.querySelector(".all-leagues").textContent = `All ${s.sport || "leagues"}`;

  const networkRow = panel.querySelector(".network-filter");
  if (networkRow) {
    const inSportItems = items.filter((item) => inSport(item, s));
    const perNet = new Map();
    for (const item of inSportItems) for (const net of item.nets) perNet.set(net, (perNet.get(net) ?? 0) + 1);
    const chips = $$("[data-net]", networkRow);
    for (const chip of chips) {
      const net = chip.dataset.net;
      const count = net === "" ? inSportItems.length : net === "any" ? inSportItems.filter((item) => item.nets.length).length : perNet.get(net) ?? 0;
      set(chip, count, net === s.net);
      // Networks with no games for this sport and league drop out, so no pick there can come up empty.
      chip.hidden = count === 0 && net !== "" && net !== s.net;
    }
    // After All networks and On TV: the most games first. Picking a network doesn't move its chip, so it stays
    // under the pointer or finger.
    const games = (chip) => perNet.get(chip.dataset.net) ?? 0;
    const named = chips.filter((chip) => chip.dataset.net !== "" && chip.dataset.net !== "any");
    networkRow.append(...named.sort((a, b) => games(b) - games(a) || a.dataset.net.localeCompare(b.dataset.net)));
    networkRow.hidden = !s.open;
    // Opening the row or picking a new sport or league brings the picked network into view.
    const rowKey = s.open ? `${s.sport}|${s.league}` : "";
    if (rowKey !== s.rowKey) {
      bringIn(networkRow);
      s.rowKey = rowKey;
    }

    const toggle = panel.querySelector(".net-toggle");
    toggle.setAttribute("aria-expanded", s.open);
    toggle.classList.toggle("on", s.net !== "");
    // "All ESPN+ 11", like the league row's "All Basketball": says what the count covers, even with the row closed.
    panel.querySelector(".all-label").textContent = s.net === "" ? "All" : `All ${s.net === "any" ? "on TV" : s.net}`;
  }

  // A sport chip dimmed to 0 can still be picked; say why the list is empty and offer the way out.
  const empty = panel.querySelector(".empty");
  if (empty) {
    empty.hidden = shown > 0 || s.net === "";
    if (!empty.hidden) {
      const what = s.league || s.sport;
      empty.textContent = `No ${what ? `${what} ` : ""}games on ${s.net === "any" ? "TV" : s.net}.`;
      empty.insertAdjacentHTML("beforeend", '<button type="button">Show all networks</button>');
    }
  }

  const reset = panel.querySelector(".reset");
  if (reset) reset.hidden = !(s.sport || s.league || s.net);

  // New counts and reordered chips change a row's content width without resizing the row itself.
  for (const bar of $$(".sport-filter", panel)) edge(bar);
}

// Fades a chip row's right edge while more chips are off screen; none at the end or when they all fit.
function edge(bar) {
  const max = bar.scrollWidth - bar.clientWidth;
  bar.classList.toggle("more", max > 1 && bar.scrollLeft < max - 1);
}

// Puts a row of days or chips back at its start, scrolled just far enough to show the picked one clear of the 40px
// edge fade. Wrapped rows don't scroll, so this only moves a swiped row.
function bringIn(row) {
  row.scrollLeft = 0;
  const picked = row.querySelector(".active");
  if (picked) row.scrollLeft = picked.getBoundingClientRect().right - row.getBoundingClientRect().right + 40;
}

function pick(panel, target) {
  const s = picks.get(panel);
  const { sport } = s;
  const sportChip = target.closest("[data-filter]");
  if (sportChip) {
    s.sport = sportChip.dataset.filter;
    s.league = "";
  }
  // With every sport's leagues showing, a league picks its sport too.
  const leagueChip = target.closest(".league-filter [data-league]");
  if (leagueChip) {
    s.league = leagueChip.dataset.league;
    s.sport = leagueChip.dataset.for ?? s.sport;
  }
  // Tapping the picked network again clears it.
  const netChip = target.closest("[data-net]");
  if (netChip) s.net = netChip.dataset.net === s.net ? "" : netChip.dataset.net;
  if (target.closest(".net-toggle")) s.open = !s.open;
  if (target.closest(".empty button")) s.net = "";
  // Back to how the list looks on a fresh load: nothing picked, network row closed, rows scrolled to the start.
  if (target.closest(".reset")) {
    s.sport = s.league = s.net = "";
    s.open = false;
    for (const bar of $$(".sport-filter", panel)) bar.scrollLeft = 0;
    // Reset hides itself, so keep keyboard focus on the list's filters.
    panel.querySelector('[data-filter=""]').focus({ preventScroll: true });
  }
  update(panel);
  // A new sport changes what's in the league row, and one picked by its league may be off screen in the sport row.
  if (s.sport !== sport) {
    bringIn(panel.querySelector(".league-filter"));
    if (leagueChip) bringIn(panel.querySelector(".sport-filter"));
  }
  save();
}

// What's picked in the open list; nothing on a tab without chips.
const openPicks = () => picks.get([...panels.values()].find((panel) => !panel.hidden)) ?? {};

// The # part of an address: the open view or day and the picks, or "" for a tab as it first opens. A dated page has no
// tab in its path, so that's here too. Upcoming's first day changes daily, so it's left out only while nothing is
// picked on it; a dated link always names it.
function fragment(dated = archived) {
  const { tab } = document.body.dataset;
  const { sport, league, net } = openPicks();
  const link = new URLSearchParams();
  if (dated && tab !== "top" && tab !== "upcoming") link.set("tab", tab);
  if (views[tab] !== firstViews[tab] || (tab === "upcoming" && (dated || sport || net))) {
    link.set(tab === "upcoming" ? "day" : "view", views[tab]);
  }
  if (sport) link.set("sport", sport);
  if (league) link.set("league", league);
  if (net) link.set("net", net);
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
  if (tab === "upcoming" && /^\d{4}-\d\d-\d\d$/.test(view) && !panels.has(`upcoming:${view}`)) {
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

  const picked = { sport: link.get("sport") ?? "", league: link.get("league") ?? "", net: "" };
  // A network that some list here has, though not always this one; the network row opens to show it.
  const net = link.get("net");
  if (net && $$("[data-net]").some((chip) => chip.dataset.net === net)) Object.assign(picked, { net, open: true });
  if (tab in views) views[tab] = panels.has(`${tab}:${view}`) ? view : firstViews[tab];
  if (tabs.includes(tab)) show(tab, picked);
  else show("top");
  save();
}

const header = document.querySelector(".site-header");

document.addEventListener("click", (e) => {
  const go = e.target.closest("[data-go]");
  if (go) {
    // Scrolled past the header: keep the tab bar pinned and start the new list at its top. Measured first, since
    // show() can briefly empty the page while it swaps panels, which pulls the scroll back to the top.
    const top = Math.min(scrollY, header.offsetTop + header.offsetHeight);
    show(go.dataset.go);
    save(!go.dataset.go.includes(":"));
    scrollTo(0, top);
    return;
  }
  const share = e.target.closest(".card-share");
  if (share) return shareGame(share, share.closest(".game"));
  const panel = e.target.closest(".panel");
  // A sidebar pick or plan step goes to its game in the list beside it, clearing a filter that hides it.
  const jump = e.target.closest("[data-jump]");
  if (jump) {
    const card = panel.querySelector(`[data-slug="${jump.dataset.jump}"]`);
    if (card.hidden) {
      show(panel.dataset.panel);
      save();
    }
    spotlight(card);
    return;
  }
  if (picks.has(panel) && e.target.closest(".sport-filter button, .reset, .empty button")) pick(panel, e.target);
});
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

// The header button shares the game the address opened, or else the open list. Upcoming, Weekend and filtered lists
// belong to a day, so their links keep to it (Upcoming names its day, the rest use the dated page, as games do), and
// their titles say what the # can't show in a link preview: "NBA on ESPN · Mon, Dec 28". Other lists link the live page.
function sharePage(button) {
  const card = linkedCard();
  if (card) return shareGame(button, card);

  const { tab, path } = document.body.dataset;
  const { sport, league, net } = openPicks();
  const upcoming = tab === "upcoming";
  if (!upcoming && tab !== "weekend" && !sport && !net) return shareLink(button, tab, document.title, location.href);

  const when = upcoming
    ? new Date(`${views.upcoming}T12:00`).toLocaleDateString("en-US", { weekday: "short", month: "short", day: "numeric" })
    : document.querySelector("h1").innerText.trim();
  const title = `${league || sport || "All sports"}${net ? ` on ${net === "any" ? "TV" : net}` : ""} · ${when} — AndyTV Watchlist`;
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
  show(card.closest(".panel").dataset.panel);
  spotlight(card);
  // Again after load, once the banner image above has shifted the layout.
  addEventListener("load", () => card.scrollIntoView({ block: "center" }), { once: true });
  return true;
}

// Scrolling and resizing (which includes a row or its panel being shown) update the row's edge fade.
const resized = new ResizeObserver((entries) => entries.forEach((entry) => edge(entry.target)));
for (const bar of $$(".sport-filter")) {
  bar.addEventListener("scroll", () => edge(bar), { passive: true });
  resized.observe(bar);
}

// The theme-color tags follow the device's setting; point them at the page's own theme instead, so the browser
// bar (and an installed app's status bar) matches what's picked here.
function paintThemeColor() {
  const background = getComputedStyle(document.documentElement).getPropertyValue("--bg").trim();
  for (const meta of $$('meta[name="theme-color"]')) meta.content = background;
}
paintThemeColor();

document.getElementById("theme-toggle").addEventListener("click", () => {
  const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
  document.documentElement.dataset.theme = next;
  localStorage.setItem("andytv-theme", next);
  paintThemeColor();
});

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

// An installed home-screen app has no reload button; fetch a fresh page when it resumes after an hour.
const loadedAt = Date.now();
function reloadIfStale() {
  if (document.visibilityState === "visible" && Date.now() - loadedAt > 60 * 60 * 1000) location.reload();
}
document.addEventListener("visibilitychange", reloadIfStale);
addEventListener("pageshow", reloadIfStale);
