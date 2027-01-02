using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Windows.Devices.Geolocation;

// Open-Meteo (free, no key). Location: Windows location if allowed, named by bigdatacloud.net; else the city of your IP (ipwho.is), which can be a district away.
static class Weather
{
    public static double Temp = double.NaN, Max, Min;
    public static int Code;
    public static string City = ""; public static double Lat = double.NaN, Lon, Utc;   // Utc: hours that place's clock is ahead of UTC
    static string chosen = "", named = "";   // named: the coordinates City was looked up for
    public static List<Tuple<DateTime, int, double, double>> Days = new List<Tuple<DateTime, int, double, double>>();
    public static event Action Changed;
    static DateTime fetched = DateTime.MinValue;
    static bool busy;

    public static string Summary()
    {
        if (double.IsNaN(Temp)) return "";
        return Describe(Code) + " " + Math.Round(Temp) + "°" + (City.Length > 0 ? " · " + City : "");
    }

    public static void RefreshIfOld()
    {
        if (double.IsNaN(Lat)) Known(); if (busy || Settings.Get("weather.city", "") == chosen && DateTime.Now - fetched < TimeSpan.FromMinutes(30)) return;
        busy = true;
        Fetch().ContinueWith(t => { busy = false; if (t.Exception != null) App.Log("weather failed: " + t.Exception.InnerException.Message); });
    }

    // the place of last time, so prayer times are there without internet
    internal static void Known()
    {
        var p = Settings.Get("weather.at", "").Split(' '); double a, b, c; var n = System.Globalization.NumberStyles.Float; var i = System.Globalization.CultureInfo.InvariantCulture;
        if (p.Length == 3 && double.TryParse(p[0], n, i, out a) && double.TryParse(p[1], n, i, out b) && double.TryParse(p[2], n, i, out c)) { Lat = a; Lon = b; Utc = c; }
    }

    static async Task Fetch()
    {
        double lat = double.NaN, lon = double.NaN; string city = "", mine = Settings.Get("weather.city", "");
        if (mine.Length > 0) using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) }) { var p = await World.Find(http, mine); if (p != null) { lat = p.Lat; lon = p.Lon; city = p.Name; } }
        if (city.Length == 0) try
        {
            if (await WinRt.Run(Geolocator.RequestAccessAsync()) == GeolocationAccessStatus.Allowed)
            {
                var pos = await WinRt.Run(new Geolocator().GetGeopositionAsync(TimeSpan.FromHours(1), TimeSpan.FromSeconds(10)));
                lat = pos.Coordinate.Point.Position.Latitude; lon = pos.Coordinate.Point.Position.Longitude;
            }
        }
        catch (Exception) { }   // location off or timed out: fall back to IP
        if (city.Length == 0 && double.IsNaN(lat) && named.Length > 0 && chosen == mine) { lat = Lat; lon = Lon; }   // no answer this time: where Windows last said you are beats the IP
        string here = city.Length > 0 || double.IsNaN(lat) ? "" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "latitude={0:F2}&longitude={1:F2}", lat, lon);
        var js = new JavaScriptSerializer();
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
        {
            if (here.Length > 0)
            {
                if (here == named) city = City;
                else try { city = District(js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync("https://api.bigdatacloud.net/data/reverse-geocode-client?localityLanguage=en&" + here))); }
                catch (Exception e) { App.Log("place name: " + e.Message); }   // no name is better than a wrong one; asked again next time
            }
            else if (city.Length == 0)
            {
                var ip = js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync("https://ipwho.is/?fields=city,latitude,longitude"));
                city = ip.ContainsKey("city") ? (string)ip["city"] : "";
                lat = Convert.ToDouble(ip["latitude"]); lon = Convert.ToDouble(ip["longitude"]);
            }
            string url = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,uv_index_max&minutely_15=precipitation&forecast_minutely_15=16&timezone=auto&forecast_days=5", lat, lon);
            var w = js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync(url));
            var cur = (Dictionary<string, object>)w["current"];
            var daily = (Dictionary<string, object>)w["daily"];
            var days = Read(daily);
            App.UI.BeginInvoke(new Action(() =>
            {
                Temp = Convert.ToDouble(cur["temperature_2m"]); Code = Convert.ToInt32(cur["weather_code"]);
                City = city; chosen = mine; named = city.Length > 0 ? here : "";
                Lat = lat; Lon = lon; Utc = Convert.ToDouble(w["utc_offset_seconds"]) / 3600; string at = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F2} {1:F2} {2}", lat, lon, Utc); if (at != Settings.Get("weather.at", "")) Settings.Set("weather.at", at);
                Air.UvMax = Air.Most(daily); Days = days; if (days.Count > 0) { Max = days[0].Item3; Min = days[0].Item4; }
                fetched = DateTime.Now; RainSoon.Read(w);
                Changed.Each();
            }));
            await Air.Fetch(http, lat, lon, () => { Changed.Each(); });
        }
    }

    // The district where a country has them (India), else the city.
    internal static string District(Dictionary<string, object> r)
    {
        object info, list; var parts = r.TryGetValue("localityInfo", out info) && ((Dictionary<string, object>)info).TryGetValue("administrative", out list) ? (ArrayList)list : new ArrayList();
        foreach (Dictionary<string, object> a in parts) { string n = a["name"] as string; if (Convert.ToInt32(a["adminLevel"]) == 5 && n != null && n.EndsWith(" district")) return n.Substring(0, n.Length - 9); }
        foreach (var k in new[] { "city", "locality", "principalSubdivision" }) { object v; if (r.TryGetValue(k, out v) && !string.IsNullOrEmpty(v as string)) return (string)v; }
        return "";
    }

    internal static List<Tuple<DateTime, int, double, double>> Read(Dictionary<string, object> daily)   // day, sky, warmest, coldest
    {
        Func<string, object[]> l = k => ((IEnumerable)daily[k]).Cast<object>().ToArray(); object[] c = l("weather_code"), hi = l("temperature_2m_max"), lo = l("temperature_2m_min");
        return l("time").Select((t, i) => Tuple.Create(DateTime.Parse((string)t, System.Globalization.CultureInfo.InvariantCulture), Convert.ToInt32(c[i]), Convert.ToDouble(hi[i]), Convert.ToDouble(lo[i]))).ToList();
    }
    // "weather tomorrow", "will it rain on Friday": a day of the forecast that is already here
    internal const string Day_ = "(today|tomorrow|(?:mon|tues|wednes|thurs|fri|satur|sun)day)"; static readonly System.Text.RegularExpressions.Regex Ask = new System.Text.RegularExpressions.Regex(
        "^(?:(?:what(?:'?s| is| will)|how(?:'?s| is| will)) )?(?:the )?weather(?: be)?(?: like)?(?: for| on| this)? " + Day_ + "$|^(?:what(?:'?s| is) )?" + Day_ + "'?s weather$|^(?:will it|is it going to) (rain)(?: on)? (" + Day_.Substring(7) + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    internal static bool OfDay(string q) { return Ask.IsMatch(q.Trim().TrimEnd('?', '.')); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Ask.Match(q.Trim().TrimEnd('?', '.')); if (!m.Success) yield break; string day = (m.Groups[1].Success ? m.Groups[1] : m.Groups[2].Success ? m.Groups[2] : m.Groups[4]).Value.ToLowerInvariant(); day = char.ToUpper(day[0]) + day.Substring(1);
        yield return new Orders.Order { Emoji = 0x26C5, Text = Tell(Days, day, m.Groups[3].Success, DateTime.UtcNow.AddHours(double.IsNaN(Utc) ? 0 : Utc).Date), Kind = City.Length > 0 ? City : "Weather", Act = () => App.Open(new Widgets()) };
    }
    internal static string Tell(List<Tuple<DateTime, int, double, double>> days, string day, bool rain, DateTime today)
    {
        var d = days.FirstOrDefault(x => x.Item1 >= today && (day == "Today" ? x.Item1 == today : day == "Tomorrow" ? x.Item1 == today.AddDays(1) : x.Item1.DayOfWeek.ToString() == day)); if (d == null) return days.Count == 0 || days.Last().Item1 < today ? "No weather yet" : "The forecast ends on " + days.Last().Item1.DayOfWeek;
        bool wet = d.Item2 >= 51 && d.Item2 <= 67 || d.Item2 >= 80 && d.Item2 <= 82 || d.Item2 >= 95; return (rain ? wet ? "Yes. " : "No. " : "") + day + ": " + Describe(d.Item2).ToLowerInvariant() + ", " + Math.Round(d.Item4) + "\u00B0 to " + Math.Round(d.Item3) + "\u00B0";
    }
    internal static void TestDays(Action<string, bool> check)
    {
        var at = new DateTime(2027, 1, 2); var l = new List<Tuple<DateTime, int, double, double>>(); foreach (int c in new[] { 0, 63, 3, 71, 95 }) l.Add(Tuple.Create(at.AddDays(l.Count), c, 30.4, 20.6));   // a Saturday
        check("weather: a day of the forecast", Tell(l, "Today", false, at) == "Today: clear, 21\u00B0 to 30\u00B0" && Tell(l, "Tomorrow", true, at).StartsWith("Yes. Tomorrow: rain") && Tell(l, "Monday", true, at).StartsWith("No. Monday") && Tell(l, "Tomorrow", false, at.AddDays(1)).StartsWith("Tomorrow: cloudy") && Tell(l, "Friday", false, at) == "The forecast ends on Wednesday" && Tell(l, "Today", false, at.AddDays(9)) == "No weather yet");
        string on; var w = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject("{\"utc_offset_seconds\":19800,\"daily\":{\"time\":[\"2027-01-02\",\"2027-01-03\"],\"weather_code\":[0,61],\"temperature_2m_max\":[20.2,18],\"temperature_2m_min\":[8,7.6]}}");
        check("weather: of a town on a day", Answers.Town("delhi tomorrow", out on) == "delhi" && on == "Tomorrow" && Answers.Town("on Friday in New York", out on) == "New York" && on == "Friday" && Answers.Town("sunderland", out on) == "sunderland" && on == null && Answers.On("Delhi", "Tomorrow", w, at.AddHours(20)) == "Delhi, the forecast ends on Sunday" && Answers.On("Delhi", "Tomorrow", w, at.AddHours(8)) == "Delhi, tomorrow: rain, 8\u00B0 to 18\u00B0" && Answers.On("Delhi", "Sunday", w, at) == "Delhi, Sunday: rain, 8\u00B0 to 18\u00B0");
        check("weather: asked for a day, not for a town of that name", new[] { "weather tomorrow", "what's the weather like tomorrow?", "how will the weather be on friday", "tomorrow's weather", "will it rain tomorrow", "is it going to rain on Sunday?" }.All(q => OfDay(q) && Say(q).Count() == 1) && !new[] { "weather in paris", "weather", "will it rain", "weather sunderland" }.Any(OfDay) && !Answers.Say("weather tomorrow", "weather tomorrow", () => { }).Any());
    }

    // WMO weather codes, as Open-Meteo returns them.
    public static string Describe(int c)
    {
        if (c == 0) return "Clear";
        if (c <= 2) return "Partly cloudy";
        if (c == 3) return "Cloudy";
        if (c <= 48) return "Fog";
        if (c <= 57) return "Drizzle";
        if (c <= 67) return "Rain";
        if (c <= 77) return "Snow";
        if (c <= 82) return "Showers";
        return "Thunderstorm";
    }

    public static string Icon(int c)
    {
        if (c == 0) return "\uE706";        // sun (brightness glyph)
        if (c <= 3) return "\uE753";        // cloud
        if (c <= 48) return "\uE753";
        if (c <= 82) return "\uE753";       // shortcut: the icon font has no rain glyph, so rain shows a cloud (the text says "Rain")
        return "\uE945";                    // lightning
    }
}
