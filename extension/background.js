// Carries messages between player.js (in the music tab) and G-Notch on this PC, and tells G-Notch once a minute that the helper is here.
const post = (path, data) => fetch('http://127.0.0.1:47617/' + path, { method: 'POST', body: JSON.stringify(data) }).then(r => r.ok ? r.json() : null).catch(() => null);   // null: G-Notch isn't running
// YouTube picks a quality for the size of its tab, too soft for a whole desktop: ask for one that is sharp at the size it is shown, never more, for every
// line more is held in memory. need 0: the desktop no longer shows it, YouTube chooses again. Runs in YouTube's own page, where its player is.
async function best(need) {
  const p = document.getElementById('movie_player'); if (!p || !p.setPlaybackQualityRange) return { said: '', raised: false };
  if (!need) { p.setPlaybackQualityRange('auto', 'auto'); return { said: '', raised: false }; }
  // -1: nobody sees the picture, only the sound is wanted: the smallest one (the sound stays the best there is). -2: seen again, back to what you had chosen
  if (need === -1) { const l = p.getAvailableQualityLevels().filter(x => x !== 'auto'); if (l.length < 2) return null; window.gnHad = p.getPreferredQuality ? p.getPreferredQuality() : 'auto'; p.setPlaybackQualityRange(l[l.length - 1], l[l.length - 1]); return { said: 'small while hidden', raised: false }; }
  if (need === -2) { const had = window.gnHad || 'auto'; p.setPlaybackQualityRange(had, had); return { said: '', raised: false }; }
  const lines = { highres: 4320, hd2880: 2880, hd2160: 2160, hd1440: 1440, hd1080: 1080, hd720: 720, large: 480, medium: 360, small: 240, tiny: 144 }, all = p.getAvailableQualityLevels().filter(x => lines[x]), was = p.getPlaybackQuality();   // best first
  const want = [...all].reverse().find(x => lines[x] >= need) || all[0]; if (!want || (lines[was] || 0) >= lines[want]) return { said: was + ' stays', raised: false };
  p.setPlaybackQualityRange(want, want); await new Promise(r => setTimeout(r, 5000)); return { said: was + ' to ' + p.getPlaybackQuality() + ' of ' + all[0], raised: true };
}
chrome.runtime.onMessage.addListener((m, sender, reply) => {
  if (m.to === 'quality') { chrome.scripting.executeScript({ target: { tabId: sender.tab.id }, world: 'MAIN', func: best, args: [m.data.need || 0] }).then(r => reply(r[0].result), () => reply(null)); return true; }
  post(m.to, m.data).then(reply); return true;
});

const me = chrome.runtime.getManifest();
async function hello() {
  const r = await post('hello', { version: me.version });
  if (r && r.update) chrome.runtime.reload();   // G-Notch was updated and the folder holds a newer helper: load it
}
chrome.alarms.create('hello', { periodInMinutes: 1 });
chrome.alarms.onAlarm.addListener(hello);
chrome.runtime.onStartup.addListener(hello);
chrome.runtime.onInstalled.addListener(async () => {
  hello();
  // music tabs that were open already: no need to reload them
  for (const t of await chrome.tabs.query({ url: me.content_scripts[0].matches })) chrome.scripting.executeScript({ target: { tabId: t.id }, files: ['player.js'] }).catch(() => {});
});
