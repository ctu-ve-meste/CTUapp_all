using CtuApp.Services;
using Microsoft.Maui.Graphics;

namespace CtuApp.Controls;

/// <summary>
/// „Doutnák“ streaku: řada knižních hřbetů /|||/||/ (geometrie z logo_rozsirene.svg), kterou během dne
/// zprava doleva propaluje oheň. Odpovídá původnímu ohni na čáře: poloha ohně = podíl uplynulého dne,
/// oheň s časem roste. Po dnešním přečtení (IsSafe) oheň mizí a celá řada je v akcentu.
/// </summary>
public class FuseView : GraphicsView, IDrawable
{
    public static readonly BindableProperty ProgressProperty =
        BindableProperty.Create(nameof(Progress), typeof(double), typeof(FuseView), 0d,
            propertyChanged: (b, _, _) => ((FuseView)b).Invalidate());
    public static readonly BindableProperty IsSafeProperty =
        BindableProperty.Create(nameof(IsSafe), typeof(bool), typeof(FuseView), false,
            propertyChanged: (b, _, _) => ((FuseView)b).Invalidate());

    /// <summary>0 = půlnoc (oheň vpravo), 1 = konec dne (oheň vlevo).</summary>
    public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    /// <summary>Dnes už přečteno: žádný oheň, řada v akcentu.</summary>
    public bool IsSafe { get => (bool)GetValue(IsSafeProperty); set => SetValue(IsSafeProperty, value); }

    // Geometrie z logo_rozsirene.svg v jednotkách výšky H = 23.366
    private const double H0 = 23.366;
    private const double BarW = 3.066 / H0, BarPitch = 8.56 / H0;
    private const double SlashLean = 10.475 / H0, SlashTopW = 3.393 / H0, SlashBottomW = 3.447 / H0;
    private const double GapAfterBar = 2.13 / H0, GapAfterSlash = 2.457 / H0;
    private const string Pattern = "/|||/||/||||/||";

    private static readonly PathF Flame = PathBuilder.Build(
        "M12 1C13.3 5.2 18.5 7.2 18.5 13.5A6.5 6.5 0 0 1 5.5 13.5C5.5 10.3 7.2 8.4 8.8 7.2C8.8 10 10.1 11.5 12 11.8C11.3 7.8 10.9 4.3 12 1Z");

    public FuseView()
    {
        Drawable = this;
        HeightRequest = 56;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Loaded += (_, _) => { if (Application.Current != null) Application.Current.RequestedThemeChanged += OnThemeChanged; Invalidate(); };
        Unloaded += (_, _) => { if (Application.Current != null) Application.Current.RequestedThemeChanged -= OnThemeChanged; };
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => Invalidate();

    public void Draw(ICanvas canvas, RectF rect)
    {
        float h = 26f;                         // výška hřbetů
        float top = rect.Height - h - 4f;      // pás dole, nad ním místo pro rostoucí oheň
        float frontX = (float)(rect.Width * (0.95 - 0.9 * Math.Clamp(Progress, 0, 1)));

        Color alive = IsSafe ? Theme.Fixed("Accent") : Theme.Get("Ink");
        Color burnt = Theme.Get("Decor");

        double x = 0;
        int i = 0;
        char prev = ' ';
        while (x < rect.Width)
        {
            char c = Pattern[i % Pattern.Length];
            if (i > 0)
                x += prev == '|' && c == '|' ? (BarPitch - BarW) * h
                   : prev == '|' ? GapAfterBar * h
                   : GapAfterSlash * h;

            float fx = (float)x;
            float width;
            var path = new PathF();
            if (c == '|')
            {
                width = (float)(BarW * h);
                path.AppendRectangle(fx, top, width, h);
            }
            else
            {
                width = (float)((SlashLean + SlashTopW) * h);
                path.MoveTo(fx, top + h);
                path.LineTo(fx + (float)(SlashLean * h), top);
                path.LineTo(fx + (float)((SlashLean + SlashTopW) * h), top);
                path.LineTo(fx + (float)(SlashBottomW * h), top + h);
                path.Close();
            }
            canvas.FillColor = IsSafe || fx + width / 2 < frontX ? alive : burnt;
            canvas.FillPath(path);

            x += width;
            prev = c;
            i++;
        }

        if (IsSafe) return;

        // Oheň na čele: roste s postupem dne (1× → 1,9× jako dřív)
        float scale = (float)(1.4 + Progress * 0.9);
        float size = 24 * scale;
        canvas.SaveState();
        canvas.Translate(frontX - size / 2, top + h - size + 2);
        canvas.Scale(scale, scale);
        canvas.FillColor = Theme.Get("Bg");
        canvas.FillRectangle(4, 6, 16, 18);  // „vypálí“ hřbety pod ohněm
        canvas.FillColor = Theme.Get("AccentInk");
        canvas.FillPath(Flame);
        canvas.RestoreState();
    }
}
