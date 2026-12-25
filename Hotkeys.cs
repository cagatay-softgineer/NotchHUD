using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>The global shortcuts: what each one does, its default keys, and registering them with Windows.</summary>
sealed class Hotkeys
{
    /// <param name="Id">Name in config.json and number order for Windows.</param>
    public sealed record Command(string Id, string Name, string Default);

    public static readonly Command[] Commands =
    {
        new("profile", "Next profile", "Ctrl+Alt+F7"),
        new("wide", "Wide detail bar", "Ctrl+Alt+F8"),
        new("show", "Show / hide the notch", "Ctrl+Alt+F9"),
        new("bench", "Start / stop a benchmark", "Ctrl+Alt+F10"),
        new("panel", "Details panel", "Ctrl+Alt+F11"),
        new("cockpit", "Cockpit on the second screen", "Ctrl+Alt+F6"),
    };

    readonly IntPtr _wnd;
    readonly Config _config;
    readonly HashSet<string> _taken = new();
    bool _active;

    public Hotkeys(IntPtr wnd, Config config) { _wnd = wnd; _config = config; }

    /// <summary>The keys set for a command, "" when it has none.</summary>
    public static string For(Config c, string id) =>
        c.Hotkeys.TryGetValue(id, out string? keys) ? keys : Commands.First(x => x.Id == id).Default;

    /// <summary>The command's keys as a menu suffix: "  (Ctrl+Alt+F9)", or "" when it has none.</summary>
    public static string Hint(Config c, string id) => For(c, id) is { Length: > 0 } k ? $"  ({k})" : "";

    /// <summary>True when another program already uses this command's keys.</summary>
    public bool Taken(string id) => _taken.Contains(id);

    public void Register()
    {
        Release();
        _taken.Clear();
        for (int i = 0; i < Commands.Length; i++)
        {
            string id = Commands[i].Id;
            Problems.Over("own-hotkey", id);
            if (!TryParse(For(_config, id), out uint mods, out Keys key)) continue;
            if (!RegisterHotKey(_wnd, i + 1, mods | 0x4000 /* no repeat */, (uint)key))
            {
                _taken.Add(id);
                Problems.Going("own-hotkey", $"{For(_config, id)} ({Commands[i].Name}) does nothing: another program uses it", 1, same: id);
            }
        }
        _active = true;
    }

    public void Release()
    {
        if (!_active) return;
        for (int i = 0; i < Commands.Length; i++) UnregisterHotKey(_wnd, i + 1);
        _active = false;
    }

    /// <summary>The command behind a WM_HOTKEY message, or "".</summary>
    public static string FromMessage(int id) => id >= 1 && id <= Commands.Length ? Commands[id - 1].Id : "";

    // ------------------------------------------------------------- text form

    static readonly HashSet<Keys> ModifierKeys = new()
        { Keys.ControlKey, Keys.LControlKey, Keys.RControlKey, Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey, Keys.Menu, Keys.LMenu, Keys.RMenu, Keys.LWin, Keys.RWin, Keys.None };

    /// <summary>"Ctrl+Alt+F9" for a key press, or null when it cannot be a shortcut (no modifier, or only modifiers).</summary>
    public static string? Describe(Keys pressed)
    {
        Keys key = pressed & Keys.KeyCode;
        if (ModifierKeys.Contains(key)) return null;
        bool ctrl = (pressed & Keys.Control) != 0, alt = (pressed & Keys.Alt) != 0, shift = (pressed & Keys.Shift) != 0;
        // A bare key, or Shift with a key, would be taken away from every other program. F13 and up exist only for this.
        if (!ctrl && !alt && key is < Keys.F13 or > Keys.F24) return null;
        return (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + key;
    }

    public static bool TryParse(string? text, out uint mods, out Keys key)
    {
        mods = 0;
        key = Keys.None;
        foreach (string part in (text ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "alt": mods |= 1; break;
                case "ctrl": mods |= 2; break;
                case "shift": mods |= 4; break;
                default:
                    if (key != Keys.None || !Enum.TryParse(part, true, out key) || !Enum.IsDefined(key) || ModifierKeys.Contains(key)) { key = Keys.None; return false; }
                    break;
            }
        }
        return key != Keys.None;
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
