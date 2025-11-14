using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using baitaplon01.Data;
using System.Text;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ReportsController> _logger;

        public ReportsController(ApplicationDbContext context, ILogger<ReportsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Admin/Reports
        public IActionResult Index()
        {
            return View();
        }

        // GET: Admin/Reports/Revenue
        public async Task<IActionResult> Revenue(DateTime? startDate, DateTime? endDate, string period = "month")
        {
            try
            {
                // Mặc định: tháng hiện tại
                if (!startDate.HasValue || !endDate.HasValue)
                {
                    var now = DateTime.Now;
                    if (period == "day")
                    {
                        startDate = now.Date;
                        endDate = now.Date.AddDays(1).AddSeconds(-1);
                    }
                    else if (period == "week")
                    {
                        var daysUntilMonday = ((int)now.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
                        startDate = now.AddDays(-daysUntilMonday).Date;
                        endDate = startDate.Value.AddDays(7).AddSeconds(-1);
                    }
                    else if (period == "year")
                    {
                        startDate = new DateTime(now.Year, 1, 1);
                        endDate = new DateTime(now.Year, 12, 31, 23, 59, 59);
                    }
                    else // month
                    {
                        startDate = new DateTime(now.Year, now.Month, 1);
                        endDate = startDate.Value.AddMonths(1).AddSeconds(-1);
                    }
                }

                // Lấy tất cả payments đã thanh toán trong khoảng thời gian
                var payments = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Member)
                    .Where(p => p.Status == "Paid" 
                        && p.CreatedAt >= startDate.Value 
                        && p.CreatedAt <= endDate.Value)
                    .OrderByDescending(p => p.CreatedAt)
                    .ToListAsync();

                // Tính tổng doanh thu
                var totalRevenue = payments.Sum(p => p.Amount);

                // Doanh thu theo loại
                var revenueByType = payments
                    .GroupBy(p => p.PaymentType)
                    .Select(g => new
                    {
                        Type = g.Key,
                        Count = g.Count(),
                        Total = g.Sum(p => p.Amount)
                    })
                    .ToList();

                // Doanh thu theo ngày
                var revenueByDate = payments
                    .GroupBy(p => p.CreatedAt.Date)
                    .Select(g => new
                    {
                        Date = g.Key,
                        Count = g.Count(),
                        Total = g.Sum(p => p.Amount)
                    })
                    .OrderBy(x => x.Date)
                    .ToList();

                ViewBag.StartDate = startDate.Value;
                ViewBag.EndDate = endDate.Value;
                ViewBag.Period = period;
                ViewBag.TotalRevenue = totalRevenue;
                ViewBag.RevenueByType = revenueByType;
                ViewBag.RevenueByDate = revenueByDate;
                ViewBag.Payments = payments;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading revenue report.");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tải báo cáo doanh thu.";
                return View();
            }
        }

        // Export Revenue Report to Excel
        public async Task<IActionResult> ExportRevenueToExcel(DateTime? startDate, DateTime? endDate)
        {
            try
            {
                if (!startDate.HasValue || !endDate.HasValue)
                {
                    var now = DateTime.Now;
                    startDate = new DateTime(now.Year, now.Month, 1);
                    endDate = startDate.Value.AddMonths(1).AddSeconds(-1);
                }

                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var package = new ExcelPackage();
                var worksheet = package.Workbook.Worksheets.Add("Báo cáo doanh thu");

                worksheet.Cells[1, 1].Value = "BÁO CÁO DOANH THU";
                worksheet.Cells[1, 1, 1, 6].Merge = true;
                worksheet.Cells[1, 1].Style.Font.Bold = true;
                worksheet.Cells[1, 1].Style.Font.Size = 16;

                worksheet.Cells[2, 1].Value = $"Từ ngày: {startDate.Value:dd/MM/yyyy}";
                worksheet.Cells[2, 2].Value = $"Đến ngày: {endDate.Value:dd/MM/yyyy}";

                worksheet.Cells[4, 1].Value = "Ngày";
                worksheet.Cells[4, 2].Value = "Mã giao dịch";
                worksheet.Cells[4, 3].Value = "Loại";
                worksheet.Cells[4, 4].Value = "Thành viên";
                worksheet.Cells[4, 5].Value = "Sách";
                worksheet.Cells[4, 6].Value = "Số tiền (VNĐ)";

                using (var range = worksheet.Cells[4, 1, 4, 6])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                var payments = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Member)
                    .Where(p => p.Status == "Paid" 
                        && p.CreatedAt >= startDate.Value 
                        && p.CreatedAt <= endDate.Value)
                    .OrderByDescending(p => p.CreatedAt)
                    .ToListAsync();

                int row = 5;
                foreach (var payment in payments)
                {
                    worksheet.Cells[row, 1].Value = payment.CreatedAt.ToString("dd/MM/yyyy HH:mm");
                    worksheet.Cells[row, 2].Value = payment.ReferenceId ?? payment.PayOSCode ?? "N/A";
                    worksheet.Cells[row, 3].Value = payment.PaymentType == "LoanFee" ? "Phí mượn" : "Tiền phạt";
                    worksheet.Cells[row, 4].Value = payment.Loan?.Member?.FullName ?? "N/A";
                    worksheet.Cells[row, 5].Value = payment.Loan?.Book?.Title ?? "N/A";
                    worksheet.Cells[row, 6].Value = payment.Amount;
                    row++;
                }

                // Tổng doanh thu
                var totalRevenue = payments.Sum(p => p.Amount);
                worksheet.Cells[row, 5].Value = "TỔNG CỘNG:";
                worksheet.Cells[row, 5].Style.Font.Bold = true;
                worksheet.Cells[row, 6].Value = totalRevenue;
                worksheet.Cells[row, 6].Style.Font.Bold = true;

                worksheet.Cells.AutoFitColumns();

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                _logger.LogInformation("Revenue report exported to Excel successfully.");
                return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    $"BaoCaoDoanhThu_{startDate.Value:yyyyMMdd}_{endDate.Value:yyyyMMdd}.xlsx");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting revenue report to Excel.");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xuất file Excel.";
                return RedirectToAction("Revenue");
            }
        }

        // Export Books to Excel
        public async Task<IActionResult> ExportBooksToExcel()
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var package = new ExcelPackage();
                var worksheet = package.Workbook.Worksheets.Add("Danh sách sách");

                worksheet.Cells[1, 1].Value = "Tiêu đề";
                worksheet.Cells[1, 2].Value = "ISBN";
                worksheet.Cells[1, 3].Value = "Tác giả";
                worksheet.Cells[1, 4].Value = "Thể loại";
                worksheet.Cells[1, 5].Value = "Năm xuất bản";
                worksheet.Cells[1, 6].Value = "Tổng số lượng";
                worksheet.Cells[1, 7].Value = "Có sẵn";
                worksheet.Cells[1, 8].Value = "Giá";

                using (var range = worksheet.Cells[1, 1, 1, 8])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                var books = await _context.Books
                    .Include(b => b.Author)
                    .Include(b => b.Category)
                    .ToListAsync();

                int row = 2;
                foreach (var book in books)
                {
                    worksheet.Cells[row, 1].Value = book.Title;
                    worksheet.Cells[row, 2].Value = book.ISBN;
                    worksheet.Cells[row, 3].Value = book.Author?.Name;
                    worksheet.Cells[row, 4].Value = book.Category?.Name;
                    worksheet.Cells[row, 5].Value = book.PublicationYear;
                    worksheet.Cells[row, 6].Value = book.TotalCopies;
                    worksheet.Cells[row, 7].Value = book.AvailableCopies;
                    worksheet.Cells[row, 8].Value = book.Price;
                    row++;
                }

                worksheet.Cells.AutoFitColumns();

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                _logger.LogInformation("Books exported to Excel successfully.");
                return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    $"DanhSachSach_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting books to Excel.");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xuất file Excel.";
                return RedirectToAction("Index", "Books");
            }
        }

        // Export Loans to Excel
        public async Task<IActionResult> ExportLoansToExcel()
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var package = new ExcelPackage();
                var worksheet = package.Workbook.Worksheets.Add("Phiếu mượn");

                worksheet.Cells[1, 1].Value = "Mã thành viên";
                worksheet.Cells[1, 2].Value = "Tên thành viên";
                worksheet.Cells[1, 3].Value = "Tên sách";
                worksheet.Cells[1, 4].Value = "Ngày mượn";
                worksheet.Cells[1, 5].Value = "Hạn trả";
                worksheet.Cells[1, 6].Value = "Ngày trả";
                worksheet.Cells[1, 7].Value = "Tiền phạt";
                worksheet.Cells[1, 8].Value = "Trạng thái";

                using (var range = worksheet.Cells[1, 1, 1, 8])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                var loans = await _context.Loans
                    .Include(l => l.Member)
                    .Include(l => l.Book)
                    .OrderByDescending(l => l.LoanDate)
                    .ToListAsync();

                int row = 2;
                foreach (var loan in loans)
                {
                    worksheet.Cells[row, 1].Value = loan.Member.MemberCode;
                    worksheet.Cells[row, 2].Value = loan.Member.FullName;
                    worksheet.Cells[row, 3].Value = loan.Book.Title;
                    worksheet.Cells[row, 4].Value = loan.LoanDate.ToString("dd/MM/yyyy");
                    worksheet.Cells[row, 5].Value = loan.DueDate.ToString("dd/MM/yyyy");
                    worksheet.Cells[row, 6].Value = loan.ReturnDate?.ToString("dd/MM/yyyy") ?? "Chưa trả";
                    worksheet.Cells[row, 7].Value = loan.FineAmount;
                    worksheet.Cells[row, 8].Value = loan.Status;
                    row++;
                }

                worksheet.Cells.AutoFitColumns();

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                _logger.LogInformation("Loans exported to Excel successfully.");
                return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    $"PhieuMuon_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting loans to Excel.");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xuất file Excel.";
                return RedirectToAction("Index", "Loans");
            }
        }
    }
}

