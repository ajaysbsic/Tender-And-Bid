namespace TABMS.API.Modules.TenderAnalysis.Services;

using PdfSharpCore.Drawing;
using PdfSharpCore.Drawing.Layout;
using PdfSharpCore.Pdf;
using TABMS.API.Shared.DTOs;

public interface ITenderSummaryPdfService
{
    byte[] GeneratePdf(Guid tenderId, TenderAnalysisDto analysis, int maxPages = 4);
}

public class TenderSummaryPdfService : ITenderSummaryPdfService
{
    public byte[] GeneratePdf(Guid tenderId, TenderAnalysisDto analysis, int maxPages = 4)
    {
        using var document = new PdfDocument();
        document.Info.Title = $"Tender Summary - {tenderId}";
        document.Info.Subject = "Tender AI Analysis Summary";

        var titleFont = new XFont("Arial", 18, XFontStyle.Bold);
        var headingFont = new XFont("Arial", 12, XFontStyle.Bold);
        var bodyFont = new XFont("Arial", 10, XFontStyle.Regular);
        var footerFont = new XFont("Arial", 9, XFontStyle.Italic);

        var pageIndex = 0;
        var (page, gfx, formatter, y) = CreatePage(document, ++pageIndex);

        var left = 40d;
        var top = 40d;
        var right = 40d;
        var bottom = 50d;
        var maxY = page.Height - bottom;
        var width = page.Width - left - right;

        y = top;
        DrawHeader(gfx, titleFont, bodyFont, tenderId, analysis, left, ref y);

        if (analysis.CategorySummaries.Any())
        {
            y = WriteSectionTitle(gfx, headingFont, "Analysis Categories", left, y, maxY, document, ref pageIndex, maxPages, out page, out gfx, out formatter);
            maxY = page.Height - bottom;
            width = page.Width - left - right;

            foreach (var category in analysis.CategorySummaries)
            {
                y = WriteParagraph(
                    gfx,
                    formatter,
                    bodyFont,
                    left,
                    y,
                    width,
                    maxY,
                    $"{category.CategoryTitle}: {category.Summary}",
                    document,
                    ref pageIndex,
                    maxPages,
                    ref page,
                    ref maxY,
                    ref width,
                    out var truncated);

                if (truncated)
                {
                    break;
                }
            }
        }

        y = WriteSectionTitle(gfx, headingFont, "Detailed Summary", left, y, maxY, document, ref pageIndex, maxPages, out page, out gfx, out formatter);
        maxY = page.Height - bottom;
        width = page.Width - left - right;

        var summaryText = string.IsNullOrWhiteSpace(analysis.DetailedSummary)
            ? "No detailed summary is available yet."
            : analysis.DetailedSummary;

        foreach (var paragraph in SplitParagraphs(summaryText))
        {
            y = WriteParagraph(
                gfx,
                formatter,
                bodyFont,
                left,
                y,
                width,
                maxY,
                paragraph,
                document,
                ref pageIndex,
                maxPages,
                ref page,
                ref maxY,
                ref width,
                out var truncated);

            if (truncated)
            {
                break;
            }
        }

        DrawFooter(document, footerFont);

        using var stream = new MemoryStream();
        document.Save(stream, false);
        return stream.ToArray();
    }

    private static (PdfPage Page, XGraphics Gfx, XTextFormatter Formatter, double Y) CreatePage(PdfDocument document, int pageNumber)
    {
        var page = document.AddPage();
        page.Width = XUnit.FromPoint(595);
        page.Height = XUnit.FromPoint(842);
        var gfx = XGraphics.FromPdfPage(page);
        var formatter = new XTextFormatter(gfx);
        return (page, gfx, formatter, 0d);
    }

    private static void DrawHeader(XGraphics gfx, XFont titleFont, XFont bodyFont, Guid tenderId, TenderAnalysisDto analysis, double left, ref double y)
    {
        gfx.DrawString("Tender Analysis Summary", titleFont, XBrushes.Black, new XRect(left, y, 515, 24), XStringFormats.TopLeft);
        y += 28;
        gfx.DrawString($"Tender ID: {tenderId}", bodyFont, XBrushes.Black, new XRect(left, y, 515, 16), XStringFormats.TopLeft);
        y += 16;
        gfx.DrawString($"Generated At: {DateTime.UtcNow:u}", bodyFont, XBrushes.Black, new XRect(left, y, 515, 16), XStringFormats.TopLeft);
        y += 16;
        gfx.DrawString($"Fit Score: {analysis.FitScore:0.##} ({analysis.FitAssessment ?? "N/A"})", bodyFont, XBrushes.Black, new XRect(left, y, 515, 16), XStringFormats.TopLeft);
        y += 16;
        gfx.DrawString($"Deadline Extraction: {analysis.DeadlineExtractionStatus} | Deadline: {(analysis.ExtractedTenderDeadline.HasValue ? analysis.ExtractedTenderDeadline.Value.ToString("u") : "Not Found")}", bodyFont, XBrushes.Black, new XRect(left, y, 515, 16), XStringFormats.TopLeft);
        y += 24;
    }

    private static double WriteSectionTitle(
        XGraphics gfx,
        XFont headingFont,
        string title,
        double left,
        double y,
        double maxY,
        PdfDocument document,
        ref int pageIndex,
        int maxPages,
        out PdfPage page,
        out XGraphics newGfx,
        out XTextFormatter formatter)
    {
        if (y + 24 > maxY && pageIndex < maxPages)
        {
            (page, newGfx, formatter, _) = CreatePage(document, ++pageIndex);
            y = 40;
        }
        else
        {
            page = gfx.PdfPage;
            newGfx = gfx;
            formatter = new XTextFormatter(newGfx);
        }

        newGfx.DrawString(title, headingFont, XBrushes.Black, new XRect(left, y, 515, 20), XStringFormats.TopLeft);
        return y + 22;
    }

    private static double WriteParagraph(
        XGraphics gfx,
        XTextFormatter formatter,
        XFont font,
        double left,
        double y,
        double width,
        double maxY,
        string text,
        PdfDocument document,
        ref int pageIndex,
        int maxPages,
        ref PdfPage page,
        ref double currentMaxY,
        ref double currentWidth,
        out bool truncated)
    {
        truncated = false;
        var safeText = string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();
        var height = EstimateTextHeight(gfx, font, safeText, width);

        if (y + height > maxY)
        {
            if (pageIndex >= maxPages)
            {
                var remainingHeight = Math.Max(20, maxY - y);
                formatter.DrawString("[Summary truncated to keep concise report length.]", font, XBrushes.Black, new XRect(left, y, width, remainingHeight));
                truncated = true;
                return y + remainingHeight;
            }

            (page, gfx, formatter, _) = CreatePage(document, ++pageIndex);
            y = 40;
            currentMaxY = page.Height - 50;
            currentWidth = page.Width - 80;
            maxY = currentMaxY;
            width = currentWidth;
            height = EstimateTextHeight(gfx, font, safeText, width);
        }

        formatter.DrawString(safeText, font, XBrushes.Black, new XRect(left, y, width, height));
        return y + height + 8;
    }

    private static double EstimateTextHeight(XGraphics gfx, XFont font, string text, double width)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return 16;
        }

        var lineCount = 1;
        var currentLine = string.Empty;
        foreach (var word in words)
        {
            var candidate = string.IsNullOrEmpty(currentLine) ? word : $"{currentLine} {word}";
            var size = gfx.MeasureString(candidate, font);
            if (size.Width <= width)
            {
                currentLine = candidate;
            }
            else
            {
                lineCount++;
                currentLine = word;
            }
        }

        return Math.Max(16, lineCount * 14);
    }

    private static IEnumerable<string> SplitParagraphs(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p));
    }

    private static void DrawFooter(PdfDocument document, XFont footerFont)
    {
        for (var i = 0; i < document.Pages.Count; i++)
        {
            var page = document.Pages[i];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
            gfx.DrawString(
                $"TABMS Tender Summary | Page {i + 1} of {document.Pages.Count}",
                footerFont,
                XBrushes.Gray,
                new XRect(40, page.Height - 30, page.Width - 80, 16),
                XStringFormats.Center);
        }
    }
}
