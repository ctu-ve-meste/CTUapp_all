using CoreGraphics;
using UIKit;

namespace CtuApp;

// iOS protějšek Platforms/Android/ClusterPinBitmapFactory.cs - stejný princip (kruh + text
// vykreslený do rastru), protože MKAnnotationView přes MAUI Pin API taky neumí zobrazit
// text přímo na markeru, jen UIImage.
// POZOR: tento soubor se aktivně nekompiluje, dokud CtuApp.csproj neobsahuje iOS
// v TargetFrameworks (net9.0-ios...) - .NET MAUI SDK automaticky vylučuje
// Platforms/{jina-platforma} ze sestavení, pokud daná platforma není cílená.
// Slouží jako hotová šablona pro budoucí iOS podporu.
internal static class ClusterPinBitmapFactory
{
    private static readonly Dictionary<int, UIImage> Cache = new();
    private const int MaxExactCount = 99;

    public static UIImage? GetOrCreate(int count)
    {
        int bucket = Math.Min(count, MaxExactCount + 1);
        if (Cache.TryGetValue(bucket, out var cached))
        {
            return cached;
        }

        var image = Draw(bucket > MaxExactCount ? $"{MaxExactCount}+" : bucket.ToString());
        if (image != null)
        {
            Cache[bucket] = image;
        }

        return image;
    }

    private static UIImage Draw(string text)
    {
        const float diameter = 40f;
        var rect = new CGRect(0, 0, diameter, diameter);

        var renderer = new UIGraphicsImageRenderer(rect.Size, new UIGraphicsImageRendererFormat { Opaque = false });

        return renderer.CreateImage((context) =>
        {
            var cg = context.CGContext;

            cg.SetFillColor(UIColor.FromRGB(0xFF, 0x5A, 0x36).CGColor);
            cg.SetStrokeColor(UIColor.White.CGColor);
            cg.SetLineWidth(2f);
            var circleRect = rect.Inset(1.5f, 1.5f);
            cg.AddEllipseInRect(circleRect);
            cg.DrawPath(CGPathDrawingMode.FillStroke);

            var attributes = new UIStringAttributes
            {
                ForegroundColor = UIColor.White,
                Font = UIFont.BoldSystemFontOfSize(14f)
            };
            var textSize = ((NSString)text).GetSizeUsingAttributes(attributes);
            var textOrigin = new CGPoint((diameter - textSize.Width) / 2, (diameter - textSize.Height) / 2);
            ((NSString)text).DrawString(textOrigin, attributes);
        });
    }
}
