namespace NotchHUD;

/// <summary>Timed lyrics: reading LRC, the three lines around a moment, and the background search. "online" also asks lrclib.net.</summary>
static class LyricsTestsMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + w); }
    }

    static bool Wait(Func<bool> f, int ms = 6000)
    {
        var t = System.Diagnostics.Stopwatch.StartNew();
        while (t.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(20); }
        return f();
    }

    public static int Main(string[] args)
    {
        // ---- reading LRC
        var l = Lyrics.Parse("[ar:Someone]\n[ti:Song]\n[00:01.50]one\n[00:04.00][00:20.25]two and again\n[00:07.123] three \n[00:09.0]\nnot timed\n[01:00]four");
        Is(l != null && l.Lines.Count == 6, "six lines from five, tags and untimed text left out");
        Is(l!.Lines[0] == new LyricLine(1.5f, "one") && l.Lines[1].Text == "two and again" && l.Lines[2].Text == "three" && Math.Abs(l.Lines[2].At - 7.123f) < 0.001f, "times and words");
        Is(l.Lines[3].Text == "" && l.Lines[4].At == 20.25f && l.Lines[5].At == 60, "a pause, a repeated line in order, minutes without fraction");
        Is(Lyrics.Parse("[offset:+500]\n[00:02.00]soon")!.Lines[0].At == 1.5f && Lyrics.Parse("[offset:-1000]\n[00:02.00]late")!.Lines[0].At == 3f, "offset in milliseconds");
        Is(Lyrics.Parse(null) == null && Lyrics.Parse("") == null && Lyrics.Parse("just words\nno times") == null, "nothing timed is no lyrics");
        Is(Lyrics.Parse("\r\n[00:01.00]crlf\r\n")!.Lines[0].Text == "crlf", "Windows line ends");

        // ---- the three lines
        Is(l.Around(0) == ("", "♪", "one"), "before the first line");
        Is(l.Around(1.5f) == ("", "one", "two and again"), "first line, nothing before");
        Is(l.Around(5) == ("one", "two and again", "three"), "middle");
        Is(l.Around(8) == ("two and again", "three", "♪") && l.Around(9.5f) == ("three", "♪", "two and again"), "a pause shows as a note");
        Is(l.Around(500) == ("two and again", "four", ""), "last line, nothing after");
        Is(l.Index(-1) == -1 && l.Index(4) == 1 && l.Index(3.999f) == 0, "index at the edges");

        var tr = new Track("t", "a", "x", true, 200, 10.25f, new DateTime(2026, 1, 1));
        Is(Math.Abs(tr.PositionAt(new DateTime(2026, 1, 1).AddSeconds(1.5)) - 11.75f) < 0.01f && tr.PositionAt(new DateTime(2027, 1, 1)) == 200, "position to the fraction, never past the end");
        Is((tr with { Playing = false }).PositionAt(new DateTime(2026, 1, 1).AddSeconds(30)) == 10.25f, "paused stands still");

        // ---- timed words
        var w = Lyrics.Parse("[00:10.00]<00:10.00>Every <00:10.50>word  <00:11.00>here <00:12.00>\n[00:20.00]plain line\n[00:30.00]sung <00:31.00>late")!;
        var wl = w.Lines[0];
        Is(wl.Text == "Every word  here" && wl.Words is { Count: 3 } && wl.End == 12, "words are read, the time at the end is when the line ends: " + wl.Text);
        Is(wl.Words!.Select(x => wl.Text.Substring(x.Start, x.Length)).SequenceEqual(new[] { "Every", "word", "here" }) && wl.Words![1].At == 10.5f, "each word knows where it is and when");
        Is(w.Lines[1].Words == null && float.IsNaN(w.Sung(1, 21)), "a line without them has none");
        Is(w.Lines[2].Text == "sung late" && w.Lines[2].Words is { Count: 1 } && w.Lines[2].Words![0].Start == 5, "words before the first time are sung with the line");
        Is(w.Sung(0, 9) == 0 && Math.Abs(w.Sung(0, 10.25f) - 2.5f) < 0.01f && w.Sung(0, 10.6f) > 6 && w.Sung(0, 10.6f) < 10, "lit up as far as it is sung");
        Is(w.Sung(0, 10.49f) <= 5 && w.Sung(0, 11.5f) > 12 && w.Sung(0, 15) == wl.Text.Length, "a word done waits for the next, the last ends the line");
        Is(w.EndOf(0) == 20 && w.EndOf(2) == 36, "where a line ends");
        var again = Lyrics.Parse("[00:05.00][01:05.00]<00:05.00>la <00:05.50>la")!;
        Is(again.Lines[1].Words![1].At == 65.5f, "a line sung again moves its words along");
        Is(Lyrics.Parse("[offset:+1000]\n[00:05.00]<00:05.00>a <00:06.00>b")!.Lines[0].Words![1].At == 5f, "the offset moves words too");
        Is(Lyrics.Parse("[00:05.00]<bad>text <00:06")!.Lines[0].Words == null, "something that only looks like a time is text");

        // ---- guessed words, for karaoke on lines that time only the line
        Is(w.Guess(0, 10.25f) == w.Sung(0, 10.25f), "timed words are not guessed");
        var plain = Lyrics.Parse("[00:10.00]Welcome to the party where everybody dies at the end\n[00:20.00]quick\n[00:20.50]\n[00:30.00]x")!;
        int n0 = plain.Lines[0].Text.Length;
        Is(plain.Guess(0, 9.9f) == 0 && plain.Guess(0, 10.5f) > 0 && plain.Guess(0, 10.5f) < n0 / 2f, $"a plain line is guessed from its start: {plain.Guess(0, 10.5f):0.0}");
        Is(plain.Guess(0, 13) < plain.Guess(0, 14) && plain.Guess(0, 16.5f) == n0 && plain.Guess(0, 19) == n0, $"at about eleven letters a second, then done: {plain.Guess(0, 13):0.0}, {plain.Guess(0, 16.5f):0.0}");
        Is(plain.Guess(1, 20.46f) == 5, "a short line is done before the next begins");
        Is(float.IsNaN(plain.Guess(2, 21)) && float.IsNaN(plain.Guess(-1, 5)), "a pause, or before the first line, has no words");
        Is(Lyrics.Words("  two  words ").SequenceEqual(new[] { (2, 3), (7, 5) }) && Lyrics.Words("").Count == 0, "words are found between the spaces");

        // ---- the background search, with a stand-in for the site
        int asked = 0;
        bool fail = true;
        var src = new LyricsSource(async (t, _) =>
        {
            Interlocked.Increment(ref asked);
            await Task.Delay(30);
            if (t.Title == "down" && fail) throw new HttpRequestException("offline");
            return t.Title == "none" ? null : "[00:01.00]hello\n[00:02.00]world";
        });
        var song = new Track("song", "artist", "Spotifast", true, 180, 0, DateTime.Now, "album");
        Is(src.For(song) == null, "first look answers at once, without waiting");
        Is(Wait(() => src.For(song) != null) && src.For(song)!.Lines.Count == 2, "found in the background");
        Is(asked == 1, "asked once for one song, however often it is drawn");
        Is(src.For(song with { Position = 99, Playing = false }) != null && asked == 1, "the same song paused or later is the same song");
        Is(src.For(song with { Length = 181 }) == null && Wait(() => asked == 2), "another length is another version");

        var none = song with { Title = "none" };
        src.For(none);
        Is(Wait(() => asked == 3) && Wait(() => { Thread.Sleep(80); return src.For(none) == null; }) && asked == 3, "no lyrics: not asked again");
        Is(src.For(song with { Artist = "" }) == null && src.For(Track.None) == null && asked == 3, "no artist: never asked (videos, radio)");

        var down = song with { Title = "down" };
        src.For(down);
        Is(Wait(() => asked == 4), "asked for a song while offline");
        Thread.Sleep(100);
        fail = false;
        Is(src.For(down) == null && asked == 4, "after a failure, not asked again at once");

        for (int i = 0; i < 120; i++) src.For(song with { Title = "many " + i });
        Is(Wait(() => asked == 124, 15000), "120 more songs asked for");
        Is(Wait(() => src.For(song) != null || asked > 124), "still knows or finds the first song after many");

        // ---- the real site (run.ps1 -Online)
        if (args.Contains("online"))
        {
            var real = new LyricsSource();
            var famous = new Track("Never Gonna Give You Up", "Rick Astley", "Spotify", true, 213, 0, DateTime.Now, "Whenever You Need Somebody");
            real.For(famous);
            Is(Wait(() => real.For(famous) != null, 20000), "lrclib.net has a well-known song");
            var got = real.For(famous);
            Console.WriteLine($"lrclib: {got?.Lines.Count ?? 0} lines, first at {got?.Lines.FirstOrDefault()?.At:0.0} s");
            Is(got is { Lines.Count: > 20 } && got.Lines.Zip(got.Lines.Skip(1)).All(p => p.First.At <= p.Second.At), "many lines, in order");
            // As Spotifast sends it: every artist in one field, the guest in the title. The exact match has no timed lyrics there.
            var guests = new Track("WELCOME (feat. Eminem)", "IDK, Eminem, J Dilla", "Spotifast", true, 162, 0, DateTime.Now, "WELCOME (feat. Eminem)");
            real.For(guests);
            Is(Wait(() => real.For(guests) != null, 20000), "a song with several artists in one field");
            var nothing = new Track("zz no such song qq " + Guid.NewGuid().ToString("N")[..8], "nobody at all", "Spotify", true, 61, 0, DateTime.Now);
            real.For(nothing);
            Thread.Sleep(6000);
            Is(real.For(nothing) == null, "an unknown song has none");
        }

        Console.WriteLine($"lyrics: {ok} ok, {bad} failed");
        return bad == 0 ? 0 : 1;
    }
}
