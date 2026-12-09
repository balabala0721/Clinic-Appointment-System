using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ClinicSystem.Services;

public class ReportPdfService
{
    public byte[] GeneratePdf(string title, List<IReadOnlyList<string>> rows,
        DateTime startDate, DateTime endDate, IReadOnlyList<string>? details = null,
        DateTime? generatedAt = null)
    {
        if (rows.Count == 0)
            rows.Add(new[] { "No data" });

        var headers = rows[0].ToList();
        var dataRows = rows.Skip(1).ToList();
        var reportGeneratedAt = generatedAt ?? DateTime.Now;

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.MarginHorizontal(28);
                page.MarginVertical(24);
                page.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Darken4));

                page.Header().Column(column =>
                {
                    column.Item().BorderBottom(2).BorderColor(Colors.Blue.Darken2).PaddingBottom(9)
                        .Column(brand =>
                        {
                            brand.Item().Text("TAR Health Clinic")
                                .FontSize(10).Bold().FontColor(Colors.Blue.Darken2);
                            brand.Item().PaddingTop(4).Text(title)
                                .FontSize(18).Bold().FontColor(Colors.Grey.Darken4);
                            brand.Item().PaddingTop(5).Row(row =>
                            {
                                row.RelativeItem().Text($"Reporting period: {startDate:dd MMMM yyyy} to {endDate:dd MMMM yyyy}")
                                    .FontSize(9).FontColor(Colors.Grey.Darken2);
                                row.ConstantItem(170).AlignRight().Text($"Generated: {reportGeneratedAt:dd MMMM yyyy, HH:mm}")
                                    .FontSize(9).FontColor(Colors.Grey.Darken2);
                            });
                            brand.Item().PaddingTop(4).Text($"{dataRows.Count} {(dataRows.Count == 1 ? "record" : "records")}")
                                .FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    if (details is { Count: > 0 })
                    {
                        column.Item().PaddingTop(9).PaddingBottom(10).Background(Colors.Grey.Lighten4)
                            .Padding(8).Column(detailColumn =>
                            {
                                detailColumn.Item().Text("REPORT DETAILS")
                                    .FontSize(8).Bold().FontColor(Colors.Blue.Darken2);
                                foreach (var detail in details)
                                {
                                    detailColumn.Item().PaddingTop(3).Text(detail).FontSize(8);
                                }
                            });
                    }
                    column.Item().PaddingBottom(12);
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
                            header.Cell().Background(Colors.Blue.Darken2).PaddingVertical(7).PaddingHorizontal(6)
                                .Text(value).FontColor(Colors.White).Bold().FontSize(8);
                        }
                    });

                    for (var rowIndex = 0; rowIndex < dataRows.Count; rowIndex++)
                    {
                        var background = rowIndex % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;
                        foreach (var value in dataRows[rowIndex])
                        {
                            table.Cell().Background(background).BorderBottom(0.5f)
                                .BorderColor(Colors.Grey.Lighten2).PaddingVertical(6).PaddingHorizontal(6)
                                .Text(value).FontSize(8);
                        }
                    }
                });

                page.Footer().PaddingTop(8).BorderTop(0.5f).BorderColor(Colors.Grey.Lighten2)
                    .Row(row =>
                    {
                        row.RelativeItem().Text("TAR Health Clinic | Clinic Management System | Confidential")
                            .FontSize(8).FontColor(Colors.Grey.Darken1);
                        row.ConstantItem(100).AlignRight().Text(text =>
                        {
                            text.Span("Page ");
                            text.CurrentPageNumber();
                            text.Span(" of ");
                            text.TotalPages();
                        });
                    });
            });
        }).GeneratePdf();
    }
}
