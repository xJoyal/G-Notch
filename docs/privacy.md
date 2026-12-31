# Privacy

> What leaves your PC, what stays, and who can reach it.

## What goes online

| What | Where | When |
|---|---|---|
| Daily photos | bing.com | At sign-in or when you press **Next photo**, only with **Wallpaper from G-Notch** on |
| Videos | commons.wikimedia.org and upload.wikimedia.org | Only with live video and no file of your own |
| Weather | open-meteo.com | While the app runs |
| Air quality and UV | air-quality-api.open-meteo.com | With the weather, unless **Air** is off |
| A word you look up | dictionaryapi.dev | Only when you type `define` and a word in the search bar |
| Cities you type | geocoding-api.open-meteo.com | Only if you set a weather city or World weather, or look for a clock of a city Windows does not know |
| Web search | google.com, in your browser | Only when you press "Search the web" |
| The name of your district | bigdatacloud.net | When Windows location is on and your place changes |
| Your sites | The addresses you watch | Every five minutes, only if you add one |
| Reading list | The page you save | Once, for its title |
| Names of cities on the day and night map | geocoding-api.open-meteo.com | Once for each city that G-Notch does not know the place of |
| Page of the day | api.wikimedia.org and Wikimedia's picture servers | Only while it is open |
| References | api.crossref.org for a DOI or a title, openlibrary.org for an ISBN, or the page you paste | Only when you look one up |
| Wallpapers you browse | wallhaven.cc for photos, motionbgs.com for live videos: the kind or the words you type | Only while you browse, at sign-in if you chose a new one each time, and once a day with **A new video every day** (then only a kind such as "space" is asked for) |
| Podcasts | itunes.apple.com for what you search, then the show itself for its episodes and pictures | Only while you use Podcasts |
| Radio | radio-browser.info for the list: what you search for, or your country under **Near you**. Then the station itself | Only while you use Radio |
| Trivia | opentdb.com | When you start a round |
| Bible chapters | biblegateway.com, in your browser | Only when you press **Open it online** in the reading plan |
| News | The feeds you choose (bbci.co.uk at first), api.wikimedia.org | Only while News is open |
| The space station | api.wheretheiss.at: no place of yours is sent | Only while you see the living Earth, once every eight minutes, or when you ask where it is |
| Live scores | site.web.api.espn.com: which sport or league | Only while the list is open, or while you follow a match |
| Speed test | speed.cloudflare.com | Only when you start one |
| Your city | ipwho.is | Only if Windows location is off |
| Song title, artist and length | lrclib.net | Only with lyrics on, and only for songs whose lyrics are not kept on your PC yet, or when you open **Other lyrics** |
| Song title and artist | itunes.apple.com | Only with **Look up the genre** on, once for every song: for the Record room in letters, and in a browser for your month in music |
| Your calendar | The address you paste | Only if you paste one |
| Song and video clips | Spotify's and Apple's picture servers | Only with Stage on and such a clip playing |
| Text you translate | mymemory.translated.net | Only when you press a language |
| Exchange rates | ecb.europa.eu | Only when you convert money, at most twice a day |
| New versions | api.github.com and github.com | When you open Settings > General, at most every 6 hours, or press **Check** |
| Your own AI, for the voice control | The address you type in | Only when you set it up in Settings > Voice, and then only for sentences G-Notch does not know: the words, the date and the time, with your API key. Also the text you dictate, unless **Correct what I dictate** is off. Never the sound. With **Let it see and use the window in front** also the text, buttons and fields of that window, never password fields; with **Also show it a picture of that window** a picture of it, password fields blacked out. In hands-free mode, everything said near the microphone that is not an order |
| Whisper, for better hearing | github.com and huggingface.co | Only when you press **Get it** in Settings > Voice. Your voice is never sent |
| The Hindi or Malayalam speech model | github.com | Only when you press **Get it** beside the language in Settings > Voice. Your voice is never sent |
| Your music server | The address you type, in your browser | Only when you press its button |
| Web widgets | The address you type | Only if you add one |

Lyrics that were found are kept in `data\lyrics` on your PC: one small file for each song and app, with the lines, your shift and your choice, the last 300 songs. The file names are codes, not titles. Delete the folder whenever you like.

**Germu types along** only hears that a key went down on the left or the right side. It never learns which key, and keeps nothing.

Colours from the camera are read on your PC. The camera is on only while that tab, **What colour is it?** or the **Letters mirror** is open, and no picture is saved unless you press **Keep this picture**. The teleprompter listens only when you choose **Voice** and only while it is open; Windows understands the words on your PC, and nothing is recorded or sent. **Hey G-Notch** keeps the microphone open while its switch in Settings > Voice is on (it is off at first). Windows understands the words on your PC; nothing is recorded or kept, nothing is sent unless you connect your own AI, and it is deaf while the PC is locked. A search you ask for opens in your browser, like one you type. The guitar tuner listens with the microphone only while it is open; the sound is worked out on your PC and never kept.

The weather services get your place rounded to two decimals, about a kilometre. Every service sees your IP address, as with any web page. Read aloud, reading text from the screen and prayer times work on your PC.

No accounts, no ads, no tracking.

## What listens on your PC

| Port | For | Who gets in |
|---|---|---|
| 47616 | Phone sharing, off by default | Devices on your network that have the secret code |
| 47617 | The Chrome helper | Browser extensions on this PC only, never websites |
| 47619 | Claude Code, off by default | This PC only, with a secret key; never websites |
| Random | The beat for the desktop page | This PC only, with a secret address |

## What the Chrome helper sees

It runs only on Spotify, YouTube, YouTube Music, Apple Music and SoundCloud. It reads the title and the like button, and with Stage on it passes the picture of the playing video to G-Notch on your own PC. It sends nothing anywhere else.

## What it hears from Claude Code

Only when you turn it on: the folder, your last message, and whether a session is working, done or waiting. It stays in memory, and nothing is sent back to Claude Code.

## What is stored

Everything is in G-Notch's own folder, unless the table says otherwise. The text files in `data` are plain text, so keep no passwords there.

| What | Where |
|---|---|
| Settings, with your calendar's address if you paste one | `data` |
| Tasks, reminders, notes, timetable, big days, quiz cards, shortcuts, saved texts, teleprompter text, workspaces (which apps, where, their open folders), shelf links and recent apps | `data` |
| Focus minutes and their subjects, treats, tasks and quiz rounds, as numbers for each day | `data` |
| Screen time, only if you turn it on, for two weeks | `data` |
| A copy of all of this, one a day, the last seven | `data\copies` |
| Your bookmarks in videos and songs: the title, the time and your words | `data\bookmarks.txt`, the last 1,000. Remove them one by one in the card. Only when you click a found bookmark whose video isn't playing does your browser search YouTube for its title |
| Today's song titles; and for your month in music, each song's title, artist and listening time, for this month and the one before | `data`, in `songs.txt` and `music-2026-12.txt` and so on. Turn **Recap** off to stop counting |
| Lyrics of the last 300 songs | `data\lyrics` |
| Clipboard entries you pin, encrypted by Windows for your account | `data` |
| Your last five songs, with **Stage** on | `lively\recent.js` |
| Your place in the Bible plan and the rosary, and the name on a candle while it burns | `data` |
| Downloaded wallpapers | `wallpapers` |
| The wallpaper and lock screen picture you had before, to give them back | `data` |
| Messages about errors; can contain names of songs and files | `germu.log` |
| Screen recordings | `Videos\G-Notch` |
| Voice notes | `Music\G-Notch` |
| Files from your phone | `Downloads\From phone` |

The rest of the clipboard history stays in memory and is gone when G-Notch closes. One-time codes you copy from the notch and what password managers mark as private are left out of it. The mirror shows the camera and keeps nothing. Recent files and unread notifications in the dock are read from Windows and not stored. The sound of your speakers is measured, never recorded; the microphone is recorded only for a voice note you start.

[How to remove everything](getting-started.md#remove).

---

[← Settings](settings.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [How it works →](how-it-works.md)
