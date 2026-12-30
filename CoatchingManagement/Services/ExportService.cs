using System.Globalization;
using ClosedXML.Excel;
using CoatchingManagement.Components.Pages.Students;
using CoatchingManagement.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Options;

namespace CoatchingManagement.Services
{
    public class ExportService : IExportService
    {
        private readonly InstituteDetails _institute;

        public ExportService(IOptions<InstituteDetails> instituteOptions)
        {
            _institute = instituteOptions.Value;
        }

        public byte[] ExportExpensesToExcel(
            int year,
            int month,
            decimal feeCollected,
            MonthlyExpenseSummary summary,
            List<Expense> expenses)
        {
            string monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
            decimal netBalance = feeCollected - summary.TotalExpenses;

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add($"Expenses {monthName} {year}");

            // Title (Dynamic from appsettings.json)
            ws.Cell(1, 1).Value = $"{_institute.Title} — Expense Report ({monthName} {year})";
            ws.Range(1, 1, 1, 7).Merge().Style
                .Font.SetBold().Font.SetFontSize(14)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38"))
                .Font.SetFontColor(XLColor.White)
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                .Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Row(1).Height = 28;

            // Institute Subtitle / Address Row
            string infoLine = string.Join("  |  ", new[]
            {
                _institute.SubTitle,
                _institute.Address,
                string.IsNullOrWhiteSpace(_institute.ContactNo) ? null : $"Contact: {_institute.ContactNo}"
            }.Where(s => !string.IsNullOrWhiteSpace(s)));

            if (!string.IsNullOrWhiteSpace(infoLine))
            {
                ws.Cell(2, 1).Value = infoLine;
                ws.Range(2, 1, 2, 7).Merge().Style
                    .Font.SetFontSize(9)
                    .Font.SetFontColor(XLColor.FromHtml("#475569"))
                    .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            }

            // KPI Summary
            ws.Cell(4, 1).Value = "Total Fee Collected (PKR)";
            ws.Cell(4, 2).Value = feeCollected;
            ws.Cell(4, 4).Value = "Cash Spent (PKR)";
            ws.Cell(4, 5).Value = summary.CashSpent;

            ws.Cell(5, 1).Value = "Total Expenses (PKR)";
            ws.Cell(5, 2).Value = summary.TotalExpenses;
            ws.Cell(5, 4).Value = "Online Spent (PKR)";
            ws.Cell(5, 5).Value = summary.OnlineSpent;

            ws.Cell(6, 1).Value = "Net Balance (PKR)";
            ws.Cell(6, 2).Value = netBalance;
            ws.Range(4, 1, 6, 1).Style.Font.SetBold();
            ws.Range(4, 4, 5, 4).Style.Font.SetBold();
            ws.Range(4, 2, 6, 2).Style.NumberFormat.Format = "#,##0";
            ws.Range(4, 5, 5, 5).Style.NumberFormat.Format = "#,##0";
            ws.Cell(6, 2).Style.Font.SetBold()
                .Font.SetFontColor(netBalance >= 0 ? XLColor.DarkGreen : XLColor.DarkRed);

            // Table Headers
            int headerRow = 8;
            string[] headers = { "Date", "Title", "Category", "Method", "Remarks", "Recorded By", "Amount (PKR)" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(headerRow, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.SetBold()
                    .Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0"))
                    .Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            // Data Rows
            int row = headerRow + 1;
            foreach (var e in expenses)
            {
                ws.Cell(row, 1).Value = e.ExpenseDate.ToString("dd MMM yyyy");
                ws.Cell(row, 2).Value = e.Title;
                ws.Cell(row, 3).Value = e.Category;
                ws.Cell(row, 4).Value = e.PaymentMethod;
                ws.Cell(row, 5).Value = e.Remarks ?? "—";
                ws.Cell(row, 6).Value = e.RecordedByName;
                ws.Cell(row, 7).Value = e.Amount;
                ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0";
                ws.Range(row, 1, row, 7).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                row++;
            }

            // Total Row
            ws.Cell(row, 6).Value = "Total:";
            ws.Cell(row, 6).Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            ws.Cell(row, 7).Value = summary.TotalExpenses;
            ws.Cell(row, 7).Style.Font.SetBold().NumberFormat.Format = "#,##0";
            ws.Range(row, 1, row, 7).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#f8fafc"))
                .Border.SetOutsideBorder(XLBorderStyleValues.Thin);

            // Auto-fit columns & Page Setup A4
            ws.Columns().AdjustToContents();
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        public byte[] ExportExpensesToWordA4(
            int year,
            int month,
            decimal feeCollected,
            MonthlyExpenseSummary summary,
            List<Expense> expenses)
        {
            string monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
            decimal netBalance = feeCollected - summary.TotalExpenses;

            using var ms = new MemoryStream();
            using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
            {
                var mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document();
                var body = mainPart.Document.AppendChild(new Body());

                // Exact A4 Page Size (11906 x 16838 twips)
                var sectionProps = new SectionProperties(
                    new PageSize { Width = 11906U, Height = 16838U, Orient = PageOrientationValues.Portrait },
                    new PageMargin { Top = 720, Right = 720, Bottom = 720, Left = 720 }
                );

                // Title & Institute Header (Dynamic from appsettings.json)
                body.AppendChild(CreateParagraph(_institute.Title, true, "32", "181a38", JustificationValues.Center));
                if (!string.IsNullOrWhiteSpace(_institute.SubTitle))
                    body.AppendChild(CreateParagraph(_institute.SubTitle, false, "20", "475569", JustificationValues.Center));

                string contactLine = string.Join("  |  ", new[]
                {
                    _institute.Address,
                    string.IsNullOrWhiteSpace(_institute.ContactNo) ? null : $"Contact: {_institute.ContactNo}",
                    _institute.Email
                }.Where(s => !string.IsNullOrWhiteSpace(s)));

                if (!string.IsNullOrWhiteSpace(contactLine))
                    body.AppendChild(CreateParagraph(contactLine, false, "18", "64748b", JustificationValues.Center));

                body.AppendChild(CreateParagraph(
                    $"Expense Report — {monthName} {year}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}",
                    true, "20", "181a38", JustificationValues.Center));
                body.AppendChild(new Paragraph(new Run(new Text(""))));

                // KPI Summary Table
                var kpiTable = CreateStyledTable();
                kpiTable.AppendChild(CreateRow(new[]
                {
                    ("Total Fee Collected", $"PKR {feeCollected:N0}"),
                    ("Total Expenses", $"PKR {summary.TotalExpenses:N0}"),
                    ("Net Balance", $"{(netBalance < 0 ? "-" : "")}PKR {Math.Abs(netBalance):N0}")
                }, true));
                kpiTable.AppendChild(CreateRow(new[]
                {
                    ("Cash Spent", $"PKR {summary.CashSpent:N0}"),
                    ("Online Spent", $"PKR {summary.OnlineSpent:N0}"),
                    ("Total Entries", $"{summary.ExpenseCount}")
                }, false));
                body.AppendChild(kpiTable);
                body.AppendChild(new Paragraph(new Run(new Text(""))));

                // Expense Records Table
                body.AppendChild(CreateParagraph("Expense Details", true, "24", "181a38", JustificationValues.Left));

                var table = CreateStyledTable();
                table.AppendChild(CreateHeaderRow("Date", "Title", "Category", "Method", "Amount (PKR)"));

                foreach (var e in expenses)
                {
                    table.AppendChild(CreateDataRow(
                        e.ExpenseDate.ToString("dd MMM yyyy"),
                        e.Title,
                        e.Category,
                        e.PaymentMethod,
                        $"PKR {e.Amount:N0}"
                    ));
                }

                table.AppendChild(CreateHeaderRow("", "", "", "TOTAL", $"PKR {summary.TotalExpenses:N0}"));
                body.AppendChild(table);

                // Optional Footer Note from appsettings.json
                if (!string.IsNullOrWhiteSpace(_institute.ReceiptFooterNote))
                {
                    body.AppendChild(new Paragraph(new Run(new Text(""))));
                    body.AppendChild(CreateParagraph(_institute.ReceiptFooterNote, false, "16", "64748b", JustificationValues.Center));
                }

                body.AppendChild(sectionProps);
                mainPart.Document.Save();
            }

            return ms.ToArray();
        }

        public Task<byte[]> ExportStudentsExcelAsync(
            List<StudentDirectoryRow> students,
            string reportTitle,
            string filterSummary)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Students Report");

            // Title (Dynamic from appsettings.json)
            ws.Cell(1, 1).Value = $"{_institute.Title} — {reportTitle}";
            ws.Range(1, 1, 1, 8).Merge().Style
                .Font.SetBold(true)
                .Font.SetFontSize(14)
                .Font.SetFontColor(XLColor.White)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38"))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                .Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Row(1).Height = 28;

            // Institute Subtitle / Address Row
            string infoLine = string.Join("  |  ", new[]
            {
                _institute.SubTitle,
                _institute.Address,
                string.IsNullOrWhiteSpace(_institute.ContactNo) ? null : $"Contact: {_institute.ContactNo}"
            }.Where(s => !string.IsNullOrWhiteSpace(s)));

            if (!string.IsNullOrWhiteSpace(infoLine))
            {
                ws.Cell(2, 1).Value = infoLine;
                ws.Range(2, 1, 2, 8).Merge().Style
                    .Font.SetFontSize(9)
                    .Font.SetFontColor(XLColor.FromHtml("#475569"))
                    .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            }

            // Filter Metadata Row
            ws.Cell(3, 1).Value = $"Filter: {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}  |  Total: {students.Count}";
            ws.Range(3, 1, 3, 8).Merge().Style
                .Font.SetItalic(true)
                .Font.SetFontSize(10)
                .Font.SetFontColor(XLColor.FromHtml("#475569"))
                .Fill.SetBackgroundColor(XLColor.FromHtml("#f8fafc"))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            // Table Headers
            int headerRow = 5;
            string[] headers = { "Student ID", "Student Name", "Father Name", "Contact", "Enrolled Courses", "Paid (PKR)", "Due (PKR)", "Status" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(headerRow, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.SetBold(true)
                    .Font.SetFontColor(XLColor.FromHtml("#1e293b"))
                    .Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0"))
                    .Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            // Data Rows
            int row = headerRow + 1;
            foreach (var st in students)
            {
                ws.Cell(row, 1).Value = st.StudentId;
                ws.Cell(row, 2).Value = st.StudentName;
                ws.Cell(row, 3).Value = st.FatherName;
                ws.Cell(row, 4).Value = st.Contact;
                ws.Cell(row, 5).Value = st.CourseTitles.Any() ? string.Join(", ", st.CourseTitles) : "None";
                ws.Cell(row, 6).Value = st.TotalPaid;
                ws.Cell(row, 7).Value = st.RemainingBalance;
                ws.Cell(row, 8).Value = st.Status;

                ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0";
                ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0";
                ws.Range(row, 1, row, 8).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);

                row++;
            }

            // Totals Row
            ws.Cell(row, 5).Value = "TOTAL:";
            ws.Cell(row, 5).Style.Font.SetBold(true).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            ws.Cell(row, 6).FormulaA1 = students.Count > 0 ? $"SUM(F{headerRow + 1}:F{row - 1})" : "0";
            ws.Cell(row, 7).FormulaA1 = students.Count > 0 ? $"SUM(G{headerRow + 1}:G{row - 1})" : "0";
            ws.Range(row, 6, row, 7).Style
                .Font.SetBold(true)
                .NumberFormat.Format = "#,##0";
            ws.Range(row, 1, row, 8).Style
                .Fill.SetBackgroundColor(XLColor.FromHtml("#f8fafc"))
                .Border.SetOutsideBorder(XLBorderStyleValues.Thin);

            // Auto-fit & A4 Landscape Page Setup
            ws.Columns().AdjustToContents();
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;

            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportStudentsWordAsync(
            List<StudentDirectoryRow> students,
            string reportTitle,
            string filterSummary)
        {
            using var ms = new MemoryStream();
            using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
            {
                var mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document();
                var body = mainPart.Document.AppendChild(new Body());

                // Exact A4 Landscape Page Size (16838 x 11906 twips)
                var sectionProps = new SectionProperties(
                    new PageSize { Width = 16838U, Height = 11906U, Orient = PageOrientationValues.Landscape },
                    new PageMargin { Top = 720, Right = 720, Bottom = 720, Left = 720 }
                );

                // Institute Header (Dynamic from appsettings.json)
                body.AppendChild(CreateParagraph(_institute.Title, true, "32", "181a38", JustificationValues.Center));
                if (!string.IsNullOrWhiteSpace(_institute.SubTitle))
                    body.AppendChild(CreateParagraph(_institute.SubTitle, false, "20", "475569", JustificationValues.Center));

                string contactLine = string.Join("  |  ", new[]
                {
                    _institute.Address,
                    string.IsNullOrWhiteSpace(_institute.ContactNo) ? null : $"Contact: {_institute.ContactNo}",
                    _institute.Email
                }.Where(s => !string.IsNullOrWhiteSpace(s)));

                if (!string.IsNullOrWhiteSpace(contactLine))
                    body.AppendChild(CreateParagraph(contactLine, false, "18", "64748b", JustificationValues.Center));

                body.AppendChild(CreateParagraph(
                    $"{reportTitle}  |  Filter: {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}  |  Total: {students.Count}",
                    true, "18", "181a38", JustificationValues.Center));
                body.AppendChild(new Paragraph(new Run(new Text(""))));

                // Table
                var table = CreateStyledTable();

                string[] headers = { "Student ID", "Student Name", "Father Name", "Contact", "Courses", "Paid (PKR)", "Due (PKR)", "Status" };
                var headerRow = new TableRow();
                foreach (var h in headers)
                {
                    headerRow.AppendChild(CreateCell(h, bold: true, bgHex: "181a38", colorHex: "FFFFFF"));
                }
                table.AppendChild(headerRow);

                foreach (var st in students)
                {
                    var dataRow = new TableRow();
                    dataRow.AppendChild(CreateCell(st.StudentId));
                    dataRow.AppendChild(CreateCell(st.StudentName, bold: true));
                    dataRow.AppendChild(CreateCell(st.FatherName));
                    dataRow.AppendChild(CreateCell(st.Contact));
                    dataRow.AppendChild(CreateCell(st.CourseTitles.Any() ? string.Join(", ", st.CourseTitles) : "None"));
                    dataRow.AppendChild(CreateCell(st.TotalPaid.ToString("N0")));
                    dataRow.AppendChild(CreateCell(st.RemainingBalance.ToString("N0"), colorHex: st.HasDue ? "DC2626" : "059669"));
                    dataRow.AppendChild(CreateCell(st.Status));
                    table.AppendChild(dataRow);
                }

                // Totals Row
                var totalRow = new TableRow();
                for (int i = 0; i < 4; i++) totalRow.AppendChild(CreateCell("", bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell("TOTAL:", bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell(students.Sum(s => s.TotalPaid).ToString("N0"), bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell(students.Sum(s => s.RemainingBalance).ToString("N0"), bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell("", bgHex: "f1f5f9"));
                table.AppendChild(totalRow);

                body.AppendChild(table);

                // Optional Footer Note from appsettings.json
                if (!string.IsNullOrWhiteSpace(_institute.ReceiptFooterNote))
                {
                    body.AppendChild(new Paragraph(new Run(new Text(""))));
                    body.AppendChild(CreateParagraph(_institute.ReceiptFooterNote, false, "16", "64748b", JustificationValues.Center));
                }

                body.AppendChild(sectionProps);
                mainPart.Document.Save();
            }

            return Task.FromResult(ms.ToArray());
        }

        private static Paragraph CreateParagraph(string text, bool bold, string fontSizeHalfPt, string hexColor, JustificationValues align)
        {
            var rPr = new RunProperties(
                new Color { Val = hexColor },
                new FontSize { Val = fontSizeHalfPt }
            );
            if (bold) rPr.AppendChild(new Bold());

            var pPr = new ParagraphProperties(new Justification { Val = align });
            return new Paragraph(
                pPr,
                new Run(rPr, new Text(text) { Space = SpaceProcessingModeValues.Preserve })
            );
        }

        private static Table CreateStyledTable()
        {
            return new Table(new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4, Color = "cbd5e1" },
                    new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "cbd5e1" },
                    new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "cbd5e1" },
                    new RightBorder { Val = BorderValues.Single, Size = 4, Color = "cbd5e1" },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "e2e8f0" },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "e2e8f0" }
                )
            ));
        }

        private static TableRow CreateHeaderRow(params string[] cols)
        {
            var row = new TableRow();
            foreach (var col in cols)
            {
                var tc = new TableCell(
                    new TableCellProperties(new Shading { Val = ShadingPatternValues.Clear, Fill = "f1f5f9" }),
                    new Paragraph(new Run(
                        new RunProperties(new Bold(), new FontSize { Val = "20" }),
                        new Text(col) { Space = SpaceProcessingModeValues.Preserve }
                    ))
                );
                row.AppendChild(tc);
            }
            return row;
        }

        private static TableRow CreateDataRow(params string[] cols)
        {
            var row = new TableRow();
            foreach (var col in cols)
            {
                var tc = new TableCell(
                    new Paragraph(new Run(
                        new RunProperties(new FontSize { Val = "18" }),
                        new Text(col) { Space = SpaceProcessingModeValues.Preserve }
                    ))
                );
                row.AppendChild(tc);
            }
            return row;
        }

        private static TableRow CreateRow((string Label, string Value)[] items, bool isHighlight)
        {
            var row = new TableRow();
            foreach (var item in items)
            {
                var tcPr = new TableCellProperties();
                if (isHighlight)
                    tcPr.AppendChild(new Shading { Val = ShadingPatternValues.Clear, Fill = "f8fafc" });

                var p = new Paragraph(
                    new Run(
                        new RunProperties(new FontSize { Val = "16" }, new Color { Val = "64748b" }),
                        new Text($"{item.Label}: ") { Space = SpaceProcessingModeValues.Preserve }
                    ),
                    new Run(
                        new RunProperties(new Bold(), new FontSize { Val = "20" }, new Color { Val = "0f172a" }),
                        new Text(item.Value) { Space = SpaceProcessingModeValues.Preserve }
                    )
                );
                row.AppendChild(new TableCell(tcPr, p));
            }
            return row;
        }

        private static TableCell CreateCell(string text, bool bold = false, string? bgHex = null, string colorHex = "1e293b")
        {
            var props = new TableCellProperties(
                new TableCellMargin(
                    new TopMargin { Width = "80", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "80", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "100", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "100", Type = TableWidthUnitValues.Dxa }
                )
            );
            if (!string.IsNullOrWhiteSpace(bgHex))
                props.AppendChild(new Shading { Fill = bgHex, Val = ShadingPatternValues.Clear });

            var runProps = new RunProperties(new FontSize { Val = "17" }, new Color { Val = colorHex });
            if (bold) runProps.AppendChild(new Bold());

            return new TableCell(
                props,
                new Paragraph(new Run(runProps, new Text(text ?? string.Empty) { Space = SpaceProcessingModeValues.Preserve }))
            );
        }
        public Task<byte[]> ExportFeeReceiptsExcelAsync(
    List<RecentReceiptRow> receipts,
    string reportTitle,
    string filterSummary,
    decimal totalCash,
    decimal totalOnline)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Fee Receipts");

            // Header
            ws.Cell(1, 1).Value = $"{_institute.Title} — {reportTitle}";
            ws.Range(1, 1, 1, 8).Merge().Style
                .Font.SetBold(true).Font.SetFontSize(14).Font.SetFontColor(XLColor.White)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38"))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                .Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Row(1).Height = 28;

            ws.Cell(2, 1).Value = $"Filter: {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}  |  Total Receipts: {receipts.Count}";
            ws.Range(2, 1, 2, 8).Merge().Style
                .Font.SetItalic(true).Font.SetFontSize(10).Font.SetFontColor(XLColor.FromHtml("#475569"))
                .Fill.SetBackgroundColor(XLColor.FromHtml("#f8fafc"))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            // Summary KPIs
            ws.Cell(4, 1).Value = "Cash Collected (PKR):";
            ws.Cell(4, 2).Value = totalCash;
            ws.Cell(4, 4).Value = "Online / Bank (PKR):";
            ws.Cell(4, 5).Value = totalOnline;
            ws.Cell(4, 7).Value = "Grand Total (PKR):";
            ws.Cell(4, 8).Value = totalCash + totalOnline;
            ws.Range(4, 1, 4, 8).Style.Font.SetBold(true);
            ws.Cell(4, 2).Style.NumberFormat.Format = "#,##0";
            ws.Cell(4, 5).Style.NumberFormat.Format = "#,##0";
            ws.Cell(4, 8).Style.NumberFormat.Format = "#,##0";

            // Table Headers
            int headerRow = 6;
            string[] headers = { "Receipt ID", "Date & Time", "Student ID", "Student Name", "Father Name", "Course / Head", "Method", "Collected By", "Amount (PKR)" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(headerRow, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.SetBold(true)
                    .Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0"))
                    .Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            int row = headerRow + 1;
            foreach (var r in receipts)
            {
                ws.Cell(row, 1).Value = r.TxnCode;
                ws.Cell(row, 2).Value = r.PaymentDate.ToString("dd MMM yyyy hh:mm tt");
                ws.Cell(row, 3).Value = r.StudentId;
                ws.Cell(row, 4).Value = r.StudentName;
                ws.Cell(row, 5).Value = r.FatherName;
                ws.Cell(row, 6).Value = $"{r.CourseName} ({r.Head})";
                ws.Cell(row, 7).Value = r.PaymentMethod;
                ws.Cell(row, 8).Value = r.ReceivedByName;
                ws.Cell(row, 9).Value = r.AmountPaid;
                ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0";
                ws.Range(row, 1, row, 9).Style.Border.SetOutsideBorder(XLBorderStyleValues.Hair);
                row++;
            }

            // Total Row
            ws.Cell(row, 8).Value = "TOTAL:";
            ws.Cell(row, 8).Style.Font.SetBold(true).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            ws.Cell(row, 9).FormulaA1 = receipts.Count > 0 ? $"SUM(I{headerRow + 1}:I{row - 1})" : "0";
            ws.Cell(row, 9).Style.Font.SetBold(true).NumberFormat.Format = "#,##0";
            ws.Range(row, 1, row, 9).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#f1f5f9"))
                .Border.SetOutsideBorder(XLBorderStyleValues.Thin);

            ws.Columns().AdjustToContents();
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportFeeReceiptsWordAsync(
            List<RecentReceiptRow> receipts,
            string reportTitle,
            string filterSummary,
            decimal totalCash,
            decimal totalOnline)
        {
            using var ms = new MemoryStream();
            using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
            {
                var mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document();
                var body = mainPart.Document.AppendChild(new Body());

                var sectionProps = new SectionProperties(
                    new PageSize { Width = 16838U, Height = 11906U, Orient = PageOrientationValues.Landscape },
                    new PageMargin { Top = 720, Right = 720, Bottom = 720, Left = 720 }
                );

                body.AppendChild(CreateParagraph(_institute.Title, true, "32", "181a38", JustificationValues.Center));
                if (!string.IsNullOrWhiteSpace(_institute.SubTitle))
                    body.AppendChild(CreateParagraph(_institute.SubTitle, false, "20", "475569", JustificationValues.Center));

                body.AppendChild(CreateParagraph(
                    $"{reportTitle}  |  {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}",
                    true, "18", "181a38", JustificationValues.Center));
                body.AppendChild(CreateParagraph(
                    $"Cash: PKR {totalCash:N0}   |   Online / Bank: PKR {totalOnline:N0}   |   Grand Total: PKR {(totalCash + totalOnline):N0}   |   Receipts: {receipts.Count}",
                    true, "18", "059669", JustificationValues.Center));
                body.AppendChild(new Paragraph(new Run(new Text(""))));

                var table = CreateStyledTable();
                string[] headers = { "Receipt ID", "Date & Time", "Student", "Course / Head", "Method", "Collected By", "Amount (PKR)" };
                var headerRow = new TableRow();
                foreach (var h in headers)
                    headerRow.AppendChild(CreateCell(h, bold: true, bgHex: "181a38", colorHex: "FFFFFF"));
                table.AppendChild(headerRow);

                foreach (var r in receipts)
                {
                    var dataRow = new TableRow();
                    dataRow.AppendChild(CreateCell(r.TxnCode));
                    dataRow.AppendChild(CreateCell(r.PaymentDate.ToString("dd MMM • hh:mm tt")));
                    dataRow.AppendChild(CreateCell($"{r.StudentName} (S/O {r.FatherName})", bold: true));
                    dataRow.AppendChild(CreateCell($"{r.CourseName} ({r.Head})"));
                    dataRow.AppendChild(CreateCell(r.PaymentMethod));
                    dataRow.AppendChild(CreateCell(r.ReceivedByName));
                    dataRow.AppendChild(CreateCell(r.AmountPaid.ToString("N0"), bold: true, colorHex: "059669"));
                    table.AppendChild(dataRow);
                }

                var totalRow = new TableRow();
                for (int i = 0; i < 5; i++) totalRow.AppendChild(CreateCell("", bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell("TOTAL:", bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell(receipts.Sum(r => r.AmountPaid).ToString("N0"), bold: true, bgHex: "f1f5f9"));
                table.AppendChild(totalRow);

                body.AppendChild(table);
                body.AppendChild(sectionProps);
                mainPart.Document.Save();
            }

            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportCollectorSummaryExcelAsync(
            List<CollectorSummaryRow> collectors,
            string reportTitle,
            string filterSummary)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Collector Summary");

            ws.Cell(1, 1).Value = $"{_institute.Title} — {reportTitle}";
            ws.Range(1, 1, 1, 4).Merge().Style
                .Font.SetBold(true).Font.SetFontSize(14).Font.SetFontColor(XLColor.White)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38"))
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Row(1).Height = 28;

            ws.Cell(2, 1).Value = $"Filter: {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}";
            ws.Range(2, 1, 2, 4).Merge().Style.Font.SetItalic(true).Font.SetFontSize(10).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            string[] headers = { "Collector / Staff Name", "Receipts Count", "Total Collected (PKR)", "Share (%)" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.SetBold(true).Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0")).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            int row = 5;
            foreach (var c in collectors)
            {
                ws.Cell(row, 1).Value = c.Name;
                ws.Cell(row, 2).Value = c.ReceiptsCount;
                ws.Cell(row, 3).Value = c.TotalCollected;
                ws.Cell(row, 4).Value = c.SharePercent;
                ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0";
                ws.Range(row, 1, row, 4).Style.Border.SetOutsideBorder(XLBorderStyleValues.Hair);
                row++;
            }

            ws.Cell(row, 1).Value = "TOTAL";
            ws.Cell(row, 2).FormulaA1 = collectors.Count > 0 ? $"SUM(B5:B{row - 1})" : "0";
            ws.Cell(row, 3).FormulaA1 = collectors.Count > 0 ? $"SUM(C5:C{row - 1})" : "0";
            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0";
            ws.Range(row, 1, row, 4).Style.Font.SetBold(true).Fill.SetBackgroundColor(XLColor.FromHtml("#f1f5f9"));

            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportCollectorSummaryWordAsync(
            List<CollectorSummaryRow> collectors,
            string reportTitle,
            string filterSummary)
        {
            using var ms = new MemoryStream();
            using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
            {
                var mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document();
                var body = mainPart.Document.AppendChild(new Body());

                var sectionProps = new SectionProperties(
                    new PageSize { Width = 11906U, Height = 16838U, Orient = PageOrientationValues.Portrait },
                    new PageMargin { Top = 720, Right = 720, Bottom = 720, Left = 720 }
                );

                body.AppendChild(CreateParagraph(_institute.Title, true, "30", "181a38", JustificationValues.Center));
                body.AppendChild(CreateParagraph($"{reportTitle}  |  {filterSummary}", true, "18", "475569", JustificationValues.Center));
                body.AppendChild(new Paragraph(new Run(new Text(""))));

                var table = CreateStyledTable();
                var headerRow = new TableRow();
                foreach (var h in new[] { "Collector / Staff Name", "Receipts Count", "Total Collected (PKR)", "Share (%)" })
                    headerRow.AppendChild(CreateCell(h, bold: true, bgHex: "181a38", colorHex: "FFFFFF"));
                table.AppendChild(headerRow);

                foreach (var c in collectors)
                {
                    var dataRow = new TableRow();
                    dataRow.AppendChild(CreateCell(c.Name, bold: true));
                    dataRow.AppendChild(CreateCell(c.ReceiptsCount.ToString()));
                    dataRow.AppendChild(CreateCell(c.TotalCollected.ToString("N0"), bold: true, colorHex: "059669"));
                    dataRow.AppendChild(CreateCell($"{c.SharePercent}%"));
                    table.AppendChild(dataRow);
                }

                var totalRow = new TableRow();
                totalRow.AppendChild(CreateCell("TOTAL", bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell(collectors.Sum(c => c.ReceiptsCount).ToString(), bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell(collectors.Sum(c => c.TotalCollected).ToString("N0"), bold: true, bgHex: "f1f5f9"));
                totalRow.AppendChild(CreateCell("100%", bold: true, bgHex: "f1f5f9"));
                table.AppendChild(totalRow);

                body.AppendChild(table);
                body.AppendChild(sectionProps);
                mainPart.Document.Save();
            }
            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportDailyBreakdownExcelAsync(List<DailySummaryRow> dailyRows, string reportTitle, string filterSummary)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Daily Breakdown");

            ws.Cell(1, 1).Value = $"{_institute.Title} — {reportTitle}";
            ws.Range(1, 1, 1, 6).Merge().Style.Font.SetBold(true).Font.SetFontSize(14).Font.SetFontColor(XLColor.White)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38")).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Cell(2, 1).Value = $"Filter: {filterSummary}  |  Generated: {DateTime.Now:dd MMM yyyy hh:mm tt}";
            ws.Range(2, 1, 2, 6).Merge().Style.Font.SetItalic(true).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            string[] headers = { "Date", "Day", "Receipts", "Cash (PKR)", "Online / Bank (PKR)", "Total (PKR)" };
            for (int i = 0; i < headers.Length; i++)
            {
                var c = ws.Cell(4, i + 1);
                c.Value = headers[i];
                c.Style.Font.SetBold(true).Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0")).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            int row = 5;
            foreach (var d in dailyRows)
            {
                ws.Cell(row, 1).Value = d.DateLabel;
                ws.Cell(row, 2).Value = d.DayName;
                ws.Cell(row, 3).Value = d.ReceiptsCount;
                ws.Cell(row, 4).Value = d.CashAmount;
                ws.Cell(row, 5).Value = d.OnlineAmount;
                ws.Cell(row, 6).Value = d.TotalAmount;
                ws.Range(row, 4, row, 6).Style.NumberFormat.Format = "#,##0";
                row++;
            }

            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Task.FromResult(ms.ToArray());
        }

        public Task<byte[]> ExportYearlySummaryExcelAsync(List<MonthlySummaryRow> yearRows, int year, string reportTitle)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add($"Yearly Summary {year}");

            ws.Cell(1, 1).Value = $"{_institute.Title} — {reportTitle} ({year})";
            ws.Range(1, 1, 1, 6).Merge().Style.Font.SetBold(true).Font.SetFontSize(14).Font.SetFontColor(XLColor.White)
                .Fill.SetBackgroundColor(XLColor.FromHtml("#181a38")).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            string[] headers = { "Month", "Total Billed", "Discounts", "Cash Collected", "Remaining Due", "Pending Count" };
            for (int i = 0; i < headers.Length; i++)
            {
                var c = ws.Cell(3, i + 1);
                c.Value = headers[i];
                c.Style.Font.SetBold(true).Fill.SetBackgroundColor(XLColor.FromHtml("#e2e8f0")).Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            }

            int row = 4;
            foreach (var m in yearRows)
            {
                ws.Cell(row, 1).Value = $"{m.MonthName} {m.Year}";
                ws.Cell(row, 2).Value = m.Billed;
                ws.Cell(row, 3).Value = m.Discount;
                ws.Cell(row, 4).Value = m.Collected;
                ws.Cell(row, 5).Value = m.Due;
                ws.Cell(row, 6).Value = m.PendingCount;
                ws.Range(row, 2, row, 5).Style.NumberFormat.Format = "#,##0";
                row++;
            }

            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Task.FromResult(ms.ToArray());
        }
    }
}