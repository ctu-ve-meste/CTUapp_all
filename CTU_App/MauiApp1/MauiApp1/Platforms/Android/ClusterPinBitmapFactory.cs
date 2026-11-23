using Android.Content;
using Android.Graphics;
using Color = Android.Graphics.Color;
using Paint = Android.Graphics.Paint;
using Rect = Android.Graphics.Rect;

namespace CtuApp;

// Vykreslí kruhový marker s počtem akcí (Count) přímo do bitmapy - MAUI Pin totiž
// nativně neumí zobrazit text na markeru, jen obrázek/ikonu (BitmapDescriptor).
// Bitmapy se cachují podle počtu, protože při každém přerenderu (debounce 500ms)
// vznikají nové ClusterPin instance se stejnými hodnotami Count - kreslit canvas
// pokaždé znovu by bylo zbytečné zatížení hlavního vlákna.
internal static class ClusterPinBitmapFactory
{
    private static readonly Dictionary<int, Bitmap> Cache = new();
    private const int MaxExactCount = 99;

    public static Bitmap? GetOrCreate(Context context, int count)
    {
        int bucket = Math.Min(count, MaxExactCount + 1); // 100+ sdílí jednu "99+" bitmapu
        if (Cache.TryGetValue(bucket, out var cached))
        {
            return cached;
        }

        var bitmap = Draw(context, bucket > MaxExactCount ? $"{MaxExactCount}+" : bucket.ToString());
        if (bitmap != null)
        {
            Cache[bucket] = bitmap;
        }

        return bitmap;
    }

    private static Bitmap? Draw(Context context, string text)
    {
        float density = context.Resources?.DisplayMetrics?.Density ?? 3f;
        int diameterPx = (int)(52 * density);
        float strokeWidth = 3 * density;

        var bitmap = Bitmap.CreateBitmap(diameterPx, diameterPx, Bitmap.Config.Argb8888!);
        using var canvas = new Canvas(bitmap);
        float radius = diameterPx / 2f;

        // Barvy značky: černý kruh, žlutý prstenec (akcent 2027), bílé číslo v Bricolage
        using var fillPaint = new Paint(PaintFlags.AntiAlias)
        {
            Color = Color.ParseColor("#000000")
        };
        canvas.DrawCircle(radius, radius, radius - strokeWidth / 2, fillPaint);

        using var strokePaint = new Paint(PaintFlags.AntiAlias)
        {
            Color = Color.ParseColor("#FFE95A"),
            StrokeWidth = strokeWidth
        };
        strokePaint.SetStyle(Paint.Style.Stroke);
        canvas.DrawCircle(radius, radius, radius - strokeWidth / 2, strokePaint);

        using var textPaint = new Paint(PaintFlags.AntiAlias)
        {
            Color = Color.White,
            TextSize = 18 * density,
            TextAlign = Paint.Align.Center,
        };
        try
        {
            textPaint.SetTypeface(Typeface.CreateFromAsset(context.Assets, "bricolagebold.ttf"));
        }
        catch
        {
            textPaint.FakeBoldText = true;
        }

        var bounds = new Rect();
        textPaint.GetTextBounds(text, 0, text.Length, bounds);
        float textY = radius - bounds.ExactCenterY();
        canvas.DrawText(text, radius, textY, textPaint);

        return bitmap;
    }
}
