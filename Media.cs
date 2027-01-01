using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>What plays, in any program that tells Windows about it: Spotify, a browser, a video player.</summary>
/// <param name="Position">In seconds, at the time <paramref name="At"/>.</param>
public sealed record Track(string Title, string Artist, string App, bool Playing, int Length, float Position, DateTime At, string Album = "")
{
    public static readonly Track None = new("", "", "", false, 0, 0, default);
    /// <summary>Where the song is, to the fraction of a second: for lines of lyrics.</summary>
    public float PositionAt(DateTime now) => (float)Math.Clamp(Position + (Playing ? (now - At).TotalSeconds : 0), 0, Length > 0 ? Length : 86_400);
    public int PositionNow(DateTime now) => (int)Math.Clamp(Position + (Playing ? (now - At).TotalSeconds : 0), 0, Length > 0 ? Length : 86_400);
    public string Line => Artist.Length > 0 ? $"{Artist} - {Title}" : Title;
}

/// <summary>
/// Reads and steers the media session of Windows, the one behind the volume pop-up. Done with plain COM calls,
/// because the ready-made library for them would double the size of the app.
/// </summary>
sealed class MediaWatch : IDisposable
{
    public volatile Track Now = Track.None;
    public volatile bool Enabled = true;
    /// <summary>Windows answers. Without it the title of Spotify's window has to do.</summary>
    public volatile bool Works;
    /// <summary>The picture of what plays, as the player gave it (a JPEG or PNG); null when it has none.</summary>
    public volatile byte[]? Cover;
    string _coverOf = "";
    int _coverLooks;

    readonly AutoResetEvent _wake = new(false);
    volatile string _command = "";
    volatile bool _closing;
    Thread? _thread;

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "media", Priority = ThreadPriority.BelowNormal };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <param name="command">toggle, next or previous</param>
    public void Do(string command) { _command = command; _wake.Set(); }

    void Run()
    {
        IntPtr manager = IntPtr.Zero;
        int failed = 0;
        while (!_closing)
        {
            _wake.WaitOne(Enabled ? 1000 : 5000);
            if (_closing) break;
            if (!Enabled) { Now = Track.None; continue; }
            try
            {
                if (manager == IntPtr.Zero) manager = Manager();
                string command = _command;
                _command = "";
                Look(manager, command);
                Works = true;
                failed = 0;
            }
            catch (Exception ex)
            {
                if (failed++ == 0) Log.Write("media: " + ex.Message);
                if (manager != IntPtr.Zero) Marshal.Release(manager);
                manager = IntPtr.Zero;
                Now = Track.None;
                Works = false;
                if (failed > 2) _wake.WaitOne(60_000);
            }
        }
        if (manager != IntPtr.Zero) Marshal.Release(manager);
    }

    // Positions in the interfaces of Windows.Media.Control. The first six belong to IUnknown and IInspectable.
    const int Request = 6, CurrentSession = 6, SourceApp = 6, Properties = 7, Timeline = 8, Playback = 9, Next = 16, Previous = 17, Toggle = 20;
    const int GetTitle = 6, GetArtist = 9, GetAlbum = 10, GetThumbnail = 15, GetStatus = 7, GetEnd = 7, GetPosition = 10, GetUpdated = 11, OpenRead = 6;

    static IntPtr Manager()
    {
        const string Name = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";
        Check(WindowsCreateString(Name, Name.Length, out IntPtr name));
        try
        {
            var id = new Guid("2050c4ee-11a0-57de-aed7-c97c70338245");
            Check(RoGetActivationFactory(name, ref id, out IntPtr factory));
            try { return Wait(Get(factory, Request)); }
            finally { Marshal.Release(factory); }
        }
        finally { WindowsDeleteString(name); }
    }

    void Look(IntPtr manager, string command)
    {
        IntPtr s = Get(manager, CurrentSession);
        if (s == IntPtr.Zero) { Now = Track.None; Cover = null; _coverOf = ""; return; }
        IntPtr props = IntPtr.Zero, play = IntPtr.Zero, line = IntPtr.Zero;
        try
        {
            if (command.Length > 0)
            {
                IntPtr op = Get(s, command switch { "next" => Next, "previous" => Previous, _ => Toggle });
                if (op != IntPtr.Zero) Marshal.Release(op);
            }
            props = Wait(Get(s, Properties));
            play = Get(s, Playback);
            line = Get(s, Timeline);
            Check(Method<GetInt>(play, GetStatus)(play, out int status));
            Check(Method<GetLong>(line, GetEnd)(line, out long end));
            Check(Method<GetLong>(line, GetPosition)(line, out long position));
            Check(Method<GetLong>(line, GetUpdated)(line, out long updated));
            bool playing = status == 4;
            // A player that has not reported for long, or never, says nothing about where it is.
            var at = updated > 0 && updated < DateTime.MaxValue.Ticks - 504911232000000000 ? DateTime.FromFileTimeUtc(updated).ToLocalTime() : default;
            if (at.Year < 2020) at = DateTime.Now;
            string title = Text(props, GetTitle);
            Now = title.Length == 0 ? Track.None : new Track(title, Text(props, GetArtist), App(Text(s, SourceApp)), playing, (int)(end / 10_000_000), position / 1e7f, at, Text(props, GetAlbum));
            LookAtCover(props, Now);
        }
        finally { foreach (IntPtr p in new[] { props, play, line, s }) if (p != IntPtr.Zero) Marshal.Release(p); }
    }

    /// <summary>
    /// The cover, read when the song changes and twice more in the seconds after: players often send the
    /// new picture a moment after the new title.
    /// </summary>
    void LookAtCover(IntPtr props, Track t)
    {
        string key = t.Title + "\n" + t.Artist + "\n" + t.Album;
        if (key != _coverOf) { (_coverOf, _coverLooks) = (key, 0); Cover = null; }
        if (t.Title.Length == 0 || _coverLooks > 4) return;
        if (_coverLooks++ % 2 != 0) return;
        try
        {
            if (ReadCover(props) is { Length: > 0 } bytes && !(Cover is { } old && old.AsSpan().SequenceEqual(bytes))) Cover = bytes;
        }
        catch (Exception ex) { if (_coverLooks == 1) Log.Write("media: no cover, " + ex.Message); }
    }

    /// <summary>The bytes of the picture behind the media properties' Thumbnail. Null when there is none.</summary>
    static byte[]? ReadCover(IntPtr props)
    {
        IntPtr thumb = Get(props, GetThumbnail);
        if (thumb == IntPtr.Zero) return null;
        try
        {
            IntPtr stream = Wait(Get(thumb, OpenRead));
            if (stream == IntPtr.Zero) return null;
            try
            {
                var id = new Guid("0000000c-0000-0000-C000-000000000046"); // IStream
                Check(CreateStreamOverRandomAccessStream(stream, ref id, out IntPtr com));
                try
                {
                    var read = Method<ReadBytes>(com, 3);
                    using var all = new MemoryStream();
                    var buffer = new byte[65536];
                    while (all.Length < 8 << 20)
                    {
                        Check(read(com, buffer, buffer.Length, out int n));
                        if (n <= 0) break;
                        all.Write(buffer, 0, n);
                    }
                    return all.Length > 0 && all.Length < 8 << 20 ? all.ToArray() : null;
                }
                finally { Marshal.Release(com); }
            }
            finally { Marshal.Release(stream); }
        }
        finally { Marshal.Release(thumb); }
    }

    delegate int ReadBytes(IntPtr self, [Out] byte[] buffer, int count, out int read);

    /// <summary>Is this the program whose music or video Windows shows, playing or paused?</summary>
    internal bool From(string process) => Now.App is { Length: > 0 } app && app.Equals(App(process + ".exe"), StringComparison.OrdinalIgnoreCase);

    /// <summary>Music players by the name of their process: never a game, and never slowed down, or the sound would crackle.</summary>
    internal static readonly string[] MusicPlayers =
    {
        "Spotify", "spotifast", "foobar2000", "AIMP", "winamp", "MusicBee", "MediaMonkey", "TIDAL", "Deezer", "iTunes", "AppleMusic",
        "Cider", "Amazon Music", "YouTube Music", "Plexamp",
    };

    /// <summary>"Spotify.exe" and "Microsoft.ZuneMusic_8wekyb3d8bbwe!App" as people know them.</summary>
    internal static string App(string id)
    {
        string s = id.Split('!')[0].Split('_')[0];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
        s = s.Split('\\', '/', '.')[^1];
        if (s.Contains("Spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        return s.ToLowerInvariant() switch { "zunemusic" => "Media Player", "msedge" => "Edge", "chrome" => "Chrome", "firefox" or "308046b0af4a39cb" => "Firefox", _ => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : "" };
    }

    delegate int GetPtr(IntPtr self, out IntPtr value);
    delegate int GetInt(IntPtr self, out int value);
    delegate int GetLong(IntPtr self, out long value);

    static T Method<T>(IntPtr o, int slot) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size));

    static IntPtr Get(IntPtr o, int slot)
    {
        Check(Method<GetPtr>(o, slot)(o, out IntPtr v));
        return v;
    }

    static string Text(IntPtr o, int slot)
    {
        IntPtr h = Get(o, slot);
        if (h == IntPtr.Zero) return "";
        try { return Marshal.PtrToStringUni(WindowsGetStringRawBuffer(h, out uint n), (int)n); }
        finally { WindowsDeleteString(h); }
    }

    /// <summary>Waits for an operation and takes its result.</summary>
    static IntPtr Wait(IntPtr op)
    {
        try
        {
            var id = new Guid("00000036-0000-0000-C000-000000000046"); // IAsyncInfo
            Check(Marshal.QueryInterface(op, in id, out IntPtr info));
            try
            {
                for (int i = 0; ; i++)
                {
                    Check(Method<GetInt>(info, 7)(info, out int status));
                    if (status == 1) break;
                    if (status != 0) throw new InvalidOperationException("the player did not answer");
                    if (i > 200) throw new TimeoutException("the player took too long");
                    Thread.Sleep(10);
                }
            }
            finally { Marshal.Release(info); }
            return Get(op, 8);
        }
        finally { Marshal.Release(op); }
    }

    static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }

    public void Dispose() { _closing = true; _wake.Set(); }

    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out IntPtr h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
    [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr h, out uint length);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name, ref Guid id, out IntPtr factory);
    [DllImport("shcore.dll")] static extern int CreateStreamOverRandomAccessStream(IntPtr stream, ref Guid id, out IntPtr com);
}
