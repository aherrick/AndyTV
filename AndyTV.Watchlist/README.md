# Watchlist schedule

One function runs at 3:00 AM Eastern every day. It researches and publishes Daily,
and on Fridays researches Weekend (Saturday + Sunday) at the same time.
The timer uses 07:00 and 08:00 UTC with an Eastern-hour guard for daylight saving time.
The app runs on Linux Flex Consumption, where Azure does not support
[`WEBSITE_TIME_ZONE`](https://learn.microsoft.com/en-us/azure/azure-functions/functions-bindings-timer#ncrontab-time-zones).

The watchlist is produced end to end in the function: ESPN's public scoreboards
(MLB, NFL, NHL, NBA/WNBA, college football and basketball, curated soccer, UFC, F1,
NASCAR Cup, IndyCar, PGA Tour, Grand Slam tennis) and TheSportsDB (boxing and CFL, which ESPN's
feeds lack) supply the candidate events, then GitHub Copilot (`gpt-6.1-sol`, web search/fetch only)
ranks and enriches them with one shared prompt (`WatchlistPrompt`). It only picks from those events, so
a sport with no feed never appears. Feed schedules and ESPN's TV networks are authoritative; only
UFC and boxing main-card times, golf/tennis times ESPN hasn't confirmed and missing networks are researched.

TheSportsDB's free key refuses everything for two minutes after about 10 quick requests. The loader sends
them one at a time and waits out each refusal, which adds about four minutes to the nightly Upcoming fetch.

Settings: `WATCHLIST_PROMPT` (required; one-line prompt with
`{dates}`, `{firstDay}`, `{count}` placeholders), `WATCHLIST_ART_PROMPT`, `WATCHLIST_ART_STYLE` and
`WATCHLIST_ART_REVIEW` (the prompts for the [illustrations](#illustrations); optional, without them there are no pictures),
`COPILOT_GITHUB_TOKEN` (fine-grained PAT with "Copilot Requests"; optional locally when signed in to Copilot),
`GITHUB_DEPLOY_TOKEN` (fine-grained PAT for `aherrick/AndyTV` with only "Actions: Read and write"; optional, skips the
site deploy), plus the existing blob, Cloudflare, Instagram and X settings.

Each kind saves its site edition (ranked games, picks, plan and full schedule) privately, one blob per date:
`andytv-watchlist-private/site/daily/2026-11-10.json` or `site/weekend/2026-11-13.json` (keyed to the Friday
it ran). Both kinds post to Instagram and X; Friday posts the daily and weekend editions separately.

After the runs, `SitePublishService` reads every saved edition and renders the whole site as static HTML: the
homepage (latest daily, plus the weekend tab Friday-Saturday and an Upcoming tab: the next 7 days' full schedule,
fetched from the feeds at render time with no ranking), an archived copy of each day at `/yyyy/mm/dd/`,
the `/archive/` index, the About, Contact and Privacy pages (content in `assets/site/pages/`) and `sitemap.xml`. It zips them into `site.zip` in the public `andytv-watchlist` container
and dispatches the `publish-watchlist-site` workflow, which unzips it into the site and deploys. A deploy
replaces the whole site, so every zip carries the full archive. The pages come from the published function, but
`styles.css` and the images come from `main`. After pushing a change to both, run `publish-watchlist` before the next
3 AM run, or the new styles meet the old pages.

Under a matchup the site shows what ESPN calls the game, when it has a name: a bowl, a tournament, or a playoff round
and its series state. It comes from the saved event's note, without the city a neutral site adds.

From 1024px wide, Top and Weekend have a sidebar in place of the Top Picks above the list. It holds the picks and, on
Top, the day's watch plan, and clicking one scrolls to its game's card. A matchup too long for it uses ESPN's short team
names ("Oilers @ Blue Jackets"), saved with each event; an edition saved without them shows full names. From 720px to
1023px every tab is one 800px column. Anything narrower gets the phone layout.

Timeline, Weekend's Timeline and All, and Upcoming are one kind of list: every event under its start time, with filters
for the sport, league and network (and the time of day on Upcoming) and a search. On the list's own day a red line marks
the time, and the list opens scrolled to it, with the filters pinned under the tabs. It goes back there after a filter or
another tap on the tab, and never moves by itself. A crowded start time folds to its first few games.
A game on several networks shows one and a "+2" that opens the rest. A search looks through every game, so from Timeline's
Top 20 it opens All. The browser remembers whether the lists show cards or lines, and whether they show odds.

The Plan tab shows the watch plan's `headline` and `summary` in a banner, then each step's `instruction` beside its second
game and `secondScreen`. An edition saved before `headline` and `secondScreen` were asked for leaves them out. Its headings
use full team names ("Army Black Knights vs Virginia Tech Hokies"), saved with each event. On its own day the plan opens on
the step to watch now, which is the No. 1 game for as long as it may still be on. The feeds don't say when a game ends, so
`app.js` goes by how long each sport's games run. The summary is one or two short paragraphs.
It ends on the best late game, or on the day's main advice when nothing starts after the No. 1 game. The Game Plan card for
Instagram and X shows only the headline, the plan's games and that last sentence, so the prompt asks for one that is clear
on its own.

## Illustrations

`WatchlistArtService` draws two pictures for each edition with Copilot's image tool: the No. 1 matchup, beside that game on
Top, and that game with the other one to catch, beside the Game Plan. One session, the art director (`gpt-6.3-astra`), gets
`WATCHLIST_ART_PROMPT`, the date and the day's games, and describes both pictures. Code then runs the image tool in a second
session with each description, `WATCHLIST_ART_STYLE` and the style pictures in `assets/art`, so every day keeps the same
style. The director looks over each drawing with `WATCHLIST_ART_REVIEW`, and one it turns down gets a second try with a new
idea. The two pictures cost about 40 cents an edition.

The prompts are app settings because the repo is public. Each is one line, with `\n` where the text has a line break. In the
review, `{picture}` becomes `TOP` or `PLAN`, and a line that starts with `{lastTry}` is only for the second try.

The style pictures show no team, and each has its own layout, because the drawings copy whatever they have in common. They
cover their whole frame, and so do the drawings. The page and the cards give a picture its own part of the card, trim its
edges to fit, and melt it into the navy next to the words.

The PNGs go to the public `andytv-watchlist` container as Copilot made them, with the content credentials that mark them as
AI-generated: `20261230/daily/art-top.png` and `art-plan.png`. The page shows WebP copies a tenth of the size, made with
Cloudflare. An edition without a picture still publishes: Top's first card goes without one, the Game Plan shows its sport's
icon, and the social posts leave out that card. Drawing gets at most 12 minutes and each capture with a picture two, so a
service that hangs holds up the posts only briefly. The pictures for December 27-29, 2026 were made while designing this, so
they're in the site's `img/art/`.

Instagram gets the Top Pick and Game Plan cards ahead of the ranked list, timeline and watch plan. On X, wide versions of the
same two cards go with the thread's first and last posts. `assets/templates/card.html` lays out all of them.

The site's address follows what's open, so a refresh or a bookmark returns to it: `/timeline#view=all&net=ESPN`,
`/upcoming#day=2026-12-28&sport=Basketball&league=NBA&time=evening`, `/timeline#view=all&q=celtics` for a search, or on
an archived page `/2026/12/28/#tab=timeline&view=all`. Once an Upcoming link's day arrives it opens in that day's Timeline,
and afterwards on its archived page. A sport or league with no games that day falls back to All; a network, time or search
stays, and the list says there's nothing for it.

The share button links a Weekend or filtered list on its archived page, like a shared game, so the link keeps showing
that day. Unfiltered Top, Timeline and Plan link the live page. A share that goes through sends Google Analytics a
`share` event: Content type is what was shared (`game`, or the tab) and Content ID is the link.

`/insta` is the link to share in place of the Instagram profile. Instagram gives a profile link a 150 px picture, which
Messages stretches until it's blurry, so this page brings a sharp one. It's `insta.html` and `img/insta.jpg` in the site
folder, not something the function renders, so a change to it goes live with `publish-watchlist-site` alone.

`INSTAGRAM_ACCESS_TOKEN` is only the seed: the function refreshes it on each post and keeps
the current token in the private `andytv-watchlist-private` container. After setting a new
seed token, delete `instagram-token.txt` from that container.

Each run saves a JSON summary (events, duration, cost, feed, art, X/Instagram ids, error) to
`andytv-watchlist-private/runs/`. `GET /api/runs?code=<function key>` shows the latest 60 as a table.
Debug builds never write results to blob storage (editions, run logs, `site.zip`); they log the result instead, and put
their pictures under `debug/` in the public container.

## Processing flow

`AndyTVWatchlistFn` has one timer, an Eastern-hour check, and a Friday condition.
The hour check skips the UTC firing that does not fall at 3 AM Eastern. The runs get 50 minutes of the function's hour,
then the page is published from whatever editions are saved.

`WatchlistPublishingService` carries out each run in this order:

1. `WatchlistResearchService` loads the day's (or weekend's) events; stop if the feeds returned none.
   Otherwise Copilot ranks and enriches them (one retry on a failed session).
2. Build that kind's site edition and save it to private blob storage under its date.
3. Draw the illustrations and save the edition again with their addresses.
4. Capture each Instagram card, upload them and publish the carousel when configured. At the same time, log the X thread
   and post it with its two cards when X credentials are present.
