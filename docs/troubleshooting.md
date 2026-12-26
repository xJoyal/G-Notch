# Troubleshooting

> Common problems and what to do.

| Problem | Try |
|---|---|
| The phone can't open the page | Both on the same Wi-Fi? Firewall rule added? Is the network set to Private in Windows? Some guest and campus networks keep devices apart |
| The phone page stopped working | The PC's address may have changed. Scan the code again |
| No liked mark | Is the Chrome helper **Added and live** in Music and lyrics? Reload the music tab, and check that you are signed in to the music site |
| Stage shows the cover, not the video | The video must play in Chrome with the helper live. It starts a few seconds after you reach the desktop. Copy-protected videos show the cover |
| No frame rate in a game | It is in every notch style but Classic, and needs a DirectX 9 to 12 game in full screen. **FPS** must be on in **Notch > Alerts**. After you allow it, sign out of Windows and in again |
| The phone page says Disconnected | It was disconnected on the PC. Scan the code again |
| The update doesn't install | G-Notch must sit in a folder you may write to, not in Program Files. The end of `germu.log` says why |
| The screen was black, or an app closed by itself | Type `what happened` in the command bar: G-Notch reads Windows' own diary and says what it was and when |
| Settings, notes or lists are gone | G-Notch copies them once a day and keeps the last seven. **Settings > General > Copy of your data > Bring back** opens them. Damaged settings come back by themselves |
| No lyrics, or wrong ones | Not every song has synced lyrics on lrclib.net. Right-click the player in the open notch and try **Other lyrics** |
| Lyrics too early or late | Ctrl + scroll over the line in the notch, up for later |
| The desktop is a plain photo | The page takes about a second to come back. Check that WebView2 is installed |
| Colours look wrong | Choose **Automatic** in Appearance, or pick your colour again |
| The taskbar is gone after a crash | Start G-Notch and turn the dock off |
| A start-up or display problem | Look at the end of `germu.log`. Read it before you share it: it can contain names of songs and files |

## The screen is black, but the dock and snow are there

Usually the graphics driver was reset. Press **Win + Ctrl + Shift + B**. If that does not help, press **Ctrl + Alt + Del** and restart. Afterwards `germu.log` in G-Notch's folder says what lay on the screen at that moment: look for `black screen` or `graphics driver`. It holds names of programs and sizes of windows, no titles.

---

[← Building from source](building.md) &nbsp;|&nbsp; [All pages](README.md)
