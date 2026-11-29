using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ClinicSystem.Services;

public class ReportPdfService
{
    public byte[] GeneratePdf(string title, List<IReadOnlyList<string>> rows,
        DateTime startDate, DateTime endDate)
    {
        if (rows.Count == 0)
            rows.Add(new[] { "No data" });

        var headers = rows[0].ToList();
        var dataRows = rows.Skip(1).ToList();

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);

                page.Header().Column(column =>
                {
                    column.Item().Text("CLINIC MANAGEMENT SYSTEM").FontSize(16).Bold();
                    column.Item().Text(title).FontSize(13).SemiBold();
                    column.Item().Text($"Date Range: {startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}").FontSize(9);
                    column.Item().Text($"Generated: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(9).FontColor(Colors.Grey.Darken1);
                    column.Item().PaddingBottom(8);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        for (var i = 0; i < headers.Count; i++)
                            columns.RelativeColumn(1);
                    });

                    table.Header(header =>
                    {
                        foreach (var value in headers)
                        {
                            header.Cell().Background(Colors.Grey.Darken3).Padding(4)
                                .Text(value).FontColor(Colors.White).Bold().FontSize(7);
                        }
                    });

                    foreach (var row in dataRows)
                    {
                        foreach (var value in row)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4)
                                .Text(value).FontSize(7);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
