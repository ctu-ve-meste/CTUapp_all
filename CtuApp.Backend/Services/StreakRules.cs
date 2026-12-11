namespace CtuApp.Backend.Services;

/// <summary>Stav čtenářské série: délka, počet kapek (streak freeze) a poslední den čtení (pražský kalendářní den).</summary>
public readonly record struct StreakState(int Streak, int Freezes, DateOnly LastReadDay);

/// <summary>Co se uživateli stalo v noci po dni, kdy nečetl (podle toho se posílá push).</summary>
public enum NightlyOutcome
{
    /// <summary>Nic – četl, nebo série už dřív skončila.</summary>
    None,
    /// <summary>Zmeškaný den pokryla kapka.</summary>
    FreezeUsed,
    /// <summary>Kapky došly, série skončila.</summary>
    StreakLost,
}

/// <summary>
/// Pravidla série čtení na jednom místě (dřív rozdělená mezi controller a noční worker, který je
/// počítal každý jinak a kapky strhával dvakrát).
///
/// <list type="bullet">
/// <item>Den čtení je kalendářní den v Europe/Prague (ne UTC): čtení v 0:30 našeho času patří do nového dne.</item>
/// <item>Uložený stav se mění jen při „Čtu“. Zmeškané dny se odečítají „líně“ (<see cref="Project"/>):
///   Kapky se spotřebují až při „Čtu“, jedna za každý zmeškaný den. Když by kapky mezeru nepokryly celou,
///   série začne od 1 a kapky zůstanou (zbytečně se neplýtvá).
///   Noční worker už do DB nezapisuje, jen posílá upozornění – nemůže tak nic strhnout podruhé.</item>
/// <item>Víc „Čtu“ za jeden den nic nemění.</item>
/// <item>Každých 50 dní série přidá 1 kapku (bez horního limitu, jako dřív).</item>
/// </list>
/// </summary>
public static class StreakRules
{
    public const int FreezeAwardEveryDays = 50;
    public const int NewUserFreezes = 1;

    /// <summary>Pásmo, ve kterém se počítá den čtení. Vyhledá se jednou při startu.</summary>
    public static TimeZoneInfo Zone => Resolved.Zone;

    /// <summary>true, pokud systém nemá tzdata a použilo se vestavěné pravidlo SEČ/SELČ.</summary>
    public static bool UsingBuiltInZone => Resolved.BuiltIn;

    private static readonly (TimeZoneInfo Zone, bool BuiltIn) Resolved = ResolvePragueZone();

    /// <summary>Dnešní den čtení v Praze pro daný okamžik.</summary>
    public static DateOnly LocalDay(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Zone).DateTime);

    /// <summary>Den z DB (sloupec timestamptz, ukládá se jako půlnoc UTC daného data).</summary>
    public static DateOnly FromStored(DateTime stored) => DateOnly.FromDateTime(stored);

    /// <summary>Den do DB: půlnoc UTC, takže JSON zůstává „YYYY-MM-DDT00:00:00Z“ jako dřív (appky berou prvních 10 znaků).</summary>
    public static DateTime ToStored(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    /// <summary>Stav nového uživatele: bez série, 1 kapka, „naposledy četl včera“ (první čtení dá sérii 1).</summary>
    public static StreakState NewUser(DateOnly today) => new(0, NewUserFreezes, today.AddDays(-1));

    /// <summary>Počet celých dnů bez čtení mezi posledním čtením a dnešním dnem (dnešek se nepočítá).</summary>
    public static int Missed(StreakState s, DateOnly today) => Math.Max(0, today.DayNumber - s.LastReadDay.DayNumber - 1);

    /// <summary>
    /// Stav, který se ukazuje v den <paramref name="today"/> (před případným dnešním čtením). Kapky se tu NEodečítají:
    /// spotřebují se až při „Čtu“. Mění se jen to, jestli série ještě žije – když zmeškaných dnů je víc než kapek,
    /// ukáže se série 0 (kapky zůstávají). Neukládá se.
    /// </summary>
    public static StreakState Project(StreakState s, DateOnly today)
    {
        if (s.Streak <= 0) return s with { Streak = 0 };
        return Missed(s, today) <= s.Freezes ? s : s with { Streak = 0 };
    }

    /// <summary>
    /// Zápis „dnes jsem četl“. Kapky se spotřebují teprve tady, a jen tolik, kolik je potřeba k pokrytí mezery.
    /// Když mezeru nepokryjí všechny, série začne od 1 a kapky zůstanou.
    /// </summary>
    public static StreakState Read(StreakState s, DateOnly today)
    {
        // Stejný den (nebo uložený den v budoucnu, např. po posunu hodin) → beze změny.
        if (s.LastReadDay >= today) return s;

        var missed = Missed(s, today);
        var freezes = s.Freezes;
        var streak = 0;
        if (s.Streak > 0 && missed <= freezes)
        {
            freezes -= missed;
            streak = s.Streak;
        }
        streak += 1;
        if (streak % FreezeAwardEveryDays == 0) freezes += 1;
        return new StreakState(streak, freezes, today);
    }

    /// <summary>
    /// Dny, které při „Čtu“ v den <paramref name="today"/> pokryly kapky (zmeškané dny mezi posledním čtením a dneškem).
    /// Prázdné, když série neběžela, mezeru kapky nepokryly, nebo se dnes už četlo.
    /// </summary>
    public static IReadOnlyList<DateOnly> FrozenDays(StreakState s, DateOnly today)
    {
        if (s.LastReadDay >= today || s.Streak <= 0) return [];
        var missed = Missed(s, today);
        if (missed == 0 || missed > s.Freezes) return [];
        return Enumerable.Range(1, missed).Select(i => s.LastReadDay.AddDays(i)).ToList();
    }

    /// <summary>
    /// Výsledek noci, která právě uzavřela den <c>today - 1</c>. Volá se po půlnoci pražského času.
    /// <paramref name="after"/>: při <see cref="NightlyOutcome.FreezeUsed"/> počet kapek, které zbudou po pokrytí mezery
    /// (do DB se nezapisuje, slouží jen pro text upozornění).
    /// </summary>
    public static NightlyOutcome Nightly(StreakState s, DateOnly today, out StreakState after)
    {
        var yesterday = today.AddDays(-1);
        after = s;
        if (Project(s, yesterday).Streak <= 0) return NightlyOutcome.None; // série skončila už dřív
        if (s.LastReadDay >= yesterday) return NightlyOutcome.None;        // včera četl
        var missed = Missed(s, today);
        if (missed <= s.Freezes)
        {
            after = s with { Freezes = s.Freezes - missed };
            return NightlyOutcome.FreezeUsed;
        }
        after = s with { Streak = 0 };
        return NightlyOutcome.StreakLost;
    }

    /// <summary>Příští spuštění nočního workeru: 0:05 pražského času (bezpečné při změně času).</summary>
    public static DateTimeOffset NextNightlyRunUtc(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Zone);
        var candidate = local.Date.AddMinutes(5);
        if (candidate <= local.DateTime) candidate = candidate.AddDays(1);
        // 0:05 v Praze nikdy nepadá do přeskočené ani zdvojené hodiny (mění se ve 2:00/3:00).
        var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(candidate, DateTimeKind.Unspecified), Zone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    private static (TimeZoneInfo, bool) ResolvePragueZone()
    {
        foreach (var id in new[] { "Europe/Prague", "Central Europe Standard Time" })
        {
            try { return (TimeZoneInfo.FindSystemTimeZoneById(id), false); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        // Bez tzdata v systému: pravidlo EU (SEČ +1, SELČ +2 od poslední neděle v březnu 2:00
        // do poslední neděle v říjnu 3:00). Raději správný čas než tiché UTC.
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday));
        return (TimeZoneInfo.CreateCustomTimeZone("Europe/Prague (vestavěné)", TimeSpan.FromHours(1),
            "Europe/Prague", "SEČ", "SELČ", [rule]), true);
    }
}
