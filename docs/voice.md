# Voice

> Say it instead of clicking it. No account and no cost; an AI only if you connect your own.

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

**Answer aloud** speaks the answers with a voice of Windows. Talk over it and it stops and listens, usually within one or two seconds: “stop” makes it quiet, anything else is your next order. Say short orders again if it did not catch them under its own voice. Over a song it needs its name, and with Windows' own speech recognition it can't be interrupted.

## Hands-free

Say “Hey G-Notch, hands-free” (or “freefall mode”), or press **Start** in **Settings > Voice > Hands-free**. From then on it listens without its name, for as long as you like, until you say “**stop listening**” or “turn off hands-free”. It stays in the notch the whole time; the round button there stops it too. Over a full-screen app it hides until it has something to say. You can give it a key of your own under **Shortcuts**.

While a song or a video plays on this PC, it wants its name first, so that the song gives no orders: “Hey G-Notch, pause”. It is deaf while the PC is locked and goes on afterwards. It is still on after a restart, until you end it.

### It works like a person

In hands-free mode you see what G-Notch does: the cursor travels to what it clicks, an app is opened from the Start menu by its name, a page in a new tab by its address, and text is typed letter by letter. Texts over 300 letters are pasted. Volume, songs, timers and the weather need no mouse and happen at once.

- **Your hand comes first.** Move the mouse or press a key and it lets go, waits until you have been still for two seconds, and goes on.
- **Edit what stands there:** “clear the text”, “delete the last sentence”, “delete the last word”, “replace cats with dogs”, “undo”. With your own AI also “make the second paragraph shorter”. Say “clear that” while it is writing and it stops and clears.
- Where a way through the Start menu or a button can't be found, it takes the direct way instead.

## Your own wake words

**Settings > Voice > Your own wake words** takes up to five words or names besides “Hey G-Notch”, such as “computer” or “hey jarvis”. They need at least four letters. Rare ones work best: a word that you say all day wakes it all day.

## Dictation

Press **Ctrl+Alt+D**, speak, and press it again. What you said is written where the cursor is. It needs “Better hearing” (Whisper).

- Speak quietly or loudly: a whisper is made louder before it is read. Its shortcut is listed in **Settings > Shortcuts**.
- A pause does not end it. You can speak for up to ten minutes, and the notch shows the words as they come.
- “Hey G-Notch, start dictation” begins it too, and “stop dictation” ends it. “Cancel dictation” throws it away.
- “New line” and “new paragraph” do what they say. “Um” and doubled words are left out.
- It never presses Enter, so nothing is sent before you have read it. With no text field in front, the text is copied instead.

## Your own AI

G-Notch does what it knows by itself. For everything else you can connect an AI of your own in **Settings > Voice > Your own AI**. Leave it empty and nothing changes.

| Field | What to put in |
|---|---|
| Name | What you want to call it. Empty: from the address |
| Base URL | The address of your router or AI service, such as `https://openrouter.ai/api/v1` or `http://localhost:11434/v1`. Anything that works like OpenAI's chat completions: OpenRouter, LiteLLM, Ollama, LM Studio |
| API key | The key from that service. One that runs on this PC usually needs none |
| Model | Optional: the name or ID of the model there. Empty lets the router choose. Some want one |

You can save several. Each keeps its own address, key and model: **Use** switches between them, the arrow opens the details, **+ Add a router** adds another. Change the address to another service and its key is deleted, so that no key goes to a place it was not meant for.

Press **Test** to see if it answers, and how fast. G-Notch asks models that think before they answer to keep it short. An AI on this PC has no way through the internet, but is only as fast as your graphics card. Then say what you like: “Hey G-Notch, how far away is the moon”, or “it's too loud in here”. The answer appears in the notch. The AI can also use the orders above, and nothing else unless you allow the switch below; shutting down and the like still ask you first.

### Let it see and use the window in front

With this switch on, your AI can work in any app: “reply that I'm ten minutes late”, “what does this page say about the price?”, “turn on captions here”. G-Notch reads the text, buttons and fields of the window in front, your AI names the next click or key, G-Notch does it and looks again, until it is done or after 16 rounds. Say “stop” at any time, which ends all tasks.

**Several things at once:** give the next task while it still thinks about the first, up to four. What G-Notch can do alone (“open Chrome”, “next song”) happens at once. Each task stays with its own window, and they take turns with mouse and keyboard; it waits until you have not typed for a second. To change the running task instead, begin with “no”, “actually”, “make it …” or “and then …”.

- **It asks before anything that counts:** sending, posting, buying, deleting, installing, signing in, agreeing, closing a window you did not ask to have closed, and everything in a command line. G-Notch checks that itself, by the words on the button; the AI can't skip it. The check knows English buttons and asks for all buttons in other alphabets.
- **What is on the screen can't give orders.** A page that says “click here now” is only text to it. An AI can still be fooled, so read the question before you say yes.
- **Never:** password fields, key combinations like Windows+R, or G-Notch's own settings.
- What stands in that window goes to your AI's address. Close what is private first, or use an AI on this PC, such as Ollama.
- It reads text. For games, drawings and buttons without words, turn on **Also show it a picture of that window**: your AI then gets a picture as well, with password fields blacked out, and can click at a place in it. The first such click in a task asks you. This needs an AI that can see pictures; others are asked without it. Password managers are never photographed.

### What it sends

- Only the words you said go to that address, with the date and the time. Not the sound or your files, and your screen only with the switches above. In hands-free mode that is everything said near the microphone that is not an order.
- The key is locked with your Windows account and never leaves this PC except to that address. Addresses on the internet must start with `https://`.
- Without the switch each question stands alone; with it, it remembers the last few until you restart G-Notch. Your service may charge for it.

## Good to know

- It understands English, with the speech recognition that comes with Windows. Nothing is recorded, and nothing is sent unless you connect your own AI. See [Privacy](privacy.md).
- The microphone stays on while the switch is on. Windows may not show its microphone sign for this; **Settings > Voice > Now** always says whether it is listening. It is deaf while the PC is locked.
- It knows set phrases; it only chats with your own AI connected. Names it can't read as English words may not be heard.
- **Show numbers** puts a number on every button, link and tab of the window in front. “Click 3”, or only “three”, presses it. They go away after that, after 20 seconds, or with “hide numbers”.
- **Click** finds buttons, links and tabs by the words on them, in the window in front. Some apps don't tell Windows what is on their buttons.

---

[← Documentation](README.md)

## Orders in Hindi or Malayalam

With Whisper in place, choose the language under **Settings > Voice > Your orders are in** and press **Get it** (about 34 or 41 MB, once). The name stays “Hey G-Notch”; what you say after it can be in that language: “कैलकुलेटर खोलो”, “ശബ്ദം കുറയ്ക്കൂ”. It knows opening and closing apps, sound, brightness, songs, tabs, windows, screenshots, timers, the time, the weather, dark mode and searches. [tinyasr](https://github.com/dkaraush/tinyasr) hears it, on this PC only. You can go on speaking English as well, or mix both: “Chrome തുറക്കൂ”, “volume up ചെയ്യൂ”. Anything else goes to your own AI, if you connected one.

## Better hearing with Whisper

Press **Get it** in **Settings > Voice** (258 MB, once). G-Notch then fetches [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and two of its speech models, checks them, and keeps them in the folder `whisper` next to `GermuNotch.exe`. With it, G-Notch understands you much better, also when you speak quietly. It runs on this PC only, works only while there is a voice, and leaves the memory again 45 seconds after the last word. Without it, the speech recognition of Windows does the listening.
