namespace NotchHUD;

/// <summary>What the notch does for music, voice chat, streams and the phone view.</summary>
sealed partial class NotchWindow
{
    readonly MediaWatch _media = new();
    readonly LyricsSource _lyrics = new();
    TeamSpeakLink? _teamSpeak;
    DiscordLink? _discord;
    ObsLink? _obs;
    TwitchLink? _twitch;
    PhoneServer? _phone;

    /// <summary>Starts and stops the connections as the settings say. Changes nothing when they are as they were.</summary>
    void UseLinks()
    {
        if (_preview) return;
        void Keep(Action change) { try { BeginInvoke(() => { change(); _config.Save(); }); } catch (InvalidOperationException) { } }
        if (_config.TeamSpeak) _teamSpeak ??= new TeamSpeakLink(() => Secret.Show(_config.TeamSpeakKey), key => Keep(() => _config.TeamSpeakKey = Secret.Hide(key)));
        _teamSpeak?.Use(_config.TeamSpeak ? "on" : "");
        bool discord = _config.Discord && _config.DiscordId.Length > 0 && _config.DiscordSecret.Length > 0;
        if (discord) _discord ??= new DiscordLink(() => (_config.DiscordId, Secret.Show(_config.DiscordSecret), Secret.Show(_config.DiscordToken)), t => Keep(() => _config.DiscordToken = Secret.Hide(t)));
        _discord?.Use(discord ? _config.DiscordId + _config.DiscordSecret : "");
        if (_config.Obs) _obs ??= new ObsLink(() => (_config.ObsPort, Secret.Show(_config.ObsPassword)));
        _obs?.Use(_config.Obs ? _config.ObsPort + _config.ObsPassword : "");
        string channel = TwitchLink.Tidy(_config.Twitch);
        if (channel.Length > 0) _twitch ??= new TwitchLink(() => _config.Twitch);
        _twitch?.Use(channel);

        if (_config.Phone && _config.PhoneKey.Length < 16) { _config.PhoneKey = PhoneServer.NewKey(); _config.Save(); }
        string phone = _config.Phone ? $"{_config.PhonePort}|{_config.PhoneKey}" : "";
        if (_phone != null && _phone.With != phone) { _phone.Dispose(); _phone = null; }
        if (phone.Length > 0 && _phone == null) _phone = new PhoneServer(_config.PhonePort, _config.PhoneKey, action => { try { BeginInvoke(() => { if (action.StartsWith("media ")) _media.Do(action[6..]); }); } catch (InvalidOperationException) { } });
    }

    void CloseLinks()
    {
        _media.Dispose();
        _teamSpeak?.Dispose(); _discord?.Dispose(); _obs?.Dispose(); _twitch?.Dispose(); _phone?.Dispose();
    }

    VoiceRoom VoiceNow()
    {
        var a = _discord?.Room ?? VoiceRoom.None;
        var b = _teamSpeak?.Room ?? VoiceRoom.None;
        // In both at once: the one where more is going on.
        if (a.People.Count > 0 && b.People.Count > 0) return b.People.Any(p => p.Talking) && !a.People.Any(p => p.Talking) ? b : a;
        if (a.People.Count + b.People.Count > 0) return a.People.Count > 0 ? a : b;
        string note = _teamSpeak is { Trouble.Length: > 0 } && _config.TeamSpeak ? _teamSpeak.Trouble : _discord is { Trouble.Length: > 0 } && _config.Discord ? _discord.Trouble : "";
        return note.Length > 0 ? VoiceRoom.None with { Note = note } : _config.TeamSpeak || _config.Discord ? VoiceRoom.None with { Note = "Not in a voice channel" } : VoiceRoom.None;
    }

    StreamState StreamNow()
    {
        var s = _obs?.State ?? StreamState.None;
        if (_twitch is { } t && TwitchLink.Tidy(_config.Twitch) is { Length: > 0 } channel) s = s with { Channel = channel, Chat = t.Chat, ChatPerMin = t.PerMinute };
        if (_config.Obs && !s.Obs) s = s with { Note = _obs?.Trouble ?? "" };
        return s;
    }

    /// <summary>Cards with something to show that the standard arrangement does not have.</summary>
    List<string> ExtraCards()
    {
        var list = new List<string>();
        if (_config.NowPlaying && _media.Now.Title.Length > 0) _mediaSeen = Environment.TickCount64;
        // It stays for a while after the music ends, so the cards do not jump about between two songs.
        if (_mediaSeen > 0 && Environment.TickCount64 - _mediaSeen < 600_000) list.Add("media");
        if (_config.TeamSpeak || _config.Discord) list.Add("voice");
        if (_config.Obs || _config.Twitch.Length > 0) list.Add("stream");
        return list;
    }
    long _mediaSeen;

    /// <summary>How each connection is doing, for the settings.</summary>
    public string LinkState(string which)
    {
        (bool on, Link? link) = which switch
        {
            "teamspeak" => (_config.TeamSpeak, (Link?)_teamSpeak), "discord" => (_config.Discord, _discord), "obs" => (_config.Obs, _obs), _ => (TwitchLink.Tidy(_config.Twitch).Length > 0, _twitch),
        };
        return !on ? "" : link == null ? "Not set up yet" : link.Connected ? "Connected" : link.Trouble.Length > 0 ? link.Trouble : "Connecting…";
    }

    public string PhoneAddress => _phone?.Address ?? "";
    public string PhoneTrouble => _phone?.Trouble ?? "";
}
