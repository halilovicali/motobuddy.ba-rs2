using System.Globalization;
using System.Text;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Motobuddy.Services.Services;

public sealed class AnalyticsExport(AdminService admin)
{
    static AnalyticsExport() => QuestPDF.Settings.License = LicenseType.Community;

    public async Task<byte[]> CsvAsync(AdminFilter filter, CancellationToken ct)
    {
        var report = await admin.AnalyticsAsync(filter, ct);
        var csv = new StringBuilder("Section,Metric,Value\r\n");
        foreach (var (section, entries) in new[] { ("Totals", report.Metrics), ("Regions", report.Regions),
            ("Categories", report.Categories), ("User growth", report.UserGrowth) })
        {
            foreach (var metric in entries)
                csv.Append(section).Append(',').Append(EscapeCell(metric.Name)).Append(',')
                    .Append(metric.Value.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        }
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    public async Task<byte[]> PdfAsync(string kind, AdminFilter filter, CancellationToken ct)
    {
        if (kind is not ("routes-and-rides" or "membership"))
            throw ServiceException.Missing("Analytics report not found.");

        var report = await admin.AnalyticsAsync(filter, ct);
        var content = kind == "routes-and-rides";
        var title = content ? "Routes and group rides" : "Membership and support";
        (string Name, IEnumerable<Metric> Metrics)[] sections = content
            ? [("Overview", report.Metrics.Where(x => x.Drilldown is "Routes" or "Rides")),
                ("By region", report.Regions), ("By category", report.Categories)]
            : [("Overview", report.Metrics.Where(x => x.Drilldown is "Users" or "Reports" or "Support")),
                ("New members by month", report.UserGrowth)];

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(38);
            page.DefaultTextStyle(style => style.FontSize(11));
            page.Header().Column(header =>
            {
                header.Item().Text("motobuddy.ba").FontColor(Colors.Grey.Darken1);
                header.Item().Text(title).FontSize(22).Bold();
                header.Item().PaddingBottom(12).Text(
                    $"UTC period {DateLabel(filter.From, "First record")} to {DateLabel(filter.To, "Latest record")}");
            });
            page.Content().Column(body =>
            {
                body.Spacing(14);
                foreach (var (name, rows) in sections)
                {
                    body.Item().Column(section =>
                    {
                        section.Item().EnsureSpace(45).PaddingBottom(4).Text(name).Bold();
                        if (!rows.Any())
                        {
                            section.Item().Text("No records in this period.");
                            return;
                        }
                        section.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn();
                                columns.ConstantColumn(68);
                            });
                            foreach (var row in rows)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
                                    .PaddingVertical(3).Text(row.Name);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
                                    .PaddingVertical(3).AlignRight().Text(row.Value.ToString("0.##", CultureInfo.InvariantCulture));
                            }
                        });
                    });
                }
            });
            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
            });
        })).GeneratePdf();
    }

    private static string DateLabel(DateTimeOffset? date, string fallback) =>
        date?.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? fallback;

    private static string EscapeCell(string value)
    {
        var text = value.TrimStart();
        if (text.Length != 0 && text[0] is '=' or '+' or '-' or '@')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
