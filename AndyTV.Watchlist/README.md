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
`{dates}`, `{firstDay}`, `{count}` placeholders), `COPILOT_GITHUB_TOKEN` (fine-grained PAT with
"Copilot Requests"; optional locally when signed in to Copilot), `GITHUB_DEPLOY_TOKEN` (fine-grained PAT
for `aherrick/AndyTV` with only "Actions: Read and write"; optional, skips the site deploy), plus the existing blob,
Cloudflare, Instagram and X settings.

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
the time and the start times above it fold away, except while a ranked game there may still be on. The feeds don't say
when a game ends, so `app.js` goes by how long each sport usually runs. A crowded start time folds to its first few games,
and one whose games all share a league and network names them once. A search looks through every game, so from Timeline's
Top 20 it opens All. The browser remembers whether the lists show cards or lines, and whether they show odds.

The Plan tab shows the watch plan's `headline` and `summary` in a banner, then each step's `instruction` beside its second
game and `secondScreen`. An edition saved before `headline` and `secondScreen` were asked for leaves them out. Its headings
use full team names ("Army Black Knights vs Virginia Tech Hokies"), saved with each event. On its own day the plan opens on
the step to watch now. The banner has a photo when football is #1, or else that sport's icon. The Instagram card is much
smaller, so it takes the first whole sentences that fit.

The site's address follows what's open, so a refresh or a bookmark returns to it: `/timeline#view=all&net=ESPN`,
`/upcoming#day=2026-12-28&sport=Basketball&league=NBA&time=evening`, `/timeline#view=all&q=celtics` for a search, or on
an archived page `/2026/12/28/#tab=timeline&view=all`. Once an Upcoming link's day arrives it opens in that day's Timeline,
and afterwards on its archived page. A sport or league with no games that day falls back to All; a network, time or search
stays, and the list says there's nothing for it.

The share button links a Weekend or filtered list on its archived page, like a shared game, so the link keeps showing
that day. Unfiltered Top, Timeline and Plan link the live page. A share that goes through sends Google Analytics a
`share` event: Content type is what was shared (`game`, or the tab) and Content ID is the link.

`INSTAGRAM_ACCESS_TOKEN` is only the seed: the function refreshes it on each post and keeps
the current token in the private `andytv-watchlist-private` container. After setting a new
seed token, delete `instagram-token.txt` from that container.

Each run saves a JSON summary (events, duration, cost, feed, X/Instagram ids, error) to
`andytv-watchlist-private/runs/`. `GET /api/runs?code=<function key>` shows the latest 60 as a table.
Debug builds never write results to blob storage (editions, run logs, `site.zip`); they log the result instead.

## Processing flow

`AndyTVWatchlistFn` has one timer, an Eastern-hour check, and a Friday condition.
The hour check skips the UTC firing that does not fall at 3 AM Eastern.

`WatchlistPublishingService` carries out each run in this order:

1. `WatchlistResearchService` loads the day's (or weekend's) events; stop if the feeds returned none.
   Otherwise Copilot ranks and enriches them (one retry on a failed session).
2. Build that kind's site edition and save it to private blob storage under its date.
3. Capture each Instagram card, upload them and publish the carousel when configured.
4. Log the X thread and post it when X credentials are present.
