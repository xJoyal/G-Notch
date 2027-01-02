using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Orders in Hindi or Malayalam: Whisper still listens for the name, tinyasr hears the words after it, and Meaning turns them into the English order G-Notch knows.
static class Tongue
{
    internal static readonly string[] Codes = { "", "hi", "ml" }, Names = { "English", "Hindi + English", "Malayalam + English" };
    internal static string Lang { get { string l = Settings.Get("voice.lang", ""); return Array.IndexOf(Codes, l) > 0 ? l : ""; } }
    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory, Dir = Path.Combine(Base, "tiny"), Vad = Path.Combine(Dir, "vad.onnx");
    static string Model(string l) { return Path.Combine(Dir, l + ".tzf"); }
    internal static bool Here(string l) { return File.Exists(Path.Combine(Base, "tinyasr.dll")) && File.Exists(Vad) && File.Exists(Model(l)); }
    public static bool On { get { string l = Lang; return l.Length > 0 && Here(l); } }

    // the models from their makers' page: these very files and no others
    const string From = "https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/";
    static readonly Dictionary<string, string[]> parts = new Dictionary<string, string[]> { { "vad", new[] { "silero_vad.onnx.gz", "1936861", "4f4fd094f7d05a852d037c5c190c91fd2c0b87047f4f788da63ad7322e7fbc13" } }, { "hi", new[] { "hi-mr-ur.tzf.gz", "31845599", "5f537351717b1770462a9d5b5c073e02a8f861b7610afcf517f7b7127cff3840" } }, { "ml", new[] { "ta-te-kn-ml.tzf.gz", "38749394", "650a602c38c3472f0edc7aed79419fa059dc1b8887dc2e49e2333503add04853" } } };
    internal static int Size(string l) { return (int)((long.Parse(parts[l][1]) + long.Parse(parts["vad"][1])) / 1000000); }
    internal static async Task Fetch(string l, Action<double> progress)
    {
        Directory.CreateDirectory(Dir); foreach (string k in new[] { "vad", l })
        {
            string to = k == "vad" ? Vad : Model(k), gz = to + ".gz", part = to + ".new"; if (File.Exists(to)) continue; var x = parts[k];
            try { await Update.Get(From + x[0], long.Parse(x[1]), x[2], gz, d => { if (k == l) progress(d); }); await Task.Run(() => { using (var i = new System.IO.Compression.GZipStream(File.OpenRead(gz), System.IO.Compression.CompressionMode.Decompress)) using (var o = File.Create(part)) i.CopyTo(o); File.Move(part, to); }); }
            finally { File.Delete(gz); File.Delete(part); }
        }
    }

    // ---- the words ----
    static readonly object one = new object(); static IntPtr model; static string loaded = ""; static DateTime used;
    // null: it doesn't work, and Whisper hears it instead
    internal static string Hear(short[] s, string l)
    {
        lock (one) try
        {
            var err = new byte[512]; if (loaded != l) Free(); if (model == IntPtr.Zero) { model = tinyasr_load_file(Z(Model(l)), Z(Vad), err, (UIntPtr)err.Length); if (model == IntPtr.Zero) throw new InvalidDataException(Text(err)); loaded = l; tinyasr_set_threads(model, (uint)Math.Max(1, Math.Min(3, Environment.ProcessorCount / 2))); }
            used = DateTime.UtcNow; var f = tinyasr_file_new(model, Z(l), 0, err, (UIntPtr)err.Length); if (f == IntPtr.Zero) throw new InvalidDataException(Text(err)); var o = new StringBuilder(); try
            {
                int lead = Ears.Rate / 2; var x = new float[lead + s.Length + Ears.Rate]; for (int i = 0; i < s.Length; i++) x[lead + i] = s[i] / 32768f;   // silence before and behind it, or its first or last word is lost
                tinyasr_file_push(f, x, (UIntPtr)x.Length); tinyasr_file_finish(f); var js = new System.Web.Script.Serialization.JavaScriptSerializer(); IntPtr p; while ((p = tinyasr_file_next(f)) != IntPtr.Zero)
                { int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); foreach (Dictionary<string, object> w in (object[])js.DeserializeObject(Encoding.UTF8.GetString(b))) o.Append(' ').Append(w["text"]); }
            }
            finally { tinyasr_file_free(f); }
            return Tidy(o.ToString());
        }
        catch (Exception e) { App.Log("tinyasr: " + e.Message); Free(); return null; }
    }
    static void Free() { if (model != IntPtr.Zero) tinyasr_free(model); model = IntPtr.Zero; loaded = ""; }
    public static void Rest() { if (model != IntPtr.Zero && (DateTime.UtcNow - used).TotalSeconds > 12) lock (one) if ((DateTime.UtcNow - used).TotalSeconds > 12) Free(); }
    public static void Stop() { lock (one) Free(); }
    static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    static string Text(byte[] b) { return Encoding.UTF8.GetString(b).TrimEnd('\0'); }
    static string Tidy(string s) { return Regex.Replace(Regex.Replace(s, @"[.,:;!?'\u0022\u0964\u200B-\u200D]+", " "), @"\s+", " ").Trim(); }
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr tinyasr_load_file(byte[] asr, byte[] vad, byte[] err, UIntPtr n);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern void tinyasr_set_threads(IntPtr m, uint n);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr tinyasr_file_new(IntPtr m, byte[] lang, uint beam, byte[] err, UIntPtr n);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern void tinyasr_file_push(IntPtr f, float[] x, UIntPtr n);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern void tinyasr_file_finish(IntPtr f);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr tinyasr_file_next(IntPtr f);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern void tinyasr_file_free(IntPtr f);
    [DllImport("tinyasr.dll", CallingConvention = CallingConvention.Cdecl)] static extern void tinyasr_free(IntPtr m);

    // ---- what they mean ----
    // the same places in both alphabets hold the same sounds
    const string Con = "k kh g gh n ch chh j jh ny t th d dh n t th d dh n n p ph b bh m y r r l l l w sh sh s h", Sign = "3E a 3F i 40 i 41 u 42 u 43 ri 45 e 46 e 47 e 48 ai 49 o 4A o 4B o 4C au 57 au", Alone = "05 a 06 a 07 i 08 i 09 u 0A u 0B ri 0D e 0E e 0F e 10 ai 11 o 12 o 13 o 14 au 01 n 02 n 7A n 7B n 7C r 7D l 7E l 7F k";
    static Dictionary<int, string> Table(string s) { var x = s.Split(' '); return Enumerable.Range(0, x.Length / 2).ToDictionary(i => Convert.ToInt32(x[i * 2], 16), i => x[i * 2 + 1]); }
    static readonly string[] con = Con.Split(' '); static readonly Dictionary<int, string> sign = Table(Sign), alone = Table(Alone);
    // in Latin letters, roughly: enough to find an app by its sound
    internal static string Latin(string s)
    {
        s = Regex.Replace(s, "\u0931\u094D\u0931|\u0D31\u0D4D\u0D31", "\u0D1F"); var o = new StringBuilder(); for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; bool dev = c >= 0x900 && c < 0x980, mal = c >= 0xD00 && c < 0xD80; if (!dev && !mal) { o.Append(c); continue; } int k = c & 0x7F, next = i + 1 < s.Length && s[i + 1] >= 0x900 ? s[i + 1] & 0x7F : 0; string x;
            if (k >= 0x15 && k <= 0x39) { o.Append(con[k - 0x15]); bool ends = i + 1 == s.Length || s[i + 1] == ' '; if (next != 0x4D && !sign.ContainsKey(next) && !(dev && ends)) o.Append('a'); }
            else if (mal && k == 2) o.Append('m'); else if (k >= 0x66 && k <= 0x6F) o.Append((char)('0' + k - 0x66)); else if (sign.TryGetValue(k, out x) || alone.TryGetValue(k, out x)) o.Append(x);
        }
        return o.ToString();
    }
    static readonly Regex Called = new Regex("^(?:(?:h[eai]+y?|o+k+ei?)?(?:j[ie]+|g[ie]*)n[oau]+(?:[jzs]+|(?:c*h+)+|t+c*h+)[au]?|h[eai]+y?n[oau]+(?:[jzs]+|(?:c*h+)+|t+c*h+)[au]?|(?:h[eai]+y?|o+k+ei?)?[gj]a?[er]+m+[uo]+|(?:[vbdg]i)?no+(?:j+|(?:c+h+)+)[au]?|[eai]+(?:j[ie]+|g[ie]*)no+(?:ch)+[au]?)$");
    static readonly Regex Greeted = new Regex("^(?:(?:h[eai]+y?|o+k+ei?)(?:j[ie]+|g[ie]*)n[oau]+(?:[jzs]+|(?:c*h+)+|t+c*h+)[au]?|[eai]+(?:j[ie]+|g[ie]*)no+(?:ch)+[au]?)$");   // the whole of it: Jinoj alone is a name people have, and without the h it has to end as notch does
    internal static bool Named(string s) { var w = s.Split(' '); return Enumerable.Range(0, w.Length).Any(i => Enumerable.Range(1, Math.Min(3, w.Length - i)).Any(n => Greeted.IsMatch(Latin(string.Concat(w.Skip(i).Take(n))).ToLowerInvariant()))); }
    // what comes after its name, which can be one word here or three. No name in it: all of it
    internal static string Unnamed(string s)
    {
        var w = s.Split(' '); for (int i = 0; i < w.Length; i++) for (int n = Math.Min(3, w.Length - i); n > 0; n--) if (Called.IsMatch(Latin(string.Concat(w.Skip(i).Take(n))).ToLowerInvariant())) return string.Join(" ", w.Skip(i + n)); return s;
    }
    static readonly Dictionary<string, string> digits = "एक 1 पांच 5 पाँच 5 दस 10 पंद्रह 15 पन्द्रह 15 बीस 20 तीस 30 चालीस 40 पचास 50 साठ 60 सत्तर 70 अस्सी 80 नब्बे 90 सौ 100 पच्चीस 25 पैंतीस 35 पैंतालीस 45 पचपन 55 ഇരുപത്തഞ്ച് 25 ഇരുപത്തിയഞ്ച് 25 മുപ്പത്തഞ്ച് 35 മുപ്പത്തിയഞ്ച് 35 നാല്പത്തഞ്ച് 45 നാൽപ്പത് 40 നാൽപ്പത്തഞ്ച് 45 നാൽപ്പത്തിയഞ്ച് 45 അഞ്ച് 5 പത്ത് 10 പതിനഞ്ച് 15 ഇരുപത് 20 മുപ്പത് 30 നാൽപത് 40 നാല്പത് 40 അമ്പത് 50 അൻപത് 50 അറുപത് 60 എഴുപത് 70 എൺപത് 80 തൊണ്ണൂറ് 90 നൂറ് 100".Split(' ').Select((x, i) => new { x, i }).GroupBy(a => a.i / 2).ToDictionary(g => g.First().x, g => g.Last().x);
    const string hs = "(?:आवाज|आवास|वॉल्यूम|वाल्यूम|volume|साउंड|sound)", hb = "(?:ब्राइटनेस|brightness|रोशनी)", hg = "(?:गाना|गाने|गीत|संगीत|म्यूजिक|music|सॉन्ग|song)", hp = "(?:कंप्यूटर|कम्प्यूटर|पीसी|लैपटॉप|computer|pc|laptop)", hf = "(?:सर्च|search|खोज|ढूंढ|ढूँढ)";
    const string ms = "(?:ശബ്ദം|സൗണ്ട്|വോളിയം|വോള്യം|വോളിയ|ഒച്ച|sound|volume)", mb = "(?:ബ്രൈറ്റ്നസ്|വെളിച്ചം|brightness)", mg = "(?:പാട്ട|ഗാന|സോങ്|സോംഗ്|മ്യൂസിക്|music|song)", mp = "(?:കമ്പ്യൂട്ടർ|കംപ്യൂട്ടർ|പിസി|ലാപ്ടോപ്പ്|computer|pc|laptop)", mf = "(?:തിരയ|തിരയു|സെർച്ച്|search|അന്വേഷി)", mo = "(?:വെക്ക|വെയ്ക്ക|വയ്ക്ക|പ്ലേ|play|ഇട)";
    const string hh = "(?:हैंड|हैन्ड|हेंड|हैंडस|हैंड्स)[^ ]* ?(?:फ्री|फ़्री|free)|hands?[ -]?free|(?:फ्री|फ़्री) ?(?:फॉल|फॉर्म|फ़ॉल)|free ?(?:fall|form)", mh = "(?:ഹാൻഡ|ഹാന്ഡ|ഹാൻസ|ഹാൻറ|ഹാൻ്ഡ|ഹാന്റ|ഹാൻഡ്സ്)[^ ]* ?(?:ഫ്രീ|free)|hands?[ -]?free|ഫ്രീ ?(?:ഫോൾ|ഫാൾ|ഫോം|ഫോർ)|free ?(?:fall|form)";
    // what is written on buttons, as both languages spell it. Not by the sound: "sound" and "send" would be one
    static readonly string[] onButtons = "സെർച്ച് search സർച്ച് search സെൻഡ് send സെന്റ് send സൈൻ sign ഇൻ in ഔട്ട് out അപ്പ് up ലോഗ് log ലോഗിൻ login ഡൗൺലോഡ് download ഡൌൺലോഡ് download അപ്ലോഡ് upload സബ്സ്ക്രൈബ് subscribe ലൈക്ക് like ഷെയർ share പ്ലേ play ഓക്കെ ok ഓകെ ok ക്യാൻസൽ cancel കാൻസൽ cancel നെക്സ്റ്റ് next സബ്മിറ്റ് submit സെറ്റിംഗ്സ് settings സെറ്റിങ്സ് settings ഫയൽ file എഡിറ്റ് edit വ്യൂ view ഹോം home മെനു menu സേവ് save ഡിലീറ്റ് delete ക്ലോസ് close ഓപ്പൺ open അപ്ലൈ apply കണ്ടിന്യൂ continue അപ്ഡേറ്റ് update ഇൻസ്റ്റാൾ install കമന്റ് comment ഫോളോ follow റിപ്ലൈ reply ഹെൽപ്പ് help ബാക്ക് back സ്കിപ്പ് skip അലൗ allow ആഡ് add ന്യൂ new പ്രൊഫൈൽ profile സൗണ്ട് sound വീഡിയോ video ബോക്സ് box सर्च search सेंड send भेजें send साइन sign इन in आउट out अप up लॉग log लॉगिन login डाउनलोड download अपलोड upload सब्सक्राइब subscribe लाइक like शेयर share प्ले play ओके ok कैंसल cancel कैंसिल cancel नेक्स्ट next सबमिट submit सेटिंग्स settings सेटिंग settings फाइल file एडिट edit व्यू view होम home मेनू menu सेव save डिलीट delete क्लोज close ओपन open अप्लाई apply कंटिन्यू continue अपडेट update इंस्टॉल install कमेंट comment फॉलो follow रिप्लाई reply हेल्प help बैक back स्किप skip अलाउ allow ऐड add न्यू new प्रोफाइल profile साउंड sound वीडियो video बॉक्स box".Split(' ');
    static string Button(string x) { return string.Join(" ", x.Split(' ').Select(w => { int i = Array.IndexOf(onButtons, w); if (i < 0 && w.EndsWith("ി")) i = Array.IndexOf(onButtons, w.Substring(0, w.Length - 1) + "്"); /* "on search" is one word */ return i >= 0 && i % 2 == 0 ? onButtons[i + 1] : Latin(w); })); }
    // {0}: as it was said, {1}: in Latin letters, {2}: as it stands on a button
    static readonly string[][] hindi =
    {
        new[] { "^(.+?) (?:टाइप|type|लिखो|लिखें|लिख दो)(?: (?:कर|करो|करें|कर दो|कीजिए))?$", "type {0}" }, new[] { "^(?:सब|सब कुछ|पूरा) (?:मिटा|हटा|डिलीट|साफ|क्लियर|clear|delete)", "clear everything" }, new[] { "^(?:यह |ये |इस )?(?:लाइन|line)(?: को)? (?:मिटा|हटा|डिलीट|clear|delete)", "delete this line" }, new[] { "^(?:आखिरी|लास्ट|last) (?:शब्द|वर्ड|word)(?: को)? (?:मिटा|हटा|डिलीट|delete)", "delete the last word" },
        new[] { "^(?:इसे |यह |फाइल |file )*(?:सेव|save)(?: |$)", "save" }, new[] { "^(?:सब|सब कुछ|पूरा) (?:सेलेक्ट|सिलेक्ट|select)", "select all" }, new[] { "^(?:सब|सब कुछ|पूरा) (?:कॉपी|copy)", "copy everything" }, new[] { "^(?:इसे |यह )?(?:कॉपी|copy)(?: |$)", "copy" }, new[] { "^(?:इसे |यहाँ |यहां )*(?:पेस्ट|paste)(?: |$)", "paste" }, new[] { "^(?:अनडू|अंडू|undo)(?: |$)", "undo" },
        new[] { "^(?:एंटर|enter) (?:दबा|मार|प्रेस|press|कर)", "press enter" }, new[] { "^(?:वापस|पीछे|बैक|back) (?:जा|चल|कर)", "go back" }, new[] { "(?:टाइमर|timer).*(?:बचा|बाकी|कितन)|^कितना (?:समय|टाइम) (?:बचा|बाकी)", "how long is left" }, new[] { "(?:टाइमर|timer).*(?:पॉज|pause)", "pause the timer" },
        new[] { "^(?:सब|सभी|सारी|सारे) .*(?:मिनिमाइज|छोट|minimize)", "minimize all windows" }, new[] { "^(?:क्लिपबोर्ड|clipboard)", "show my clipboard" }, new[] { "^(?:मेरे |मेरा )?(?:डाउनलोड|downloads?)[^ ]*(?: फोल्डर)? (?:खोल|ओपन|open|दिखा)", "open downloads" }, new[] { "^(?:सेटिंग|settings?)[^ ]* (?:खोल|ओपन|open|दिखा)", "open settings" }, new[] { "^(?:एक )?(?:नोट|note) (?:लिखो|लिखें|लिख लो|बनाओ) (.+)$", "note {0}" },
        new[] { "^(.+?)(?: बटन)?(?: पर)? (?:क्लिक|click)", "click {2}" }, new[] { "^(.+?) (?:बटन|button)(?: को)? (?:दबा|प्रेस|press)", "click {2}" }, new[] { "^(?:क्लिक|click) (?!कर)(.+?)(?: बटन)?$", "click {2}" },
        new[] { hg + ".*(?:कौन|किसका|किसने)|(?:कौन|किस)[^ ]* .*" + hg, "what song is this" },
        new[] { "(?:" + hh + ").*(?:बंद|ऑफ|off|रोक|disable|डिसेबल)|सुनना (?:बंद|रोक)|स्टॉप लिस|stop listening", "stop listening" }, new[] { hh, "hands free" },
        new[] { "^(?:हाँ|हां|हा|जी हाँ|जी हां|yes|ठीक है)$", "yes" }, new[] { "^(?:नहीं|नही|मत करो|no|रहने दो|कुछ नहीं)$", "no" }, new[] { "धन्यवाद|शुक्रिया|thank", "thank you" }, new[] { "(?:टाइमर|timer).*(?:बंद|रोक|हटा)", "stop timer" }, new[] { "टाइमर|timer", "set a timer for # minutes" }, new[] { "कल.*बारिश|बारिश.*कल", "will it rain tomorrow" }, new[] { "कल.*मौसम|मौसम.*कल", "weather tomorrow" }, new[] { "बारिश", "will it rain" }, new[] { "मौसम", "weather" }, new[] { "(?:बैटरी|battery).*कितन", "how much battery do i have" }, new[] { "बैटरी|battery", "battery" }, new[] { "(?:डार्क मोड|dark mode).*(?:बंद|off)|(?:लाइट मोड|light mode)", "turn off dark mode" }, new[] { "डार्क मोड|dark mode", "dark mode" },
        new[] { hs + "(?: को)? [0-9]+ ?%?(?: (?:प्रतिशत|परसेंट|percent))?(?: और)? (?:बढ|ज्यादा|तेज)", "volume up by #" }, new[] { hs + "(?: को)? [0-9]+ ?%?(?: (?:प्रतिशत|परसेंट|percent))?(?: और)? (?:कम|घटा|धीम)", "volume down by #" }, new[] { hb + "(?: को)? [0-9]+ ?%?(?: (?:प्रतिशत|परसेंट|percent))?(?: और)? (?:बढ|ज्यादा|तेज)", "brightness up by #" }, new[] { hb + "(?: को)? [0-9]+ ?%?(?: (?:प्रतिशत|परसेंट|percent))?(?: और)? (?:कम|घटा|धीम)", "brightness down by #" }, new[] { hs + ".*(?:आधी|आधा|half)", "volume 50" }, new[] { hb + ".*(?:आधी|आधा|half)", "brightness 50" }, new[] { hg + ".*(?:जारी|रिज्यूम|resume|फिर से (?:चला|बजा|शुरू))", "resume music" }, new[] { "अनम्यूट|unmute|" + hs + ".* (?:चालू|ऑन|on)", "unmute" }, new[] { "म्यूट|mute|" + hs + ".* (?:बंद|ऑफ|off)", "mute" }, new[] { hs + ".*[0-9]", "volume #" }, new[] { hs + ".*(?:कम|काम|धीम|घटा)", "volume down" }, new[] { hs + ".*(?:बढ|ज्यादा|तेज|ऊंच)", "volume up" },
        new[] { hb + ".*[0-9]", "brightness #" }, new[] { hb + ".*(?:कम|काम|घटा)", "brightness down" }, new[] { hb + ".*(?:बढ|ज्यादा|तेज)", "brightness up" },
        new[] { "(?:अगला|अगली|next).*" + hg, "next song" }, new[] { "(?:पिछला|पिछली|previous).*" + hg, "previous song" }, new[] { hg + ".*(?:रोक|बंद|pause|stop)|^(?:रोको|रुको|pause|पॉज)( |$)", "pause" }, new[] { "^" + hg + " (?:चला|बजा|लगा|play|शुरू)", "play music" },
        new[] { "स्क्रीनशॉट|स्क्रीन शॉट|screenshot", "take a screenshot" }, new[] { "कितने बजे|कितना बजा|समय|(?:^| )(?:टाइम|time)(?: |$)", "what time is it" }, new[] { "तारीख|^date", "what is the date" }, new[] { "(?:नया|नई|new) (?:टैब|tab)", "new tab" }, new[] { "(?:टैब|tab) (?:को )?(?:बंद|close|क्लोज)", "close tab" }, new[] { "डेस्कटॉप|desktop", "show desktop" },
        new[] { "शटडाउन|शट डाउन|shut ?down|" + hp + ".*(?:बंद|off)", "shut down" }, new[] { "रीस्टार्ट|रिस्टार्ट|restart", "restart" }, new[] { hp + ".*(?:लॉक|lock)|^(?:लॉक|lock)( |$)", "lock" }, new[] { "^(?:नीचे|स्क्रोल डाउन)|^(?:पेज|page) नीचे", "scroll down" }, new[] { "^(?:ऊपर|स्क्रोल अप)|^(?:पेज|page) ऊपर", "scroll up" },
        new[] { "मिनिमाइज|minimize|छोटा क", "minimize" }, new[] { "मैक्सिमाइज|maximize|बडा क", "maximize" }, new[] { "^(?:विंडो|window|इसे|इसको|यह|ये)(?: विंडो| window)? .*(?:बंद|close|क्लोज)", "close this window" },
        new[] { "^(?:यूट्यूब|youtube) (?:पर|में|पे) (.+) (?:" + hf + "|चला|बजा|लगा|play)", "search youtube for {0}" }, new[] { "^(?:गूगल|google) (?:पर|में|पे) (.+) " + hf, "search for {0}" }, new[] { "^(.+?)(?: को| के बारे में)? " + hf, "search for {0}" },
        new[] { "^(?:open|ओपन) (?:कर[^ ]* )?(.+?)(?: कर[^ ]*)?$", "open {1}" }, new[] { "^(?:close|क्लोज) (?:कर[^ ]* )?(.+?)(?: कर[^ ]*)?$", "close {1}" }, new[] { "^(.+?)(?: को)? (?:खोल|open|ओपन|चालू|स्टार्ट|start)", "open {1}" }, new[] { "^(.+?)(?: को)? (?:बंद|close|क्लोज)", "close {1}" }, new[] { "^(.+) (?:चला|बजा|लगा|play|प्ले)", "play {0} on youtube" }
    };
    static readonly string[][] malayalam =
    {
        new[] { "^(.+?) (?:എന്ന് |എന്ന )?(?:ടൈപ്പ്|type|എഴുതു|എഴുതൂ|എഴുതുക)(?: ചെയ്[^ ]*)?$", "type {0}" }, new[] { "^(?:എല്ലാം|മുഴുവൻ|മുഴുവനും) (?:മായ്|മാച്ച|ഡിലീറ്റ്|ക്ലിയർ|clear|delete)", "clear everything" }, new[] { "^(?:ഈ )?(?:വരി|ലൈൻ|line) (?:മായ്|മാച്ച|ഡിലീറ്റ്|കളയ|clear|delete)", "delete this line" }, new[] { "^(?:അവസാന|അവസാനത്തെ|ലാസ്റ്റ്|last) (?:വാക്ക്|വേഡ്|word) (?:മായ്|മാച്ച|ഡിലീറ്റ്|കളയ|delete)", "delete the last word" },
        new[] { "^(?:ഇത് |ഈ |ഫയൽ |file )*(?:സേവ്|save)(?: |$)", "save" }, new[] { "^(?:എല്ലാം|മുഴുവൻ) (?:സെലക്|select)", "select all" }, new[] { "^(?:എല്ലാം|മുഴുവൻ) (?:കോപ്പി|copy)", "copy everything" }, new[] { "^(?:ഇത് |ഈ )?(?:കോപ്പി|copy)(?: |$)", "copy" }, new[] { "^(?:ഇത് |ഇവിടെ )*(?:പേസ്റ്റ്|paste)(?: |$)", "paste" }, new[] { "^(?:ഇത് )?(?:അൺഡു|അൺഡൂ|undo)(?: |$)", "undo" },
        new[] { "^(?:എന്റർ|എൻറർ|enter) (?:അടി|അമർ|പ്രസ്|press|ചെയ്)", "press enter" }, new[] { "^(?:പിന്നിലേക്ക്|പിന്നോട്ട്|പുറകോട്ട്|തിരിച്ചു?|തിരിച്ച്|ബാക്ക്|back) (?:പോ|ചെയ്)", "go back" }, new[] { "(?:ടൈമർ|timer).*(?:ബാക്കി|എത്ര സമയം)|^എത്ര സമയം (?:ബാക്കി|ഉണ്ട്)", "how long is left" }, new[] { "(?:ടൈമർ|timer).*(?:പോസ്|pause)", "pause the timer" },
        new[] { "^(?:ക്ലിപ്പ?്? ?ബോർഡ്|clipboard)", "show my clipboard" }, new[] { "^(?:എന്റെ |എൻറെ )?(?:ഡൗൺലോഡ്|ഡൌൺലോഡ്|downloads?)[^ ]*(?: ഫോൾഡർ)? (?:തുറ|ഓപ്പൺ|ഓപ്പൻ|open|കാണി)", "open downloads" }, new[] { "^(?:സെറ്റിങ്|സെറ്റിംഗ്|settings?)[^ ]* (?:തുറ|ഓപ്പൺ|ഓപ്പൻ|open|കാണി)", "open settings" }, new[] { "^(?:ഒരു )?(?:നോട്ട്|നോട്ടിൽ|note) (?:എഴുത|എടുക്ക|ചെയ്)[^ ]* (.+)$", "note {0}" },
        new[] { "^(.+?)(?: ബട്ടൺ|ബട്ടണിൽ| ബട്ടണിൽ|ൽ)? (?:ക്ലിക്ക്|click)", "click {2}" }, new[] { "^(.+?) (?:ബട്ടൺ|ബട്ടണിൽ|button) (?:അമർ|ഞെക്ക|പ്രസ്|press)", "click {2}" }, new[] { "^(?:ക്ലിക്ക്|click) (?!ചെയ്)(.+?)(?: ബട്ടൺ)?$", "click {2}" },
        new[] { mg + ".*(?:ഏതാ|ഏതാണ്|ആരാ|ആരുടെ)|^(?:ഇത് )?(?:ഏത്|ആരുടെ) " + mg, "what song is this" },
        new[] { "(?:" + mh + ").*(?:ഓഫ്|നിർത്ത|off|disable|ഡിസേബിൾ|അട|സ്റ്റോപ്പ്)|(?:സ്റ്റോപ്പ്|stop) (?:" + mh + ")|(?:സ്റ്റോപ്പ്|സ്റ്റോപ്) ലിസ|കേൾക്ക(?:ണ്ട|േണ്ട)|കേൾക്കുന്നത് നിർത്ത|stop listening", "stop listening" }, new[] { mh, "hands free" },
        new[] { "^(?:അതെ|അതേ|ഉവ്വ്|ശരി|yes|യെസ്|ചെയ്തോ|ചെയ്യൂ)$", "yes" }, new[] { "^(?:വേണ്ട|അല്ല|ഇല്ല|no|നോ|ഒന്നുമില്ല)$", "no" }, new[] { "നന്ദി|താങ്ക്|thank", "thank you" }, new[] { "(?:ടൈമർ|timer).*(?:നിർത്ത|ഓഫ്|കളയ)", "stop timer" }, new[] { "ടൈമർ|timer", "set a timer for # minutes" }, new[] { "നാളെ.*മഴ|മഴ.*നാളെ", "will it rain tomorrow" }, new[] { "(?:നാളെ|നാളത്തെ).*കാലാവസ്ഥ|കാലാവസ്ഥ.*നാളെ", "weather tomorrow" }, new[] { "മഴ (?:പെയ്|വര|ഉണ്ട)", "will it rain" }, new[] { "കാലാവസ്ഥ", "weather" }, new[] { "(?:ബാറ്ററി|battery).*എത്ര", "how much battery do i have" }, new[] { "ബാറ്ററി|battery", "battery" }, new[] { "(?:ഡാർക്ക് മോഡ്|dark mode).*(?:ഓഫ്|off)|(?:ലൈറ്റ് മോഡ്|light mode)", "turn off dark mode" }, new[] { "ഡാർക്ക് മോഡ്|dark mode", "dark mode" },
        new[] { ms + "[^ ]* [0-9]+ ?%?(?: (?:ശതമാനം|percent))?(?: കൂടി)? (?:കൂട്ട|ഉയർ)", "volume up by #" }, new[] { ms + "[^ ]* [0-9]+ ?%?(?: (?:ശതമാനം|percent))?(?: കൂടി)? (?:കുറ|താഴ്)", "volume down by #" }, new[] { mb + "[^ ]* [0-9]+ ?%?(?: (?:ശതമാനം|percent))?(?: കൂടി)? (?:കൂട്ട|ഉയർ)", "brightness up by #" }, new[] { mb + "[^ ]* [0-9]+ ?%?(?: (?:ശതമാനം|percent))?(?: കൂടി)? (?:കുറ|താഴ്)", "brightness down by #" }, new[] { ms + ".*(?:പകുതി|half)", "volume 50" }, new[] { mb + ".*(?:പകുതി|half)", "brightness 50" }, new[] { mg + ".*(?:തുടര|തുടങ്ങ|resume)", "resume music" }, new[] { "അൺമ്യൂട്ട്|unmute|" + ms + ".* (?:ഓൺ|on)", "unmute" }, new[] { "മ്യൂട്ട്|mute|" + ms + ".* (?:ഓഫ്|നിർത്ത|off)", "mute" }, new[] { ms + ".*[0-9]", "volume #" }, new[] { ms + ".*(?:കുറ|താഴ്)", "volume down" }, new[] { ms + ".*(?:കൂട്|ഉയർ)", "volume up" },
        new[] { mb + ".*[0-9]", "brightness #" }, new[] { mb + ".*(?:കുറ|താഴ്)", "brightness down" }, new[] { mb + ".*(?:കൂട്|ഉയർ)", "brightness up" },
        new[] { "(?:അടുത്ത|നെക്സ്റ്റ്|next).*" + mg, "next song" }, new[] { "(?:കഴിഞ്ഞ|മുൻപത്തെ|മുമ്പത്തെ|previous).*" + mg, "previous song" }, new[] { mg + ".*(?:നിർത്ത|ഓഫ്|പോസ്|stop|pause)|^(?:നിർത്ത|pause)", "pause" }, new[] { "^" + mg + @"\S* " + mo, "play music" },
        new[] { "സ്ക്രീൻ ?ഷോട്ട്|screenshot", "take a screenshot" }, new[] { "സമയം|മണിയായി|മണി ആയി|എത്ര മണി", "what time is it" }, new[] { "തീയതി|തിയതി", "what is the date" }, new[] { "(?:പുതിയ|new|ന്യൂ) (?:ടാബ്|tab)", "new tab" }, new[] { "(?:ടാബ്|tab) (?:അട|ക്ലോസ്|close)", "close tab" }, new[] { "ഡെസ്ക്ടോപ്പ്|desktop", "show desktop" },
        new[] { "ഷട്ട് ?ഡൗൺ|shut ?down|" + mp + ".*(?:ഓഫ്|അണ|അട|off)", "shut down" }, new[] { "റീസ്റ്റാർട്ട്|restart", "restart" }, new[] { mp + ".*(?:ലോക്ക്|lock)|^(?:ലോക്ക്|lock)( |$)", "lock" }, new[] { "താഴേക്ക്|താഴോട്ട്", "scroll down" }, new[] { "മുകളിലേക്ക്|മുകളിലോട്ട്|മേലേക്ക്", "scroll up" },
        new[] { "^(?:എല്ലാ|എല്ലാം|മുഴുവൻ) .*(?:ചെറുതാക്ക|മിനിമൈസ്|minimize)", "minimize all windows" }, new[] { "ചെറുതാക്ക|മിനിമൈസ്|minimize", "minimize" }, new[] { "വലുതാക്ക|മാക്സിമൈസ്|maximize", "maximize" }, new[] { "^(?:ഈ )?(?:വിൻഡോ|window|ഇത്) .*(?:അട|ക്ലോസ്|close)", "close this window" },
        new[] { "^(?:യൂട്യൂബിൽ|youtube[ -]?ൽ|youtube) (.+) (?:" + mf + "|ചർച്ച്|" + mo + ")", "search youtube for {0}" }, new[] { "^(?:ഗൂഗിളിൽ|google[ -]?ൽ|google) (.+) (?:" + mf + "|ചർച്ച്|നോക്ക)", "search for {0}" }, new[] { "^(.+?) " + mf, "search for {0}" },
        new[] { "^(?:open|ഓപ്പൺ|ഓപ്പൻ) (?:ചെയ്[^ ]* )?(.+?)(?: ചെയ്[^ ]*)?$", "open {1}" }, new[] { "^(?:close|ക്ലോസ്) (?:ചെയ്[^ ]* )?(.+?)(?: ചെയ്[^ ]*)?$", "close {1}" }, new[] { "^(.+?) (?:തുറ|ഓപ്പൺ|ഓപ്പൻ|open|സ്റ്റാർട്ട്)", "open {1}" }, new[] { "^(.+?) (?:അട|ക്ലോസ്|close|ഓഫ്)", "close {1}" }, new[] { "^(.+) " + mo, "play {0} on youtube" }
    };
    // Manglish and Hinglish: an English order with one of their words for "do" around it, and those words when they come in Latin letters
    static readonly Regex Do = new Regex("(?:^| )(?:ഒന്ന്|ഒന്നു|ചെയ്|ആക്ക|പ്ലീസ്|ज़रा|जरा|प्लीज|कर|करो|करें|कीजिए|दो|दीजिए)[^ ]*(?= |$)");
    static readonly string[] typed = "che(?:yy?|d[iy])\\w* ചെയ്യൂ aakk\\w* ആക്കൂ th?ura(?:kk|nn)\\w* തുറക്കൂ adakk\\w* അടയ്ക്കൂ koo?tt?[ou]+ കൂട്ടൂ k[uo]ra(?:kk|ykk|chh?)\\w* കുറയ്ക്കൂ ve(?:kk|ykk)\\w* വെക്കൂ nirth?\\w* നിർത്തൂ edukk\\w* എടുക്കൂ paatt?u പാട്ട് adutha അടുത്ത khol\\w* खोलो karo करो chalao चलाओ gaana गाना".Split(' ');
    static string Typed(string s) { for (int i = 0; i < typed.Length; i += 2) s = Regex.Replace(s, "\\b(?:" + typed[i] + ")\\b", typed[i + 1], RegexOptions.IgnoreCase); return s; }
    static bool Native(string s) { return s.Any(c => c >= 0x900 && c < 0xD80); }
    // English words written in the other alphabet: no word of that language is among them, Whisper heard the same sounds, and one of its words is plain English
    static readonly Regex Own = new Regex("ചെയ്|(?:^| )(?:തുറ|അടയ|അടക്ക|കൂട്ട|കുറ|വെക്ക|വെയ്ക്ക|വയ്ക്ക|വെച്ച|എടുക്ക|നിർത്ത|ആക്ക|പാട്ട|ഗാന|ശബ്ദ|ഒച്ച|വെളിച്ച|അടുത്ത|കഴിഞ്ഞ|പുതിയ|സമയ|മണി|തീയതി|തിയതി|എന്ത|എത്ര|എവിടെ|എനിക്ക|എന്റെ|ഞാൻ|അത്|ഇത്|ആണ്|ഉണ്ട്|ഇല്ല|വേണ|നോക്ക|പറയ|കാണ|മിനിറ്റ് കഴി|മലയാള|കേൾ|താഴ|മുകള|खोल|बंद|चला|चालू|बजा|लगा|बढ|घटा|रोक|गाना|गाने|आवाज|अगला|पिछला|नया|समय|क्या|कितन|कहाँ|मेरा|मुझे|हाँ|नहीं|नीचे|ऊपर|करो|करें|करन|(?:ആര|നീ|ഈ|कर|कम|मैं|है|हैं|को|में|पर|का|की|के|दो|लो)(?= |$))");
    static readonly Regex plain_ = new Regex("\\b(?:the|a|an|to|of|in|on|off|for|and|is|are|was|my|me|i|you|it|this|that|what|who|when|where|why|how|open|close|play|stop|start|search|set|turn|show|tell|read|write|reply|send|find|mode|free|enable|page|window|please|volume|up|down|next|time|new|take|make|go|say)\\b", RegexOptions.IgnoreCase);
    internal static bool Foreign(string s) { return !Own.IsMatch(Unnamed(s) + " "); }
    internal static bool English(string own, string en)
    {
        string a = HeyNotch.Sound(Latin(Unnamed(own)).ToLowerInvariant()), b = HeyNotch.Sound(HeyNotch.Clean(en)); if (a.Length < 2 || b.Length < 2 || Native(en) || !plain_.IsMatch(en)) return false;
        var d = Enumerable.Range(0, b.Length + 1).ToArray(); for (int i = 1; i <= a.Length; i++) { int was = d[0]; d[0] = i; for (int j = 1; j <= b.Length; j++) { int up = d[j]; d[j] = Math.Min(Math.Min(d[j], d[j - 1]) + 1, was + (a[i - 1] == b[j - 1] ? 0 : 1)); was = up; } } return d[b.Length] <= Math.Max(a.Length, b.Length) * .4;
    }
    internal static bool Mixed(string s) { return Native(Typed(Unnamed(s))); }
    // the English order for it, or the words themselves when it is no order in one of the two
    internal static string Meaning(string said)
    {
        // "having opened Notepad, type hello": two orders. One that is not understood leaves the whole to the AI, half of it would be worse
        var open = Regex.Match(On ? Typed(said) : said, "^(.+?) (?:തുറന്നിട്ട്|തുറന്ന്|(?:ഓപ്പൺ|ഓപ്പൻ|open) (?:ചെയ്തിട്ട്|ചെയ്ത്)|खोल ?कर|खोल ?के|(?:ओपन|open) कर ?के) (.+)$", RegexOptions.IgnoreCase); if (open.Success && Native(said)) { bool m = said.Any(c => c >= 0xD00); string a = One(open.Groups[1].Value + (m ? " തുറക്കൂ" : " खोलो")); if (a != null) a = Regex.Replace(a, "^open y[ou]+t+[yiu]*[bp]$", "open youtube"); string b = Meaning(open.Groups[2].Value); return a == null || b == open.Groups[2].Value ? said : a + " and " + b; }
        var two = Regex.Split(said, " (?:और फिर|और|फिर|എന്നിട്ട്|പിന്നെ) ").Select(One).ToArray(); return two.Length > 1 && two.All(x => x != null) ? string.Join(" and ", two) : One(said) ?? said;
    }
    // the same few words in all three scripts, and in Latin letters: "bluetooth on aakku", "wifi band karo"
    static readonly Regex radio = new Regex("^(?:(?<b>bluetooth|ബ്ലൂ ?ടൂത്ത്|ब्लू ?टूथ)|wi-?fi|വൈ ?ഫൈ|वाई ?(?:फ\u093C?|\u095E)ाई)(?: को)? (?:(?<on>on|ഓ[ൺൻ]|ऑन|चालू)|off|ഓഫ്?|ऑफ|बंद|band)(?: (?:aa?kk?u|aa?kk?oo|che[yi]+[uo]*|kar(?:o|do| do)|ആക്ക[^ ]*|ചെയ്യ[^ ]*|कर(?:ो| ?दो|ें)?|कीजिए))?$", RegexOptions.IgnoreCase);
    static readonly Regex cell = new Regex("^(?:battery|charge) (?:kitni|kitna|ethra|etra|ethre)(?: .*)?$", RegexOptions.IgnoreCase);
    // alarms and reminders: the hour as both languages say it, in their letters or in Latin ones. Hours by their stem; half, a quarter past and a quarter to are part of the word, or stand before it
    static readonly string[] hours = { "ഒന്ന|ഒരു|एक|onn|oru|ek", "രണ്ട|दो|rand|do", "മൂന്ന|तीन|moon|teen", "നാല|चार|naal|chaa?r", "അഞ്ച|पा[\u0901\u0902]?च|an?ch|paa?nch", "ആറ|छ(?:ह|\u0903|े|ै)?|aar|chh?[ea]h?", "ഏഴ|सात|ezh|saat", "എട്ട|आठ|ett|aath", "ഒ[മൻ]്?പത|नौ|omb|nau", "പത്ത|दस|path(?!i)|das", "പതിനൊന്ന|ग्यारह|pathinonn|gyaa?rah?", "പന്ത്രണ്ട|बारह|panth?rand|baa?rah?" };
    static readonly Regex clock = new Regex("(?:^| )(?<before>साढे|सवा|पौने|saa?d[dh]*e|sava|paune)? ?(?:(?<odd>डेढ|ढाई|dedh|dhaa?i)|(?<h>\\d{1,2})(?: (?<m>[0-5]\\d))?|" + string.Join("|", hours.Select((x, i) => "(?<x" + (i + 1) + ">" + x + ")")) + ")(?<part>ര|േ ?മുക്കാ|േ ?കാ|ara)?[^ ]*(?! ?(?:മണിക്കൂ|घंट|മിനി|मिनट|min))(?<o> ?(?:മണി(?!ക്കൂ)|बजे|बजकर|baje|mani)[^ ]*)?(?= |$)", RegexOptions.IgnoreCase);
    // "an hour and a half", "दो घंटे तीस मिनट", "അരമണിക്കൂർ": one length, in seconds
    static readonly Regex length = new Regex("(?:^| )(?:(?<k>साढे|सवा|saa?d[dh]*e|sava) )?(?<w>[^ ]+?) ?(?:(?<h>മണിക്കൂ|घंट|घण्ट|ghant|manikk?oo?r)|(?<m>മിനി|मिनट|मिनिट|min)|സെക്ക|सेकंड|सेकेंड|सेकण्ड|सैकंड|sec)[^ ]*", RegexOptions.IgnoreCase);
    static double Count(string w, string k)
    {
        if (Regex.IsMatch(w, "^(?:അര|आधा|आधे|aadh[ae]|ara)$")) return .5; if (Regex.IsMatch(w, "^(?:डेढ|dedh)$")) return 1.5; if (Regex.IsMatch(w, "^(?:ढाई|dhaa?i)$")) return 2.5;
        int n = Number(w); double more = k.Length == 0 ? 0 : k == "सवा" || k == "sava" ? .25 : .5; if (n == 0 && w.EndsWith("ര")) { n = Number(w.Substring(0, w.Length - 1)); more = .5; } return n == 0 ? 0 : n + more;
    }
    static int Lasts(string s, out string rest) { double all = 0; rest = s; foreach (Match m in length.Matches(s)) { double n = Count(m.Groups["w"].Value, m.Groups["k"].Value); if (n > 0) { all += n * (m.Groups["h"].Success ? 3600 : m.Groups["m"].Success ? 60 : 1); rest = rest.Replace(m.Value, ""); } } return (int)Math.Round(all); }
    static string Long(int seconds) { return seconds % 60 == 0 ? seconds / 60 + (seconds == 60 ? " minute" : " minutes") : seconds + " seconds"; }
    static int Number(string w) { int n; string d; if (int.TryParse(w, out n) || digits.TryGetValue(w, out d) && int.TryParse(d, out n) || w.EndsWith("ു") && digits.TryGetValue(w.Substring(0, w.Length - 1) + "്", out d) && int.TryParse(d, out n)) return n; for (int i = 11; i >= 0; i--) if (Regex.IsMatch(w, "^(?:" + hours[i] + ")[ു്]?$")) return i + 1; return 0; }
    static string Ring(string said)
    {
        string s = Tidy(said.ToLowerInvariant()).Normalize(NormalizationForm.FormD).Replace("\u093C", "").Normalize(NormalizationForm.FormC); bool own = Native(s), alarm = Regex.IsMatch(s, "അലാറ|അലാം|अलार्?म|alarm"), wake = Regex.IsMatch(s, "ഉണർത്ത|ുണർത്ത|जगा|जगाना|\\bjaga(?:o|na|dena)\\b"), tell = Regex.IsMatch(s, "ഓർമ്?മി|ഓർമ്?മപ്പെ|याद (?:दिला|करा)|yaad dila|orm+ip"); string left; int lasts;
        if (Regex.IsMatch(s, "ടൈമർ|टाइमर|timer")) { if (Regex.IsMatch(s, "ബാക്കി|എത്ര|നിർത്ത|ഓഫ|കളയ|പോസ്|बचा|बाकी|कितन|बंद|रोक|हटा|पॉज|\\b(?:pause|stop|cancel|off)\\b") || !own && !Regex.IsMatch(s, "ghant|manikk|\\bka timer|timer (?:laga|vekk)")) return null; lasts = Lasts(s, out left); return lasts > 0 ? "set a timer for " + Long(lasts) : own && !Regex.IsMatch(s, "[0-9]") ? "timer" : null; }
        if (!alarm && !wake && !tell) return null;
        if (alarm && own && Regex.IsMatch(s, "ഓഫ|നിർത്ത|കളയ|വേണ്ട|बंद|बन्द|हटा|रोक|ऑफ|\\boff\\b")) return Regex.IsMatch(s, "എല്ലാ|सारे|सभी|सब ") ? "turn off all alarms" : "turn off my alarm";
        bool tomorrow = Regex.IsMatch(s, "നാളെ|(?:^| )(?:कल|kal|naa?le)(?= |$)"), daily = Regex.IsMatch(s, "ദിവസവും|ദിവസേന|रोज|हर दिन|\\b(?:roz|divasavum)\\b"), am = Regex.IsMatch(s, "രാവിലെ|പുലർച്ച|വെളുപ്പി|सुबह|सवेरे|subah|ra+vile"), pm = Regex.IsMatch(s, "ഉച്ച|വൈകി|വൈകു|സന്ധ്യ|दोपहर|शाम|dopahar|shaa?m|vaik"), night = Regex.IsMatch(s, "രാത്രി|रात|raa?t"); string at = null, rest = s;
        lasts = Regex.IsMatch(s, "കഴിഞ്ഞ|बाद|में|kazhinj|baad|mein") ? Lasts(s, out left) : 0; if (lasts >= 60) { Lasts(s, out left); at = "in " + lasts / 60 + (lasts < 120 ? " minute" : " minutes"); rest = Regex.Replace(left, "(?:^| )(?:കഴിഞ്ഞ|बाद|में|kazhinj|baad|mein)[^ ]*", ""); }
        else foreach (Match m in clock.Matches(s))
        {
            string b = m.Groups["before"].Value, p = m.Groups["part"].Value; if (!m.Groups["o"].Success && p.Length == 0 && b.Length == 0 && !m.Groups["odd"].Success && !m.Groups["m"].Success) continue;
            int h = m.Groups["odd"].Success ? m.Groups["odd"].Value[0] == 'ड' || m.Groups["odd"].Value.StartsWith("de") ? 1 : 2 : m.Groups["h"].Success ? int.Parse(m.Groups["h"].Value) : Enumerable.Range(1, 12).First(i => m.Groups["x" + i].Success), min = m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value) : 0; if (h < 1 || h > 12) continue;
            if (m.Groups["odd"].Success || p == "ര" || p == "ara" || b.StartsWith("सा") || Regex.IsMatch(b, "^saa?d")) min = 30; else if (p.Contains("മുക്കാ")) min = 45; else if (p.Contains("കാ") || b == "सवा" || b == "sava") min = 15; else if (b.Length > 0) { h = h == 1 ? 12 : h - 1; min = 45; }
            at = h + (min > 0 ? ":" + min.ToString("00") : "") + (am ? " am" : pm ? " pm" : night ? h >= 5 && h < 12 ? " pm" : " am" : ""); rest = s.Remove(m.Index, m.Length); break;
        }
        if (at == null && !own || at == null && wake) return null; bool span = at != null && at.StartsWith("in ");
        if ((alarm || wake) && !(tell && !alarm)) return at == null ? "set an alarm" : span ? "set a timer for " + at.Substring(3) : "set an alarm for " + at + (daily ? " every day" : tomorrow ? " tomorrow" : "");
        rest = Regex.Replace(rest, "(?:^| )(?:നാളെ|കല്|कल|kal|naa?le|ഇന്ന്|आज|aaj|രാവിലെ|രാത്രി|ഉച്ച|വൈകി|വൈകു|സന്ധ്യ|പുലർച്ച|सुबह|सवेरे|दोपहर|शाम|रात|subah|shaa?m|raa?t|ravile|എല്ലാ ദിവസ|ദിവസ|रोज|हर दिन|എന്നെ|എനിക്ക്|ഒന്ന്|मुझे|mujhe|enne)[^ ]*(?= |$)", " "); rest = Tidy(Regex.Replace(rest, "(?:(?:^| )(?:की|का|के लिए|ki|എന്ന്))? ?(?:ഓർമ്?മി|ഓർമ്?മപ്പെ|याद (?:दिला|करा)|yaad dila|orm+ip).*$", "")); if (rest.Length == 0) rest = s.Any(c => c >= 0xD00) ? "ഓർമ്മപ്പെടുത്തൽ" : own ? "याद दिलाना" : "reminder";
        return daily && at != null && !span ? "remind me every day at " + at + " to " + rest : "remind me to " + rest + (tomorrow ? " tomorrow" : "") + (at == null ? "" : span ? " " + at : " at " + at);
    }
    static string One(string said)
    {
        string ring = Ring(said); if (ring != null) return ring;
        if (cell.IsMatch(Tidy(said))) return "how much battery do i have";
        var sw = radio.Match(Tidy(said)); if (sw.Success) return "turn " + (sw.Groups["on"].Success ? "on " : "off ") + (sw.Groups["b"].Success ? "bluetooth" : "wifi");
        said = On ? Typed(said) : said; if (!Native(said)) return null; string plain = Tidy(Do.Replace(said, "")).ToLowerInvariant(), s = Tidy(Regex.Replace(said.ToLowerInvariant(), "(?:^| )(?:പ്ലീസ്|प्लीज|प्लीज़|please)(?= |$)", "")).Normalize(NormalizationForm.FormD).Replace("\u093C", "").Normalize(NormalizationForm.FormC); s = string.Join(" ", s.Split(' ').Select(w => digits.ContainsKey(w) ? digits[w] : w)); bool mal = s.Any(c => c >= 0xD00);
        foreach (var r in mal ? malayalam : hindi)
        {
            var m = Regex.Match(s, r[0]); if (!m.Success) continue; var n = Regex.Match(s, "[0-9]+"); if (r[1].Contains("#")) { if (n.Success) return r[1].Replace("#", n.Value); continue; } string x = m.Groups.Count > 1 ? m.Groups[1].Value.Trim() : ""; return string.Format(r[1], x, Latin(x), Button(x));
        }
        return plain.Length > 0 && !Native(plain) && HeyNotch.Steps(plain) != null ? plain : null;
    }

    internal static void Test(Action<string, bool> check)
    {
        foreach (string x in new[] { "കാൽക്കുലേറ്റർ തുറക്കൂ.'.|open kalkkuletar", "ശബ്ദം കുറയ്ക്കൂ|volume down", "അടുത്ത പാട്ട് വെക്കൂ|next song", "സ്ക്രീൻഷോട്ട് എടുക്കൂ|take a screenshot", "ഹെജിനോജ് ക്രോം തുറക്കൂ.|open krom", "ശബ്ദം മുപ്പത് ആക്കൂ|volume 30", "പത്ത് മിനിറ്റ് ടൈമർ വെക്കൂ|set a timer for 10 minutes", "ഹലോ എല്ലാവർക്കും|ഹലോ എല്ലാവർക്കും", "Calculator खोलो.|open calculator", "आवाज़ काम करो.|volume down", "अगला गाना चलाओ.|next song", "Screenshot लो.|take a screenshot", "हे जीनोज़ क्रोम खोलो.|open krom", "हे जी नॉच क्रोम बंद करो|close krom", "यूट्यूब पर पुराने गाने चलाओ|search youtube for पुराने गाने", "कंप्यूटर बंद करो|shut down", "हाँ|yes", "क्रोम खोलो और आवाज़ कम करो|open krom and volume down", "ക്രോം തുറക്കൂ എന്നിട്ട് ശബ്ദം കുറയ്ക്കൂ|open krom and volume down", "राम और श्याम|राम और श्याम", "मौसम कैसा है|weather", "कल मौसम कैसा रहेगा|weather tomorrow", "നാളെ മഴ പെയ്യുമോ|will it rain tomorrow", "നാളത്തെ കാലാവസ്ഥ|weather tomorrow", "टाइमर बंद करो|stop timer", "ഇന്ന് മഴ പെയ്യുമോ|will it rain", "ബാറ്ററി എത്രയുണ്ട്|how much battery do i have", "ഡാർക്ക് മോഡ് ഓഫ് ചെയ്യൂ|turn off dark mode", "नमस्ते दोस्तों|नमस्ते दोस्तों", "Chrome open ചെയ്യൂ|open chrome", "Open ചെയ്യൂ Chrome|open chrome", "Chrome തുറക്കൂ|open chrome", "Volume up ചെയ്യൂ|volume up", "ഓപ്പൺ കാൽക്കുലേറ്റർ പ്ലീസ്|open kalkkuletar", "YouTube-ൽ മലയാളം സോങ് സെർച്ച്|search youtube for മലയാളം സോങ്", "AG നോച്ച് Spotify തുറക്ക്|open spotify", "എ ജി നോച്ച് സ്ക്രീൻഷോട്ട് എടുക്ക|take a screenshot", "മ്യൂസിക് പോസ്റ്റ് ചെയ്യൂ|pause", "10 മിനിറ്റ് ടൈമർ വെക്കോ|set a timer for 10 minutes", "YouTube open ചെയ്യൂ|open youtube", "Volume കൂട്ടൂ|volume up", "Music pause ചെയ്യൂ|pause", "Next song play ചെയ്യൂ|next song", "Timer 10 minutes വെക്കൂ|set a timer for 10 minutes", "Take a screenshot ചെയ്യൂ|take a screenshot", "Dark mode off ആക്കൂ|turn off dark mode", "Chrome open ചെയ്യൂ പിന്നെ volume കുറയ്ക്കൂ|open chrome and volume down", "Chrome open करो|open chrome", "Volume down कर दो|volume down", "open chrome|open chrome" })
        { var p = x.Split('|'); string got = Meaning(Unnamed(Tidy(p[0]))); check("voice: “" + p[0] + "” means “" + p[1] + "”" + (got == p[1] ? "" : ", not “" + got + "”"), got == p[1]); }
        foreach (string x in new[] { "എനേബിൾ ഹാൻഡ്സ് ഫ്രീ മോഡ്|Enable hands-free mode.", "ഓപ്പൺ കാൽക്കുലേറ്റർ പ്ലീസ്|Open calculator, please.", "വാട്ട് ഡസ് ദിസ് പേജ് സേ|What does this page say?", "ഹേ ജീനോജ് സ്റ്റോപ്പ് ലിസണിംഗ്|Hey G-Notch, stop listening.", "इनेबल हैंड्स फ्री मोड|Enable hands-free mode." }) { var p = x.Split('|'); check("voice: English in other letters: " + p[1], Mixed(p[0]) && Foreign(p[0]) && English(p[0], p[1])); }
        check("voice: Malayalam and Hindi stay what they are", !Foreign("ക്രോം തുറക്കൂ") && !Foreign("Next song play ചെയ്യൂ") && !Foreign("ശബ്ദം കുറയ്ക്കൂ") && !Foreign("क्रोम खोलो") && !English("സംഭവം", "Something happened to the game") && !English("വീട്ടിൽ പോകാം", "Let us go home"));
        foreach (string x in new[] { "നോട്ട്പാഡ് തുറന്ന് ഹലോ എന്ന് ടൈപ്പ് ചെയ്യൂ|open nottpad and type ഹലോ", "എല്ലാം മായ്ക്കൂ|clear everything", "സേവ് ചെയ്യൂ|save", "സെർച്ച് ക്ലിക്ക് ചെയ്യൂ|click search", "സൈൻ ഇൻ ബട്ടൺ ക്ലിക്ക് ചെയ്യൂ|click sign in", "സെർച്ചിൽ ക്ലിക്ക് ചെയ്യൂ|click search", "सर्च पर क्लिक करो|click search", "साउंड क्लिक करो|click sound", "തിരിച്ചു പോകൂ|go back", "കോപ്പി ചെയ്യൂ|copy", "സെറ്റിംഗ്സ് തുറക്കൂ|open settings", "सेव करो|save", "वापस जाओ|go back", "सब मिटा दो|clear everything", "नमस्ते टाइप करो|type नमस्ते", "ബ്ലൂടൂത്ത് ഓഫ് ചെയ്യൂ|turn off bluetooth", "bluetooth on aakku|turn on bluetooth", "वाईफ़ाई बंद करो|turn off wifi", "wifi band karo|turn off wifi", "ഈ പാട്ട് ഏതാണ്|what song is this", "यह गाना कौन सा है|what song is this", "ബാറ്ററി എത്രയുണ്ട്|how much battery do i have", "बैटरी कितनी है|how much battery do i have", "എനേബിൾ ഹാൻഡ്സ് ഫ്രീ മോഡ്|hands free", "Hands free mode ഓൺ ചെയ്യൂ|hands free", "ഹാൻഡ്സ് ഫ്രീ ഓഫ് ചെയ്യൂ|stop listening", "ഇനി കേൾക്കണ്ട|stop listening", "हैंड्स फ्री मोड चालू करो|hands free" }) { var p = x.Split('|'); check("voice: “" + p[0] + "” means “" + p[1] + "”, not “" + Meaning(p[0]) + "”", Meaning(p[0]) == p[1]); }
        foreach (string x in new[] { "രാവിലെ ആറരയ്ക്ക് അലാറം വെക്കൂ|set an alarm for 6:30 am", "നാളെ രാവിലെ ഏഴു മണിക്ക് അലാറം വെക്കൂ|set an alarm for 7 am tomorrow", "അഞ്ചു മണിക്ക് അലാറം വെക്കൂ|set an alarm for 5", "രാത്രി എട്ടു മണിക്ക് അമ്മയെ വിളിക്കാൻ ഓർമ്മിപ്പിക്കൂ|remind me to അമ്മയെ വിളിക്കാൻ at 8 pm", "പത്തു മിനിറ്റ് കഴിഞ്ഞ് ചായ എടുക്കാൻ ഓർമ്മിപ്പിക്കൂ|remind me to ചായ എടുക്കാൻ in 10 minutes", "അലാറം ഓഫ് ചെയ്യൂ|turn off my alarm", "ഏഴേകാലിന് അലാറം വെക്കൂ|set an alarm for 7:15", "सुबह साढ़े छह बजे का अलार्म लगाओ|set an alarm for 6:30 am", "पौने पाँच बजे का अलार्म लगाओ|set an alarm for 4:45", "रात आठ बजे माँ को फोन करने की याद दिलाओ|remind me to माँ को फोन करने at 8 pm", "रोज सुबह नौ बजे दवा लेने की याद दिलाओ|remind me every day at 9 am to दवा लेने", "subah saade chhe baje ka alarm lagao|set an alarm for 6:30 am", "ravile aaru manikku alarm vekku|set an alarm for 6 am", "ഒന്നര മണിക്കൂർ ടൈമർ വെക്കൂ|set a timer for 90 minutes", "മുപ്പത് സെക്കൻഡ് ടൈമർ വെക്കൂ|set a timer for 30 seconds", "അരമണിക്കൂർ ടൈമർ വെക്കൂ|set a timer for 30 minutes", "एक घंटे का टाइमर लगाओ|set a timer for 60 minutes", "दो मिनट तीस सेकंड का टाइमर लगाओ|set a timer for 150 seconds", "आधे घंटे बाद दवा लेने की याद दिलाओ|remind me to दवा लेने in 30 minutes", "ശബ്ദം പത്ത് കൂട്ടൂ|volume up by 10", "ശബ്ദം മുപ്പത് ആക്കൂ|volume 30", "आवाज़ आधी करो|volume 50", "പാട്ട് തുടരൂ|resume music", "set an alarm for 5 pm|set an alarm for 5 pm", "remind me to call mom at 5|remind me to call mom at 5" }) { var p = x.Split('|'); string got = Meaning(p[0]); check("voice: “" + p[0] + "” rings as “" + p[1] + "”" + (got == p[1] ? "" : ", not “" + got + "”"), got == p[1]); }
        check("voice: English, and Manglish however it is written", !Mixed("Heji nuch open Chrome and close Spotify") && !Mixed("Hey ji notch search for running shoes") && Mixed("Heji nuch Chrome open cheyyu") && Mixed("volume koottu") && Mixed("Chrome തുറക്കൂ") && Typed("Chrome thurakku") == "Chrome തുറക്കൂ" && !Mixed("play Bandits and Karoline"));
        var lost = hindi.Concat(malayalam).Select(r => r[1].Replace("#", "5")).Where(x => !x.Contains("{") && !Regex.IsMatch(x, "^(yes|no|thank you|stop listening|hands free)$") && HeyNotch.Steps(x) == null).Distinct().ToArray(); check("voice: every order they are turned into is one it knows " + string.Join(", ", lost), lost.Length == 0);
        check("voice: its name in other alphabets, and not a person's", Named("ഹെ ജീനോജ് ക്രോം തുറക്കൂ") && Named("हे जीनोज़ क्रोम") && Named("AG നോച്ച് Spotify തുറക്ക്") && Named("എ ജി നോച്ചു") && !Named("ഈ ജിനോജ് വന്നു") && !Named("ജിനോജ് വന്നു") && !Named("आज नाच देखा") && !Named("हे भगवान"));
        check("voice: apps by their sound in other alphabets", HeyNotch.Sound(Latin("ക്രോം")) == HeyNotch.Sound("chrome") && HeyNotch.Sound(Latin("കാൽക്കുലേറ്റർ")) == HeyNotch.Sound("calculator") && HeyNotch.Sound(Latin("यूट्यूब")) == HeyNotch.Sound("youtube") && HeyNotch.Sound(Latin("സ്പോട്ടിഫൈ")) == HeyNotch.Sound("spotify"));
    }
}
