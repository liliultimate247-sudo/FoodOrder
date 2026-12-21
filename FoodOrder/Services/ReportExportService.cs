using ClosedXML.Excel;
using FoodOrder.Infrastructure;
using FoodOrder.Models.Entities;
using FoodOrder.Models.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FoodOrder.Services;

public interface IReportExportService
{
    byte[] BuildOrdersExcel(string title, IReadOnlyList<Order> orders, bool isOwnerView);
    byte[] BuildOrdersPdf(string title, string subtitle, IReadOnlyList<Order> orders, bool isOwnerView);
}

public class ReportExportService : IReportExportService
{
    public byte[] BuildOrdersExcel(string title, IReadOnlyList<Order> orders, bool isOwnerView)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: Tổng quan
        var summaryWs = wb.Worksheets.Add("Tổng quan");
        summaryWs.Cell(1, 1).Value = title;
        summaryWs.Cell(1, 1).Style.Font.Bold = true;
        summaryWs.Cell(1, 1).Style.Font.FontSize = 15;
        summaryWs.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#C83E2B");
        summaryWs.Range(1, 1, 1, 4).Merge();

        summaryWs.Cell(2, 1).Value = $"Ngày xuất báo cáo: {DateTime.Now:dd/MM/yyyy HH:mm}";
        summaryWs.Cell(2, 1).Style.Font.Italic = true;
        summaryWs.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#6B7280");
        summaryWs.Range(2, 1, 2, 4).Merge();

        var delivered = orders.Where(o => o.Status == OrderStatus.Delivered).ToList();
        var cancelled = orders.Count(o => o.Status == OrderStatus.Cancelled);
        var revenue = isOwnerView
            ? delivered.Sum(o => o.SubTotal)
            : delivered.Sum(o => o.TotalAmount);
        var totalDiscount = delivered.Sum(o => o.DiscountAmount);
        var totalDeliveryFee = delivered.Sum(o => o.DeliveryFee);

        var kpis = new (string Label, object Value, string? NumFmt)[]
        {
            ("Tổng số đơn hàng", orders.Count, "#,##0"),
            ("Đơn đã giao thành công", delivered.Count, "#,##0"),
            ("Đơn đã hủy", cancelled, "#,##0"),
            (isOwnerView ? "Doanh thu tiền món (đã giao)" : "Tổng doanh thu hệ thống (đã giao)", revenue, "#,##0 \"đ\""),
            ("Tổng giảm giá Voucher (đã giao)", totalDiscount, "#,##0 \"đ\""),
            ("Tổng phí giao hàng (đã giao)", totalDeliveryFee, "#,##0 \"đ\"")
        };

        summaryWs.Cell(4, 1).Value = "Chỉ tiêu";
        summaryWs.Cell(4, 2).Value = "Giá trị";
        summaryWs.Range(4, 1, 4, 2).Style.Font.Bold = true;
        summaryWs.Range(4, 1, 4, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
        summaryWs.Range(4, 1, 4, 2).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        for (var i = 0; i < kpis.Length; i++)
        {
            var row = 5 + i;
            summaryWs.Cell(row, 1).Value = kpis[i].Label;
            summaryWs.Cell(row, 2).Value = XLCellValue.FromObject(kpis[i].Value);
            if (!string.IsNullOrEmpty(kpis[i].NumFmt))
            {
                summaryWs.Cell(row, 2).Style.NumberFormat.Format = kpis[i].NumFmt;
            }
            summaryWs.Cell(row, 2).Style.Font.Bold = true;
            summaryWs.Range(row, 1, row, 2).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }
        summaryWs.Columns().AdjustToContents();

        // Sheet 2: Chi tiết đơn hàng
        var ws = wb.Worksheets.Add("Chi tiết đơn hàng");
        var headers = new[]
        {
            "STT", "Mã đơn", "Thời gian tạo", "Nhà hàng", "Khách hàng",
            "Trạng thái", "Thanh toán", "TT Thanh toán", "Tiền món",
            "Phí giao", "Giảm giá", "Tổng thanh toán", "Mã Voucher"
        };

        for (var c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#C83E2B");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        for (var i = 0; i < orders.Count; i++)
        {
            var o = orders[i];
            var r = i + 2;
            ws.Cell(r, 1).Value = i + 1;
            ws.Cell(r, 2).Value = o.OrderCode;
            ws.Cell(r, 3).Value = o.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            ws.Cell(r, 4).Value = o.Restaurant?.Name ?? $"#{o.RestaurantId}";
            ws.Cell(r, 5).Value = o.Customer?.FullName ?? o.Customer?.Email ?? o.CustomerId;
            ws.Cell(r, 6).Value = o.Status.GetDisplayName();
            ws.Cell(r, 7).Value = o.PaymentMethod.GetDisplayName();
            ws.Cell(r, 8).Value = o.PaymentStatus.GetDisplayName();
            ws.Cell(r, 9).Value = o.SubTotal;
            ws.Cell(r, 10).Value = o.DeliveryFee;
            ws.Cell(r, 11).Value = o.DiscountAmount;
            ws.Cell(r, 12).Value = o.TotalAmount;
            ws.Cell(r, 13).Value = o.Voucher?.Code ?? "";

            for (var moneyCol = 9; moneyCol <= 12; moneyCol++)
            {
                ws.Cell(r, moneyCol).Style.NumberFormat.Format = "#,##0";
            }

            if (i % 2 == 1)
            {
                ws.Range(r, 1, r, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFBF5");
            }
        }

        if (orders.Count > 0)
        {
            var totalRow = orders.Count + 2;
            ws.Cell(totalRow, 8).Value = "TỔNG CỘNG:";
            ws.Cell(totalRow, 8).Style.Font.Bold = true;
            ws.Cell(totalRow, 9).FormulaA1 = $"SUM(I2:I{totalRow - 1})";
            ws.Cell(totalRow, 10).FormulaA1 = $"SUM(J2:J{totalRow - 1})";
            ws.Cell(totalRow, 11).FormulaA1 = $"SUM(K2:K{totalRow - 1})";
            ws.Cell(totalRow, 12).FormulaA1 = $"SUM(L2:L{totalRow - 1})";
            for (var moneyCol = 9; moneyCol <= 12; moneyCol++)
            {
                ws.Cell(totalRow, moneyCol).Style.Font.Bold = true;
                ws.Cell(totalRow, moneyCol).Style.NumberFormat.Format = "#,##0 \"đ\"";
            }
            ws.Range(totalRow, 1, totalRow, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
        }

        ws.Range(1, 1, Math.Max(1, orders.Count + 1), headers.Length).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        ws.Range(1, 1, Math.Max(1, orders.Count + 1), headers.Length).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] BuildOrdersPdf(string title, string subtitle, IReadOnlyList<Order> orders, bool isOwnerView)
    {
        var delivered = orders.Where(o => o.Status == OrderStatus.Delivered).ToList();
        var cancelledCount = orders.Count(o => o.Status == OrderStatus.Cancelled);
        var revenue = isOwnerView
            ? delivered.Sum(o => o.SubTotal)
            : delivered.Sum(o => o.TotalAmount);

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#1F2937"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("FOODORDER PLATFORM").FontSize(9).Bold().FontColor("#C83E2B");
                            left.Item().Text(title).FontSize(17).Bold().FontColor("#111827");
                            if (!string.IsNullOrWhiteSpace(subtitle))
                            {
                                left.Item().Text(subtitle).FontSize(9.5f).FontColor("#6B7280");
                            }
                        });

                        row.ConstantItem(170).AlignRight().Column(right =>
                        {
                            right.Item().Text($"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor("#6B7280");
                            right.Item().Text($"Tổng số bản ghi: {orders.Count}").FontSize(8.5f).SemiBold().FontColor("#374151");
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor("#E5E7EB");
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // KPI cards
                    col.Item().Row(row =>
                    {
                        row.Spacing(10);
                        void KpiBox(string label, string val, string accent)
                        {
                            row.RelativeItem().Border(1).BorderColor("#F3E8D8").Background("#FFFBF5").Padding(8).Column(box =>
                            {
                                box.Item().Text(label).FontSize(8.5f).FontColor("#6B7280");
                                box.Item().PaddingTop(2).Text(val).FontSize(13).Bold().FontColor(accent);
                            });
                        }

                        KpiBox("Tổng đơn hàng", $"{orders.Count:N0}", "#111827");
                        KpiBox("Đã giao thành công", $"{delivered.Count:N0}", "#15803D");
                        KpiBox("Đã hủy", $"{cancelledCount:N0}", "#DC2626");
                        KpiBox(isOwnerView ? "Doanh thu tiền món" : "Doanh thu hệ thống", $"{revenue:N0} đ", "#C83E2B");
                    });

                    // Orders Table
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(28);
                            columns.ConstantColumn(92);
                            columns.ConstantColumn(82);
                            columns.RelativeColumn(1.4f);
                            columns.RelativeColumn(1.2f);
                            columns.ConstantColumn(78);
                            columns.ConstantColumn(72);
                            columns.ConstantColumn(76);
                            columns.ConstantColumn(78);
                        });

                        table.Header(header =>
                        {
                            var cols = new[] { "#", "Mã đơn", "Thời gian", "Nhà hàng", "Khách hàng", "Trạng thái", "Tiền món", "Giảm giá", "Tổng tiền" };
                            foreach (var h in cols)
                            {
                                header.Cell().Background("#C83E2B").PaddingVertical(6).PaddingHorizontal(4)
                                    .Text(h).FontSize(8.5f).Bold().FontColor(Colors.White);
                            }
                        });

                        for (var i = 0; i < orders.Count; i++)
                        {
                            var o = orders[i];
                            var bg = i % 2 == 1 ? "#FFFBF5" : "#FFFFFF";

                            void Cell(string text, bool alignRight = false, bool bold = false)
                            {
                                var c = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#F3E8D8").PaddingVertical(5).PaddingHorizontal(4);
                                var t = alignRight ? c.AlignRight().Text(text) : c.Text(text);
                                t.FontSize(8.5f);
                                if (bold) t.Bold();
                            }

                            Cell((i + 1).ToString());
                            Cell(o.OrderCode, bold: true);
                            Cell(o.CreatedAt.ToLocalTime().ToString("dd/MM/yy HH:mm"));
                            Cell(o.Restaurant?.Name ?? $"#{o.RestaurantId}");
                            Cell(o.Customer?.FullName ?? o.Customer?.Email ?? "-");
                            Cell(o.Status.GetDisplayName());
                            Cell($"{o.SubTotal:N0} đ", alignRight: true);
                            Cell(o.DiscountAmount > 0 ? $"-{o.DiscountAmount:N0} đ" : "0 đ", alignRight: true);
                            Cell($"{o.TotalAmount:N0} đ", alignRight: true, bold: true);
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("FoodOrder Báo cáo tự động • Trang ").FontSize(8).FontColor("#9CA3AF");
                    x.CurrentPageNumber().FontSize(8).FontColor("#6B7280");
                    x.Span(" / ").FontSize(8).FontColor("#9CA3AF");
                    x.TotalPages().FontSize(8).FontColor("#6B7280");
                });
            });
        });

        return doc.GeneratePdf();
    }
}
