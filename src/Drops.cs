using System;
using System.Collections.Generic;
using System.Linq;

// Limited-time themes. Everyone meets them at another time: in each round of 14 days there is one theme, from a day and hour that only this
// PC's own secret decides. It can be taken for 3 days from the moment it was first shown, so a PC that was off misses nothing.
// Taken ones stay for good; missed ones may come back after 90 days. No server knows anybody: the PC decides alone.
static partial class Drops
{
    internal class Theme_ { public string Id; public DateTime From; }   // From: the day it came out
    internal class State { public string Secret = ""; public int Round = -1; public string Now = ""; public DateTime Until; public HashSet<string> Own = new HashSet<string>(); public Dictionary<string, DateTime> Seen = new Dictionary<string, DateTime>(); }
    internal const int Days = 14, Stay = 3, Back = 90; static readonly DateTime First = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    internal static uint Dice(string secret, string what) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToUInt32(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(secret + "|" + what)), 0); }
    internal static DateTime Due(string secret, int round) { return First.AddDays(round * Days).AddMinutes(Dice(secret, "when" + round) % ((Days - Stay) * 1440)); }
    // a clock that was set back does not make the three days longer
    internal static bool Open(State s, DateTime now) { return s.Now.Length > 0 && !s.Own.Contains(s.Now) && now < s.Until && s.Until - now <= TimeSpan.FromDays(Stay); }

    // the theme that has just arrived, or null: nothing new now. A round or a day ahead of now comes from a clock that was wrong, and doesn't count
    internal static string Look(State s, IEnumerable<Theme_> all, DateTime now)
    {
        int round = (int)Math.Floor((now - First).TotalDays / Days); if (round < 0 || round == s.Round || Open(s, now) || now < Due(s.Secret, round)) return null;
        DateTime last; var can = all.Where(t => t.From <= now && !s.Own.Contains(t.Id) && !(s.Seen.TryGetValue(t.Id, out last) && last <= now && now - last < TimeSpan.FromDays(Back))).OrderBy(t => Dice(s.Secret, t.Id + round)).ToList();
        if (can.Count == 0) return null;   // the round stays open: a theme that comes out tomorrow can still arrive
        s.Round = round; s.Now = can[0].Id; s.Until = now.AddDays(Stay); s.Seen[s.Now] = now; return s.Now;
    }

    internal static void Test(Action<string, bool> check)
    {
        var all = "abcdef".Select(c => new Theme_ { Id = c.ToString(), From = First }).ToList(); var firsts = new HashSet<string>(); var when = new HashSet<DateTime>(); bool twice = false, short_ = false, early = false;
        for (int p = 0; p < 40; p++)
        {
            var s = new State { Secret = "pc" + p }; var got = new List<Tuple<string, DateTime>>();
            for (int h = 0; h < 24 * 200; h += 3)
            {
                var now = First.AddHours(h); string id = Look(s, all, now); if (id == null) continue; if (got.Count == 0) { firsts.Add(id); when.Add(now); }
                if (got.Any(g => g.Item1 == id && now - g.Item2 < TimeSpan.FromDays(Back))) early = true; if (s.Own.Contains(id)) twice = true;
                if (!Open(s, now.AddDays(Stay).AddMinutes(-1)) || Open(s, now.AddDays(Stay)) || Open(s, now.AddDays(-1))) short_ = true;
                got.Add(Tuple.Create(id, now)); if (p % 2 == 0) s.Own.Add(id);
            }
            if (got.Count < 6 || p % 2 == 0 && got.Count != 6) twice = true;
        }
        check("drops: people meet different themes at different times (" + firsts.Count + ", " + when.Count + ")", firsts.Count == 6 && when.Count > 25);
        check("drops: a theme you own never comes again, a missed one only after 90 days", !twice && !early);
        check("drops: three days from the first look, not longer with the clock set back", !short_);
        var off = new State { Secret = "off" }; check("drops: a PC that was off still gets its three days", Look(off, all, First.AddDays(Days * 3 - .1)) != null && Open(off, First.AddDays(Days * 3 + 2)));
        var wrong = new State { Secret = "wrong" }; bool ahead = Look(wrong, all, First.AddDays(Days * 200 - .1)) != null; foreach (var t in all) wrong.Seen[t.Id] = First.AddDays(Days * 200); check("drops: a clock that was years ahead doesn't keep the themes away", ahead && Look(wrong, all, First.AddDays(Days - .1)) != null && Look(wrong, all, First.AddDays(Days - .05)) == null);
    }
}
