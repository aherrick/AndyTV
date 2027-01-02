<img src="https://raw.githubusercontent.com/aherrick/AndyTV/main/AndyTV.png" alt="AndyTV logo" width="128"/>

[![Build](https://github.com/aherrick/AndyTV/actions/workflows/build.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/build.yml)
[![Publish](https://github.com/aherrick/AndyTV/actions/workflows/publish.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/publish.yml)
[![Scan](https://github.com/aherrick/AndyTV/actions/workflows/scan.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/scan.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)


**AndyTV** is a lightweight, open-source IPTV player for Windows, with an app for iPhone and iPad.

## ✨ Features
- 📡 Plays IPTV streams from an M3U playlist  
- 🖥️ Simple and clean Windows UI  
- ⭐ Create and manage **Favorites** for one-click channel switching  
- 🕑 Remembers your most recently watched channels  
- 🔄 Auto-update support via GitHub Releases  
- 🤖 Mutes commercials with your own AI  

> ⚠️ **Note:** AndyTV does **not** include or ship with any IPTV channels or playlists.  
> You must provide your own M3U playlist — either a remote URL from your IPTV provider or a local `.m3u` file.

## 🖱️ Quick controls
- **Left mouse:** click and hold for **1 second** → switch to **previous channel**
- **Middle mouse:** click → **Mute / Unmute**
- **Right mouse:** click → open **Menu**; click and hold for **5 seconds** → **exit**
- **Double-click:** toggle **fullscreen**, returning the window to where it was; a borderless side-by-side half gets its border back in the same half
- **Esc:** leave **fullscreen**; when windowed, **exit**
- **Scroll wheel:** cycle through **recent channels**, one per turn of the wheel
- **Menu → New Window:** launch a second instance snapped side-by-side: bordered halves with the taskbar showing, or borderless halves when fullscreen

## 📥 Download

### iPhone and iPad

<a href="https://apps.apple.com/us/app/andytv-iptv-player/id1638615402"><img src="app-store.svg" alt="Download on the App Store" height="60"/></a>

### Windows

Download the latest installer from the [Releases page](https://github.com/aherrick/AndyTV/releases/latest)  
or directly via:

- 💿 **Installer (recommended):**  
  [Download AndyTV Setup.exe](https://github.com/aherrick/AndyTV/releases/latest/download/com.ajh.AndyTV-win-Setup.exe)

- 📦 **Portable ZIP:**  
  [Download AndyTV Portable.zip](https://github.com/aherrick/AndyTV/releases/latest/download/com.ajh.AndyTV-win-Portable.zip)

## 🖥️ Requirements
- 🪟 Windows 10 or later, or 📱 iOS 15 or later  
- 📋 An M3U playlist — either a remote URL or a local file

## 📺 Playlist configuration

Use **Menu → Manage → Playlists** in the app to control how playlists show up in the menu.

The **Source** field accepts either an HTTP URL or a local file path:

```
https://provider.example.com/playlist.m3u
C:\Users\Andy\Playlists\tv.m3u
```

- **Enabled** – uncheck to skip loading the playlist entirely (menus, search, guide) while keeping its settings.
- **ShowInMenu** – whether this playlist's full channel list appears in the CHANNELS menu.
- **GroupByFirstChar** – group channels under A/B/C… based on their name.
- **SmartGroup** – group feeds of the same channel or league together, largest groups first. Overrides GroupByFirstChar.
- **NameFind / NameReplace** – optional regex pair applied to each channel title (for example, strip prefixes like `HD :` or remove `S01E01` when grouping episodic channels).

## 🤖 AI Settings

AndyTV can mute commercials. Every few seconds your own AI looks at a small picture of the channel, and while it sees a
commercial, the sound is off.

**1. Sign in to an AI** on the PC that runs AndyTV. Either plan works:

- **Claude:** `winget install Anthropic.ClaudeCode`, then `claude auth login`
- **ChatGPT:** `winget install OpenAI.Codex`, then `codex login`

**2. Pick a model** in **Menu → Manage → Commercial AI**:

| Model | Good to know |
| --- | --- |
| **Claude Haiku** (default) | Answers in about a second and uses the least of your plan |
| **Claude Sonnet** | Just as fast and makes slightly fewer mistakes, but uses almost 20 times as much of your plan |
| **ChatGPT Luna** | About 3 seconds an answer, so it mutes and unmutes later than Claude |
| **ChatGPT Terra** | The same, with a bigger model |

Each one uses the effort level that did best in tests, so there's nothing else to set. When a model can't answer, such as
when its plan is used up, the one of the same size on your other plan does.

**3. Turn on Menu → Manage → Mute Commercials** and watch as usual. A message says which model is watching.

- It mutes after three answers in a row that say commercial, and unmutes after about 3 seconds of the show, so one wrong
  answer changes nothing. With Claude that's usually 5 to 10 seconds into a break, and about as long after it.
- Some ads look just like a show, such as a movie trailer. So before it unmutes, it also looks for the channel's own logo,
  banner or score, which ads don't have. Without one, it takes 15 seconds of the show to unmute. On a channel that has none,
  that's only the first time.
- A break that outlasts one ad is rarely over before 2 minutes, so from 30 seconds in until then it takes 10 seconds of the
  show to unmute, even with the logo.
- A promo for the channel's own shows can still slip through, as it often has the logo too.
- It checks every 2 seconds during a show, every 3 seconds during a break, and every second when something may be changing.
- **Mute** is your own and works apart from this. What you mute stays muted, after a break too, and nothing is sent to the
  AI until you unmute it.
- When you unmute, it checks right away. If a commercial is on, it's muted again, usually within 3 seconds. To hear the
  ads, turn Mute Commercials off.
- If the AI stops answering, the sound comes back after 20 seconds.
- Each window has its own, and it's off each time AndyTV starts, so it only uses your plan when you turn it on.
- Pictures go only to the AI you choose, and AndyTV deletes its copy after each answer.

The log (**Menu → Manage → Logs**) notes every mute and unmute, yours too, and every 5 minutes how it's going since the
channel came on:

```
[COMMERCIALS] Muted US: ESPN HD at 5:02:11 PM
[COMMERCIALS] Unmuted US: ESPN HD at 5:04:35 PM, after 2 min 24 s
[COMMERCIALS] US: ESPN HD, 5:00:00 PM to 5:05:00 PM: 127 answered (76 show, 49 commercial, 2 unsure), 0 failed, 1.1 s an answer. Muted once, for 2 min 24 s. Answered by claude-cli (claude-haiku-5-5), 64% of 5-hour and 93% of 7-day left.
```

**Usage**, in the **Commercial AI** menu, adds up the last 7 days for each model: how long it was on, how many checks it
made, what those cost at API prices, and about how much of a week on Claude Max 20x that is. An hour of TV comes to about
$0.26 (0.01%) with Claude Haiku and $4.80 (0.2%) with Claude Sonnet. On a plan you don't pay those dollars. Codex doesn't say
what a check costs, so ChatGPT's rows only have the time and the checks.

**AI Settings**, at the end of the same menu, has a **Test** button and two boxes. **Test** says which AI
answered, how long it took and how much of your plan is left. Clear a box to get its default back.

- **AI config** – what the model you picked uses. Change it to use any model or provider a
  [Herrick.AI config](https://github.com/aherrick/Herrick.AI#settings) supports, and it's in the menu as **Your Own
  Config**. To keep an API key out of it, write `"${NAME}"` to read it from an environment variable.
- **Prompt** – what the AI is asked about each picture. AndyTV adds the channel's name, what the AI said about the last
  picture, and how to answer.

## 🚀 Run at Startup

**Menu → Manage → Run at Startup** starts AndyTV when you sign in to Windows. Windows itself waits 10 seconds or more before
it starts its startup apps, so AndyTV also adds a task to the Task Scheduler that starts it sooner. Turning it off removes
both, and turning AndyTV off under Windows' own startup apps works too.

## 🔄 Updates

Use **Menu → Manage → Check for Updates** in an installed copy; it downloads the latest full package
and restarts. Delta updates are off: applying one took longer than downloading the full package.

The [publish workflow](.github/workflows/publish.yml) builds each release with `vpk pack` and publishes it
with `vpk upload github` (Velopack's [GitHub flow](https://docs.velopack.io/distributing/github-actions)).
Before that it makes the list of VLC's plugins, so that the first start after an update is a quick one, and leaves out the
Guide's unused themes.
Update details are in `%LocalAppData%\velopack\velopack_com.ajh.AndyTV.log`.

## 🤝 Contributing
Contributions, issues, and feature requests are welcome!  
Feel free to check out the [issues page](../../issues) to get started.  

If you’d like to add new features, improve the UI, or just fix a typo, PRs are always appreciated.  

## 📚 Tech Stack
AndyTV is built with a modern .NET toolchain and a few carefully chosen libraries:

- ⚡ **.NET 11 / C# 15** — modern performance and language features
- 🖼️ **WinForms** — classic, lightweight Windows desktop UI  
- 🎵 **LibVLCSharp** — handles reliable media playback  
- 🤖 **Herrick.AI** — asks the AI plan or model you already have  
- 📦 **Velopack** — simple auto-updates & packaging  
- 🗂️ **System.Text.Json** — lightweight and fast JSON handling  
- 🛠️ **GitHub Actions** — CI/CD for build, test, and publish workflows  

## 📱 AndyTV.Maui (iPhone and iPad)
`AndyTV.Maui` is the .NET MAUI app that's [on the App Store](https://apps.apple.com/us/app/andytv-iptv-player/id1638615402).

- Search all your playlists at once, or browse them one at a time
- Star your favorites, and find the last five channels you played at the top of the list
- On an iPhone, lock the screen horizontal or vertical while you watch, or let it turn with the phone
- Keep listening when you switch apps, or send the sound to an AirPlay speaker
- On a slow connection, let your Windows PC shrink the stream first: see [Local Streaming Server](#-local-streaming-server-local)

There are pictures at [andrewherrick.com/andytv](https://andrewherrick.com/andytv/), and help on its [support page](https://andrewherrick.com/andytv/support/).

## 🏆 AndyTV.Watchlist (Daily Sports Guide)
`AndyTV.Watchlist` is an Azure Functions app that builds a daily sports watch guide and publishes it to [andytv.today](https://andytv.today), Instagram, and X. It pulls schedules from ESPN (baseball, football, hockey, basketball, soccer, UFC, racing, golf, and tennis), then uses AI research to rank the best matchups and build a viewing plan.

Every day the guide includes:
- 📺 Ranked sports to watch today
- ⏰ A chronological timeline, plus the full schedule of every event
- ⭐ Top picks and an AI watch plan
- 🎨 AI illustrations of the No. 1 game and the plan

On Fridays it also publishes a **Weekend** edition covering Saturday and Sunday, with its own ranked list, timeline, and full schedule.

Follow the guide at [andytv.today](https://andytv.today) or [@AndyTVWatchlist on X](https://x.com/AndyTVWatchlist).

## 🌐 AndyTV.Web (Browser Player)
`AndyTV.Web` is a Blazor WebAssembly app that lets you watch IPTV streams directly in your browser — no downloads required.

**Try it out:** [https://zealous-cliff-09881570f.3.azurestaticapps.net/](https://zealous-cliff-09881570f.3.azurestaticapps.net/)

**Highlights**
- Add and manage M3U playlists (stored in browser local storage)
- Search/filter channels with type-ahead
- Video.js player with HLS support
- Works on any device with a modern browser

**Run locally**
```powershell
cd AndyTV.Web
dotnet run
```

## 📡 Local Streaming Server (`local/`)

The `local/` folder contains a lightweight Python streaming server that transcodes IPTV streams into HLS on a local PC. The mobile app (AndyTV.Maui) connects to it over [Tailscale](https://tailscale.com/) to play streams that would otherwise be too heavy for a phone.

**How it works:**
1. `start-all.bat` launches the server on port **5050**
2. The mobile app plays `http://{tailscale-ip}:5050/live.m3u8?session={id}&quality={level}&url={stream}` directly in VLC, with a new session id on every play
3. The first fetch for a new session kills any previous transcode and starts a fresh FFmpeg HLS transcode, answering once the playlist is ready
4. Later fetches for that session return the current playlist; segments are served from `/{id}/`
5. The server kills the transcode once nothing has fetched the playlist for 30s

**Quality presets:** 240p, 320p (default), 480p, 576p, 720p

**Setup:**
```powershell
cd local
start-all.bat
```
FFmpeg is downloaded automatically on first run if not already present.

**Mobile app configuration:**
In AndyTV.Maui Settings, set the **Local Streaming** server URL to your PC's Tailscale IP (e.g. `http://100.x.x.x:5050`). Whenever Tailscale is connected on the phone, playback goes through the server; with Tailscale off, channels play directly.

**Requirements:**
- Windows PC on the same Tailscale network as your phone
- Python 3.x
- Tailscale installed on both PC and phone


## 📜 License
This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

---

[![Visitors](https://api.visitorbadge.io/api/VisitorHit?user=aherrick&repo=AndyTV&label=VISITORS&labelColor=%23222222&countColor=%23007ec6)](https://visitorbadge.io/status?path=https%3A%2F%2Fgithub.com%2Faherrick%2FAndyTV)  

Made with ❤️ for the Windows community.
