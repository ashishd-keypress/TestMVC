using System;
using System.IO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TestMVC.Models;

namespace Utility
{
    public static class PurchasePdfGenerator
    {
        static PurchasePdfGenerator()
        {
            // Set QuestPDF license to Community
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public static byte[] GeneratePdf(Purchase purchase)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial").FontColor(Colors.Black));

                    // Header
                    page.Header().Element(header => ComposeHeader(header, purchase));

                    // Content
                    page.Content().Element(content => ComposeContent(content, purchase));

                    // Footer
                    page.Footer().Element(footer => ComposeFooter(footer, purchase));
                });
            });

            return document.GeneratePdf();
        }

        private static void ComposeHeader(IContainer container, Purchase purchase)
        {
            container.Column(column =>
            {
                // Top Row: Company Name & Voucher Title
                column.Item().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("TestMVC STORE MANAGER").FontSize(16).Bold().FontColor(Colors.Black);
                        col.Item().Text("PURCHASE INWARD VOUCHER & STOCK RECEIPT").FontSize(10).SemiBold().FontColor(Colors.Black);
                        col.Item().Text("Mobile Phone & Electronics Inventory Management").FontSize(8).FontColor(Colors.Black);
                    });

                    row.ConstantItem(120).AlignRight().Column(col =>
                    {
                        col.Item().Border(1).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(purchase.Status?.ToUpper() ?? "RECEIVED").FontSize(10).Bold().FontColor(Colors.Black);
                    });
                });

                // Solid black divider rule
                column.Item().PaddingTop(6).PaddingBottom(10).LineHorizontal(1.5f).LineColor(Colors.Black);

                // Meta Details: Supplier & Invoice Info
                column.Item().Row(row =>
                {
                    // Supplier Information
                    row.RelativeItem().Border(1).BorderColor(Colors.Black).Padding(8).Column(col =>
                    {
                        col.Item().Text("SUPPLIER INFORMATION").FontSize(8).Bold().FontColor(Colors.Black);
                        col.Item().PaddingTop(2).Text(purchase.SupplierName ?? "Unknown Supplier").FontSize(12).Bold().FontColor(Colors.Black);
                        if (!string.IsNullOrWhiteSpace(purchase.SupplierPhone))
                        {
                            col.Item().Text($"Phone: {purchase.SupplierPhone}").FontSize(9).FontColor(Colors.Black);
                        }
                    });

                    row.ConstantItem(10); // Spacer

                    // Inward / Invoice Details
                    row.RelativeItem().Border(1).BorderColor(Colors.Black).Padding(8).Column(col =>
                    {
                        col.Item().Text("INVOICE & INWARD DETAILS").FontSize(8).Bold().FontColor(Colors.Black);
                        col.Item().PaddingTop(2).Row(r =>
                        {
                            r.AutoItem().Text("Bill / Invoice No: ").Bold();
                            r.RelativeItem().Text(purchase.InvoiceNumber ?? "-").Bold();
                        });
                        col.Item().Row(r =>
                        {
                            r.AutoItem().Text("Purchase Date: ").Bold();
                            r.RelativeItem().Text(purchase.PurchaseDate.ToString("yyyy-MM-dd"));
                        });
                        col.Item().Row(r =>
                        {
                            r.AutoItem().Text("Recorded On: ");
                            r.RelativeItem().Text(purchase.CreatedDate.ToString("yyyy-MM-dd hh:mm tt"));
                        });
                    });
                });

                column.Item().PaddingBottom(12);
            });
        }

        private static void ComposeContent(IContainer container, Purchase purchase)
        {
            container.Column(column =>
            {
                // Items Table
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(30);  // #
                        columns.RelativeColumn(3);  // Product Name
                        columns.ConstantColumn(50);  // Qty
                        columns.ConstantColumn(85);  // Unit Cost
                        columns.ConstantColumn(95);  // Total
                    });

                    // Table Header
                    table.Header(header =>
                    {
                        header.Cell().Border(1).BorderColor(Colors.Black).Background(Colors.Grey.Lighten4).Padding(4).AlignCenter().Text("#").Bold();
                        header.Cell().Border(1).BorderColor(Colors.Black).Background(Colors.Grey.Lighten4).Padding(4).Text("PRODUCT DESCRIPTION").Bold();
                        header.Cell().Border(1).BorderColor(Colors.Black).Background(Colors.Grey.Lighten4).Padding(4).AlignCenter().Text("QTY").Bold();
                        header.Cell().Border(1).BorderColor(Colors.Black).Background(Colors.Grey.Lighten4).Padding(4).AlignRight().Text("UNIT COST (INR)").Bold();
                        header.Cell().Border(1).BorderColor(Colors.Black).Background(Colors.Grey.Lighten4).Padding(4).AlignRight().Text("TOTAL (INR)").Bold();
                    });

                    // Table Rows
                    int index = 1;
                    if (purchase.Items != null && purchase.Items.Count > 0)
                    {
                        foreach (var item in purchase.Items)
                        {
                            table.Cell().Border(1).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(index.ToString());
                            table.Cell().Border(1).BorderColor(Colors.Black).Padding(4).Column(col =>
                            {
                                col.Item().Text(item.ProductName ?? "Product").Bold();
                                if (item.TrackIMEI)
                                {
                                    col.Item().Text("[IMEI Tracked Devices Added into Stock]").FontSize(7.5f).Italic().FontColor(Colors.Grey.Darken2);
                                }
                            });
                            table.Cell().Border(1).BorderColor(Colors.Black).Padding(4).AlignCenter().Text(item.Quantity.ToString());
                            table.Cell().Border(1).BorderColor(Colors.Black).Padding(4).AlignRight().Text($"Rs. {item.UnitCost:N2}");
                            table.Cell().Border(1).BorderColor(Colors.Black).Padding(4).AlignRight().Text($"Rs. {item.TotalAmount:N2}").Bold();
                            index++;
                        }
                    }
                    else
                    {
                        table.Cell().ColumnSpan(5).Border(1).BorderColor(Colors.Black).Padding(8).AlignCenter().Text("No items recorded.").Italic();
                    }
                });

                // Summary Section
                column.Item().PaddingTop(10).Row(row =>
                {
                    // Left: Notes / Terms
                    row.RelativeItem().PaddingRight(20).Column(col =>
                    {
                        if (!string.IsNullOrWhiteSpace(purchase.Notes))
                        {
                            col.Item().Text("PURCHASE NOTES:").FontSize(8).Bold().FontColor(Colors.Black);
                            col.Item().Text(purchase.Notes).FontSize(8).FontColor(Colors.Black);
                            col.Item().PaddingBottom(6);
                        }
                        col.Item().Text("TERMS & STOCK VERIFICATION:").FontSize(8).Bold().FontColor(Colors.Black);
                        col.Item().Text("1. Goods received in good condition and physical quantities verified.").FontSize(7.5f).FontColor(Colors.Black);
                        col.Item().Text("2. Stock units immediately added to warehouse active inventory.").FontSize(7.5f).FontColor(Colors.Black);
                        col.Item().Text("3. Computer generated inward voucher. No signature alteration allowed.").FontSize(7.5f).FontColor(Colors.Black);
                    });

                    // Right: Financial Summary Box
                    row.ConstantItem(240).Border(1).BorderColor(Colors.Black).Padding(6).Column(col =>
                    {
                        col.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Sub Total:");
                            r.AutoItem().Text($"Rs. {purchase.SubTotal:N2}").SemiBold();
                        });

                        if (purchase.Discount > 0)
                        {
                            col.Item().PaddingTop(2).Row(r =>
                            {
                                r.RelativeItem().Text("Discount:");
                                r.AutoItem().Text($"-Rs. {purchase.Discount:N2}");
                            });
                        }

                        if (purchase.TaxAmount > 0)
                        {
                            col.Item().PaddingTop(2).Row(r =>
                            {
                                r.RelativeItem().Text("Tax / GST:");
                                r.AutoItem().Text($"+Rs. {purchase.TaxAmount:N2}");
                            });
                        }

                        col.Item().PaddingTop(4).PaddingBottom(4).LineHorizontal(1).LineColor(Colors.Black);

                        col.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Grand Total:").Bold().FontSize(10);
                            r.AutoItem().Text($"Rs. {purchase.GrandTotal:N2}").Bold().FontSize(10);
                        });

                        col.Item().PaddingTop(3).Row(r =>
                        {
                            r.RelativeItem().Text("Paid to Supplier:");
                            r.AutoItem().Text($"Rs. {purchase.PaidAmount:N2}").SemiBold();
                        });

                        if (purchase.DueAmount > 0)
                        {
                            col.Item().PaddingTop(3).BorderTop(1).BorderColor(Colors.Black).PaddingTop(2).Row(r =>
                            {
                                r.RelativeItem().Text("Balance Due:").Bold();
                                r.AutoItem().Text($"Rs. {purchase.DueAmount:N2}").Bold();
                            });
                        }
                    });
                });

                // Signature Section
                column.Item().PaddingTop(35).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().LineHorizontal(1).LineColor(Colors.Black);
                        col.Item().PaddingTop(4).AlignCenter().Text("Received & Verified By (Store / Warehouse)").FontSize(8).Bold();
                    });

                    row.ConstantItem(60); // Spacer

                    row.RelativeItem().Column(col =>
                    {
                        col.Item().LineHorizontal(1).LineColor(Colors.Black);
                        col.Item().PaddingTop(4).AlignCenter().Text("Authorized Signatory (Supplier / Transporter)").FontSize(8).Bold();
                    });
                });
            });
        }

        private static void ComposeFooter(IContainer container, Purchase purchase)
        {
            container.Column(col =>
            {
                col.Item().LineHorizontal(0.5f).LineColor(Colors.Black);
                col.Item().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text($"Voucher #{purchase.InvoiceNumber} | Generated on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC").FontSize(7.5f).FontColor(Colors.Black);
                    row.AutoItem().Text(x =>
                    {
                        x.Span("Page ");
                        x.CurrentPageNumber();
                        x.Span(" of ");
                        x.TotalPages();
                    });
                });
            });
        }
    }
}
