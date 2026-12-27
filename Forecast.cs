namespace NotchHUD;

/// <summary>
/// Says when video memory will be full. Most games fill it quickly and then stop short of the top, because they
/// keep to a budget of their own. A straight line through the last half minute mistakes that for running out, so
/// this looks at whether the climb slows down, at where it stopped before, and at how far earlier sessions got.
/// </summary>
sealed class VramForecast
{
    const int Span = 100;     // seconds looked at
    const int Half = 46;      // the climb in the first half against the second
    const float Full = 95;    // percent that counts as full, as in the alert

    readonly float[] _ring = new float[Span];
    int _n, _climbing, _pause;
    float _wrongAt, _last;

    /// <summary>One reading a second. Seconds until it is full, NaN when nothing points to that.</summary>
    public float Update(float usedMB, float totalMB, Knowledge know)
    {
        if (!(totalMB > 0) || float.IsNaN(usedMB)) return float.NaN;
        float now = usedMB / totalMB * 100;
        // A new level or another card load: what came before says nothing about what comes.
        if (_n > 0 && now < _last - 6) _n = _climbing = 0;
        _last = now;
        _ring[_n++ % Span] = now;
        if (_pause > 0) _pause--;
        if (_n < Span || now < 75 || now >= Full) { _climbing = 0; return float.NaN; }

        float At(int ago) { float s = 0; for (int i = 0; i < 8; i++) s += _ring[(_n - 1 - ago - i) % Span]; return s / 8; } // eight seconds smoothed
        float early = (At(Half) - At(2 * Half)) / Half, late = (At(0) - At(Half)) / Half; // percent a second
        bool climbs = late > 0.012f && At(0) - At(16) > late * 16 * 0.5f;
        _climbing = climbs ? _climbing + 1 : Math.Max(0, _climbing - 4);
        if (_climbing < 12 || _pause > 0) return float.NaN;

        // It stopped below the top before: only going clearly beyond that is news.
        if (_wrongAt > 0 && now < _wrongAt + 1.5f) return float.NaN;
        // The same for what earlier sessions got to, also when that was all of it: the game fills the card, and that is known.
        if (know.VramReach > 0 && now < know.VramReach + 1) return float.NaN;

        float left = Full + 1 - now, eta = left / late;
        if (late < early * 0.92f)
        {
            // Slowing down: carried on like that, it comes to rest this much higher.
            float keep = Math.Max(0.02f, late / early), tau = Half / -MathF.Log(keep), now2 = late * MathF.Exp(-Half / 2f / tau), rest = now2 * tau;
            if (rest < left * 1.3f) return float.NaN;
            eta = tau * -MathF.Log(1 - left / rest);
        }
        return eta;
    }

    /// <summary>The last forecast did not come true: remember how far it got.</summary>
    public void WasWrong() { _wrongAt = Math.Max(_wrongAt, _last); _pause = 120; }
}
