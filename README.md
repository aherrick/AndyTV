<img src="https://raw.githubusercontent.com/aherrick/AndyTV/main/AndyTV.png" alt="AndyTV logo" width="128"/>

[![Build](https://github.com/aherrick/AndyTV/actions/workflows/build.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/build.yml)
[![Publish](https://github.com/aherrick/AndyTV/actions/workflows/publish.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/publish.yml)
[![Scan](https://github.com/aherrick/AndyTV/actions/workflows/scan.yml/badge.svg)](https://github.com/aherrick/AndyTV/actions/workflows/scan.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)


**AndyTV** is a lightweight, open-source IPTV player for Windows.

## ✨ Features
- 📡 Plays IPTV streams from an M3U playlist  
- 🖥️ Simple and clean Windows UI  
- ⭐ Create and manage **Favorites** for one-click channel switching  
- 🕑 Remembers your most recently watched channels  
- 🔄 Auto-update support via GitHub Releases  
- 🤖 Spots commercials with your own AI (test mode)  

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

Download the latest installer from the [Releases page](https://github.com/aherrick/AndyTV/releases/latest)  
or directly via:

- 💿 **Installer (recommended):**  
  [Download AndyTV Setup.exe](https://github.com/aherrick/AndyTV/releases/latest/download/com.ajh.AndyTV-win-Setup.exe)

- 📦 **Portable ZIP:**  
  [Download AndyTV Portable.zip](https://github.com/aherrick/AndyTV/releases/latest/download/com.ajh.AndyTV-win-Portable.zip)

## 🖥️ Requirements
- 🪟 Windows 10 or later  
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

AndyTV can ask your own AI whether a channel is showing a commercial. This is a **test mode** for now: it mutes
nothing, and only logs when it would have.

**1. Sign in to an AI** on the PC that runs AndyTV. Either plan works:

- **Claude:** `winget install Anthropic.ClaudeCode`, then `claude auth login`
- **ChatGPT:** `winget install OpenAI.Codex`, then `codex login`

**2. Test it.** Play a channel, open **Menu → Manage → AI Settings** and press **Test**. It says which AI answered, how
long it took and how much of your plan is left.

**3. Turn on Menu → Manage → Commercial Test Mode** and watch as usual. Every 3 seconds the AI gets one small picture
of the channel, and every 5 minutes the log (**Menu → Manage → Logs**) gets one line:

```
[COMMERCIALS] US: FOX NEWS HD, 5:00:00 PM to 5:05:00 PM: 71 show, 26 commercial, 1 unsure, 1.9 s an answer. Would have muted 5:02:11 PM to 5:03:35 PM. Answered by claude-cli (claude-haiku-5-5), 64% of 5-hour and 93% of 7-day left.
```

It's off each time AndyTV starts, so it only uses your plan when you turn it on. Pictures go only to the AI you choose,
and AndyTV deletes its copy after each answer.

**AI Settings** has two boxes. Leave either one blank for its default:

- **AI config** – a [Herrick.AI config](https://github.com/aherrick/Herrick.AI#settings), for any model or provider it
  supports. The default tries Claude first, then ChatGPT, each on a small, cheap model. To keep an API key out of the
  config, write `"${NAME}"` to read it from an environment variable.
- **Prompt** – what the AI is asked about each picture. AndyTV adds the channel's name and how to answer.

## 🔄 Updates

Use **Menu → Manage → Check for Updates** in an installed copy; it downloads the latest full package
and restarts. Delta updates are off: applying one took longer than downloading the full package.

The [publish workflow](.github/workflows/publish.yml) builds each release with `vpk pack` and publishes it
with `vpk upload github` (Velopack's [GitHub flow](https://docs.velopack.io/distributing/github-actions)).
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

## 📱 AndyTV.Maui (Mobile Companion)
`AndyTV.Maui` is a .NET MAUI companion app (in development) for iOS that brings AndyTV-style playlist browsing to mobile.

Planned highlights:
- Browse and filter your IPTV playlists on phone/tablet.
- Quickly launch or hand off channels to your preferred mobile player.
- Share channels/devices with the desktop AndyTV app.

This project is experimental and under active development; APIs and features may change.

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
