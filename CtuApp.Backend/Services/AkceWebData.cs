using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;

namespace CtuApp.Backend.Services;

/// <summary>Pravidla pro údaje o akcích, které přicházejí z webu. Vše jen doplňuje, nikdy nemaže známé hodnoty.</summary>
public static class AkceWebData
{
    /// <summary>Přepíše jen pole, která přišla (ne null). Neznámé zůstane neznámé.</summary>
    public static void Apply(Akce a, string? slug, bool? proDeti, bool? zdarma, string? vstupne, string? proKoho, bool? proDospele)
    {
        if (!string.IsNullOrWhiteSpace(slug)) a.Slug = slug.Trim();
        if (proDeti is not null) a.ProDeti = proDeti;
        if (proDospele is not null) a.ProDospele = proDospele;
        if (!string.IsNullOrWhiteSpace(proKoho)) a.ProKoho = proKoho.Trim();
        if (zdarma is not null) a.Zdarma = zdarma;
        // Placená akce nesmí zůstat „zdarma“ a zdarma akce nemá text vstupného.
        if (!string.IsNullOrWhiteSpace(vstupne))
        {
            a.Vstupne = vstupne.Trim();
            a.Zdarma = false;
        }
        else if (zdarma == true)
        {
            a.Vstupne = null;
        }
    }

    /// <summary>Adresa akce na webu → slug (…/akce/{slug}/), nebo null.</summary>
    public static string? SlugFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)) return null;
        var parts = u.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var i = Array.LastIndexOf(parts, "akce");
        return i >= 0 && i + 1 < parts.Length ? parts[i + 1] : null;
    }

    public static AkceImportResult Import(IList<Akce> rows, IEnumerable<AkceWebDto> web)
    {
        var bySlug = rows.Where(r => r.Slug is not null).ToDictionary(r => r.Slug!, StringComparer.OrdinalIgnoreCase);
        var byUrl = rows.Where(r => r.Slug is null && SlugFromUrl(r.WebUrl) is not null)
            .GroupBy(r => SlugFromUrl(r.WebUrl)!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var updated = 0;
        var missing = new List<string>();
        foreach (var w in web)
        {
            var targets = new List<Akce>();
            if (bySlug.TryGetValue(w.Slug, out var s)) targets.Add(s);
            else if (byUrl.TryGetValue(w.Slug, out var u)) targets.AddRange(u);
            if (targets.Count == 0) { missing.Add(w.Slug); continue; }
            foreach (var t in targets)
            {
                Apply(t, w.Slug, w.ProDeti, w.Zdarma, w.Vstupne, w.ProKoho, w.ProDospele);
                updated++;
            }
        }
        return new AkceImportResult(updated, missing);
    }
}
