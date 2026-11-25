namespace CtuApp.Services;

/// <summary>
/// Paměťová cache dat záložek (Polička, Akce) a stav synchronizace streaku.
/// Záložky Shellu volají OnAppearing při každém přepnutí; díky cache se data ze serveru
/// stahují jen tehdy, když jsou starší než <see cref="DefaultTtl"/> nebo když je někdo zneplatnil
/// (změna knihy, návrat z pozadí). Singleton (MauiProgram), žije po dobu běhu procesu.
/// </summary>
public sealed class DataCache
{
    /// <summary>Jak dlouho jsou data záložky čerstvá (pak se při zobrazení obnoví na pozadí).</summary>
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(3);

    /// <summary>Po neúspěšné synchronizaci streaku se další pokus udělá nejdřív za tuto dobu.</summary>
    public static readonly TimeSpan StreakRetryDelay = TimeSpan.FromMinutes(1);

    public const string ShelfKey = "shelf";
    public const string EventsKey = "events";
    public const string EventFiltersKey = "eventFilters";

    private sealed record Entry(object Value, DateTime LoadedAtUtc);

    private readonly object _lock = new();
    private readonly Dictionary<string, Entry> _entries = new();

    /// <summary>Vrátí hodnotu, jen pokud je čerstvá (nezneplatněná a mladší než TTL).</summary>
    public bool TryGetFresh<T>(string key, out T? value, TimeSpan? ttl = null) where T : class
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var e) && e.Value is T v
                && DateTime.UtcNow - e.LoadedAtUtc < (ttl ?? DefaultTtl))
            {
                value = v;
                return true;
            }
        }
        value = null;
        return false;
    }

    /// <summary>Vrátí poslední známou hodnotu, i když už je stará (pro okamžité zobrazení před obnovou).</summary>
    public T? GetAny<T>(string key) where T : class
    {
        lock (_lock)
        {
            return _entries.TryGetValue(key, out var e) ? e.Value as T : null;
        }
    }

    public void Set(string key, object value)
    {
        lock (_lock)
        {
            _entries[key] = new Entry(value, DateTime.UtcNow);
        }
    }

    /// <summary>Označí data jako stará: příští zobrazení je stáhne znovu, mezitím lze ukázat poslední známá.</summary>
    public void Invalidate(string key)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var e))
                _entries[key] = e with { LoadedAtUtc = DateTime.MinValue };
        }
    }

    // ── Streak ────────────────────────────────────────────────────────────

    private bool _streakSyncNeeded = true;          // první zobrazení Deníku po startu procesu
    private DateTime _lastStreakAttemptUtc = DateTime.MinValue;

    /// <summary>Vyvolá se, když je potřeba streak znovu stáhnout (např. návrat z pozadí).</summary>
    public event EventHandler? StreakSyncRequested;

    /// <summary>Streak se synchronizuje jen po startu, po návratu z pozadí a po neúspěchu (s odstupem).</summary>
    public bool ShouldSyncStreak
    {
        get
        {
            lock (_lock)
            {
                return _streakSyncNeeded && DateTime.UtcNow - _lastStreakAttemptUtc >= StreakRetryDelay;
            }
        }
    }

    public void MarkStreakSyncAttempt(bool success)
    {
        lock (_lock)
        {
            _lastStreakAttemptUtc = DateTime.UtcNow;
            if (success) _streakSyncNeeded = false;
        }
    }

    /// <summary>Vyžádá novou synchronizaci streaku (OnResume, změna dne…).</summary>
    public void RequestStreakSync()
    {
        lock (_lock)
        {
            _streakSyncNeeded = true;
            _lastStreakAttemptUtc = DateTime.MinValue;
        }
        StreakSyncRequested?.Invoke(this, EventArgs.Empty);
    }
}
