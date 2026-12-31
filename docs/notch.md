# The notch

> One island at the top of the screen, in eleven styles, each with its own dock.

![Notch settings](images/settings-notch.webp)

## At a glance

| Style | What it is |
|---|---|
| **Classic** | Germu the dog, your song, timer and battery in a pill; one panel with everything when it opens |
| **Minimal** | A smaller shape that springs from size to size, with one page at a time |
| **Horizon** | Clear glass hanging from the edge, a long row of thin icons and a dashboard |
| **Droplet** | A black drop that wobbles as it stretches, and splits off a second drop for the song or timer |
| **Nook** | A wide panel that rolls down, with a tray for files beside every page |
| **Pulse** | A thin notch whose edge glows and beats with the music |
| **Cards** | A front page of cards: your song, a living sky, the month in dots, your week. Drag a card onto another to swap them, right-click for more cards (PC, tasks, timer, world clocks, devices, countdown, water, your photo) or to hide one. Horizon can show them on its front page too |
| **Tide** | A glass tank: the water stands as high as your battery, splashes when the notch opens and makes waves with the music |
| **Origami** | Folded paper that opens flap by flap; a paper plane leaves with every message |
| **Eclipse** | A black moon with a burning edge that flares with the music; the bead on it is how far your song is |
| **Ferro** | Liquid metal that grows spikes to the beat |

Choose in **Settings > Notch > Style > Change**. They hang from the edge or float (Droplet always floats), in four sizes (**Settings > Notch**) and 11 surfaces (**Settings > Appearance**).

## Open it

Rest the cursor on it, or click it. How long you must rest is set by **Opens after** (0 to 6 seconds, 2 at first). While an app is in front, clicks pass through the closed notch to the app below; rest on it for a second and it becomes solid.

## Classic

- **Playing:** cover, title, liked mark, synced lyric line, progress, volume, previous, play and next.
- **Quiet:** date, clock, weather and battery.
- **Quick tiles:** start a focus round, count a glass of water, disconnect a phone.
- **Buttons:** widgets, tasks, timer, clipboard, shelf, tools, background apps, Control Center.
- **Germu:** a line of light with two ears. She acts by herself, looks towards your cursor, turns gold when you point at her, sleeps with hanging ears at night and is green while charging.
- **Let her out:** she peeks over your windows and in from the edges now and then. Click her, and she is happy. **Type along** gives her a keyboard and a mouse: she presses the keys you press, each jumps up as a small cap, and she moves and clicks her mouse with yours. She sits opposite you, so keyboard and mouse are seen from her side; **Her mouse** puts it in her right or left paw. Left alone she does what dogs do: yawn, stretch, shake herself, pant, scratch her ear, sniff, tilt her head, lick a paw, bark without a sound, wave, play with a ball or watch a butterfly, and after a while she lays her head down and sleeps. While a song plays she puts on headphones and nods with the bass. Ask for a trick in the command bar: `germu wave`, `germu ball`, `germu shake` and so on. In password fields the caps carry a paw print, and so they do for everyone who sees your screen through a share or a recording.

## Minimal

Scroll over the open notch, or click an icon, to change page.

| Page | Shows |
|---|---|
| Music | The song in the colours of its cover, a line that waves while it plays, liked mark, lyrics drawer |
| Timer | Focus, stopwatch, and a ruler you drag to any minute up to 180 |
| Quick | Volume, brightness, Wi-Fi, Bluetooth, phone sharing |
| Notifications | The latest ones, click to open |
| Call | Time on the microphone, and one mute button for every app |
| Phone | The code to connect your phone, the phones that are connected, and Germu: asleep while sharing is off, curious while she waits, pleased when a phone or a file arrives |
| More | All the other panels |

In a full-screen game it becomes a thin strip with processor, graphics, memory and time.

### Frame rate

In the first full-screen game the notch asks **Count this game's frames per second?** Click **Allow**, or tap **FPS** in **Notch > Alerts**. The strip and the question are in every style but Classic. Windows shows other programs' frame rate only to administrators and to its **Performance Log Users** group, so it asks you to confirm; your account joins that group, and after you sign out and in once, the strip shows FPS. It needs a DirectX 9 to 12 game. Nothing is put into the game: G-Notch counts the pictures Windows reports.

## Horizon, Droplet, Nook and Pulse

They have the same pages as Minimal. What is different:

- **Horizon:** frosted glass that takes the brightness of what is behind it when it opens, so its text is always readable. A dashboard with the date, weather, processor, graphics, memory, network speed and tasks; the bell in the middle opens your notifications. Every panel has its own icon in the row.
- **Droplet:** the small drop shows how far the song or timer is. Click it to pause.
- **Nook:** drop files on it at any time. Drag them out of the tray again, or click the tray for the whole shelf.
- **Pulse:** two lights run up its edge when it opens or changes page.

## Tide, Origami, Eclipse and Ferro

They have the same pages too, and move only while something happens; at rest they stand still and cost nothing.

- **Tide:** the water is blue, green while charging, and red when the battery is nearly empty.
- **Origami:** the folded corners show the back of the paper, in your colour.
- **Eclipse** and **Ferro** dance to the sound of the PC. On a light surface Ferro turns into quicksilver.

## What shows where

Click **What shows where**, **Extras** or **Alerts** to open it; they are folded until then. In **Notch > What shows where** you decide what the closed notch shows: time, date, weather, battery, Wi-Fi, volume, notifications and headphones. With Horizon, each of them can go in the dock bar instead, or in both.

## Drag to arrange

Drag a window up to the notch and it opens into layouts: halves, two thirds, thirds and quarters. A soft pane shows where the window will land; let go and it glides there. Windows' own bar in the same spot is off meanwhile and comes back when you turn this off with **Arrange** in **Notch > Extras**.

Windows of programs that run as administrator can't be moved this way.

## Park a window

Right-click a window's dock icon or preview and choose **Park in the notch**, or drag it up and drop it on **Park** beside the layouts. It leaves the dock and Alt+Tab, and a small picture waits in the notch; click it to bring the window back. Parked windows return when G-Notch closes or starts again. Programs that run as administrator, Store apps and full-screen apps can't be parked.

## Claude Code

Turn on **Claude** in **Notch > Alerts** (it is there when Claude Code is installed) and the notch shows when [Claude Code](https://claude.com/claude-code) is working, is done or needs an answer. **Tools > Claude Code** lists every session.

- The switch adds a few lines (hooks) to Claude Code's settings file, `~/.claude/settings.json`, and takes them out again when you turn it off. A copy of the file from before stays in G-Notch's `data` folder.
- It works in sessions you start after turning it on.
- A session you stop with Esc can show as working for up to 15 minutes.

## Extras

Tap them on or off in **Notch > Extras**.

| Extra | What it does |
|---|---|
| **Arrange** | Drag a window up to the notch and let go on a layout |
| **Switcher** | Alt+Tab shows live pictures of your windows under the notch. While an administrator window is in front, Windows' own switcher opens instead |
| **Park** | Put a window away in the notch. Off, all parked windows come back |
| **Sky** | The weather outside moves behind the closed notch; it rests while you are away, and on battery with less animation |
| **Recap** | At 9 PM, a card with your day. Its **Your music** button, or `my music` in the command bar, shows your month in music: hours, top songs and artists |
| **Dot** | A dot in your colour next to Germu, in Classic |
| **Floating** | The notch stands free of the edge; Droplet always does |
| **Private** | The notch, the dock and their panels are left out of screen shares, screenshots and recordings |
| **Shake** | Shake files while you drag them and the shelf opens under the cursor |

**Private**, **Shake** and **Floating** are off at first.

## Keep a message

Flick a card in the notch to the side and it waits beside the notch as a bubble. Click it to have the card back, right-click it to burst it.

## Alerts

Tap them on or off in **Notch > Alerts**. Point at one to see what it does.

| Alert | Shows |
|---|---|
| **Volume** | Volume, brightness, battery and microphone, in place of Windows' own pop-up |
| **Messages** | Windows notifications |
| **Codes** | A **Copy** button for a one-time code in a notification. The code is not kept in the clipboard history |
| **Meetings** | Your calendar and your [timetable](focus-and-reminders.md#timetable) |
| **Breaks** | Rest for your eyes and legs. Off at first |
| **Air** | A card on a morning with bad air or strong sun |
| **Downloads** | How much has arrived, and a card when it is done |
| **Earbuds** | The battery of Bluetooth headphones |
| **Devices** | Caps Lock and Num Lock, typing language, energy saver, low batteries of mouse, keyboard, controller or headphones, and USB drives with **Eject** |
| **Desktops** | Virtual desktops slide past when you switch |
| **Scripts** | The progress of your own scripts |
| **Privacy** | A green dot while an app uses the camera, an orange one for the microphone |
| **Calls**, **Games**, **FPS** | Call time with a mute button, and the game strip. In every style but Classic |
| **Claude** | Claude Code, see above. Off at first |

**Messages stay** sets how long a card is there.

### Your own scripts

A script can show its progress in the notch:

```powershell
.\GermuNotch.exe --show "Backup" --progress 40 --text "42 of 70 files"
.\GermuNotch.exe --show "Backup" --done
```

Up to three show at a time. One that says nothing for ten minutes goes away.

## Good to know

- While Windows notifications are on, G-Notch turns on Do not disturb so nothing pops up twice. Turning the app off turns it back.
- Browsers don't share a download's full size, so the notch shows how much has arrived, not a percentage.

## On battery

**Settings > Notch > On battery**: **Full animation** moves everything as with the charger, without any restriction. **Less** has plain fades instead of springs, about half as many pictures on the desktop, and no snow unless you picked it, until you plug in again. `battery animations` in the command bar switches it.

## Right-click

**At rest** and **Over full-screen apps** in **Settings > Notch** do the same as this menu. Right-click the notch to hide it, to keep it out of full-screen apps, or to make it a thin line over full-screen and maximized ones. A hidden notch comes back while the cursor rests at the top edge. Over an app, rest the cursor on the notch for a second first: until then clicks go through to the app.

---

[← Setup](setup.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [The dock →](dock.md)
