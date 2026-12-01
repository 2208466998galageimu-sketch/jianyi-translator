using System.IO;
using Tesseract;
using Thanslator.Core;

namespace Thanslator.Capture;

/// <summary>Recognizes only the bounded PNG raster produced by the screen capture pipeline.</summary>
public static class BasicOcr
{
    private static readonly string DataDirectory = Path.Combine(AppContext.BaseDirectory, "OcrBasic");
    public static bool IsAvailable =>
        File.Exists(Path.Combine(DataDirectory, "eng.traineddata")) &&
        File.Exists(Path.Combine(DataDirectory, "chi_sim.traineddata")) &&
        File.Exists(Path.Combine(AppContext.BaseDirectory, "x64", "tesseract50.dll")) &&
        File.Exists(Path.Combine(AppContext.BaseDirectory, "x64", "leptonica-1.82.0.dll"));

    internal static async Task<IReadOnlyList<OcrLine>> RecognizeAsync(byte[] png, CancellationToken token)
    {
        return await Task.Run<IReadOnlyList<OcrLine>>(() =>
        {
            token.ThrowIfCancellationRequested();
            using var engine = new TesseractEngine(DataDirectory, "eng+chi_sim", EngineMode.LstmOnly);
            using var image = Pix.LoadFromMemory(png);
            using var page = engine.Process(image, PageSegMode.SparseText);
            using var iterator = page.GetIterator();
            var lines = new List<OcrLine>();
            iterator.Begin();
            do
            {
                token.ThrowIfCancellationRequested();
                var text = iterator.GetText(PageIteratorLevel.TextLine)?.Trim();
                if (string.IsNullOrEmpty(text) || !iterator.TryGetBoundingBox(PageIteratorLevel.TextLine, out var box) ||
                    box.Width <= 0 || box.Height <= 0) continue;
                lines.Add(new OcrLine(text, new RectD(box.X1, box.Y1, box.Width, box.Height),
                    Math.Clamp(iterator.GetConfidence(PageIteratorLevel.TextLine) / 100.0, 0, 1)));
            } while (lines.Count < 256 && iterator.Next(PageIteratorLevel.TextLine));
            return lines;
        }, token);
    }
}
