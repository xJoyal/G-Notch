# Voice

> Say it instead of clicking it. No account, no AI, no cost.

Turn on **Settings > Voice > Hey G-Notch**. Then say its name and what to do, in one go or after a short pause:

- “Hey G-Notch, open Chrome”
- “Hi G-Notch” … “new tab”
- “Hey Germu, set a timer for ten minutes”

Germu tilts her head in the notch when she listens. Your words appear in the notch while you say them, and then what she does. After an answer she listens a few seconds longer, without her name. “Never mind” or “thank you” ends it.

| You want | Say |
|---|---|
| Apps, folders, sites | Open Chrome. Close Spotify. Switch to Word. Open downloads. Open YouTube. Open example dot com |
| Tabs and pages | New tab. Close tab. Next tab. Reopen tab. Go back. Refresh. Scroll down. Zoom in |
| Windows | Minimize. Maximize. Close this window. Left half. Switch window. Show desktop |
| Search | Search for cheap flights. Search YouTube for piano. Play lofi on YouTube |
| Write and click | Type good morning. New line. Copy. Paste. Undo. Press control S. Click Send. Show numbers, then: click 3 |
| Sound and light | Volume 30. Louder. Mute. Next song. Pause. Brightness 60. Dark mode |
| Your day | Set a timer for 10 minutes. Remind me to call mom. Note buy milk. Will it rain |
| The PC | Take a screenshot. Lock the PC. Sleep. Shut down |

Most of what the [search bar](control-center.md) does works by voice too. Several things at once are fine: “open Chrome and search for lofi music”. If one part is not understood, none of it is done. Shutting down, restarting, signing out, sleeping and ending an app ask first.

**Listen while sound plays** (with Whisper) is off at first: songs and videos on this PC can't wake it, and it rests while they play.

**Answer aloud** speaks the answers with a voice of Windows.

## Good to know

- It understands English, with the speech recognition that comes with Windows. Nothing is recorded or sent. See [Privacy](privacy.md).
- The microphone stays on while the switch is on. Windows may not show its microphone sign for this; **Settings > Voice > Now** always says whether it is listening. It is deaf while the PC is locked.
- It knows set phrases, it does not chat. Names it can't read as English words may not be heard.
- **Show numbers** puts a number on every button, link and tab of the window in front. “Click 3”, or only “three”, presses it. They go away after that, after 20 seconds, or with “hide numbers”.
- **Click** finds buttons, links and tabs by the words on them, in the window in front. Some apps don't tell Windows what is on their buttons.

---

[← Documentation](README.md)

## Better hearing with Whisper

Press **Get it** in **Settings > Voice** (258 MB, once). G-Notch then fetches [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and two of its speech models, checks them, and keeps them in the folder `whisper` next to `GermuNotch.exe`. With it, G-Notch understands you much better, also when you speak quietly. It runs on this PC only, works only while there is a voice, and leaves the memory again 45 seconds after the last word. Without it, the speech recognition of Windows does the listening.
