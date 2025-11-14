using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;

namespace baitaplon01.Areas.Admin.Controllers
{
    public class CategoryBookCount
    {
        public string CategoryName { get; set; } = string.Empty;
        public int BookCount { get; set; }
    }

    public class MonthlyLoanCount
    {
        public string Month { get; set; } = string.Empty;
        public int LoanCount { get; set; }
    }

    public class PopularBook
    {
        public int BookId { get; set; }
        public string BookTitle { get; set; } = string.Empty;
        public int LoanCount { get; set; }
        public string AuthorName { get; set; } = string.Empty;
    }

    public class UnpopularBook
    {
        public int BookId { get; set; }
        public string BookTitle { get; set; } = string.Empty;
        public int LoanCount { get; set; }
        public int TotalCopies { get; set; }
        public int AvailableCopies { get; set; }
        public string AuthorName { get; set; } = string.Empty;
    }
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class AdminHomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AdminHomeController> _logger;

        public AdminHomeController(ApplicationDbContext context, ILogger<AdminHomeController> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                ViewBag.TotalBooks = await _context.Books.CountAsync();
                ViewBag.TotalAvailableBooks = await _context.Books.SumAsync(b => b.AvailableCopies);
                ViewBag.TotalMembers = await _context.Members.CountAsync(m => m.IsActive);
                
                // Thống kê sách mượn
                ViewBag.ActiveLoans = await _context.Loans.CountAsync(l => l.Status == "Borrowed");
                ViewBag.TotalBorrowedBooks = ViewBag.ActiveLoans; // Tổng số sách đang được mượn
                
                // Thống kê sách chưa trả (quá hạn)
                ViewBag.OverdueLoans = await _context.Loans.CountAsync(l => l.Status == "Borrowed" && l.DueDate < DateTime.Now);
                ViewBag.UnreturnedBooks = ViewBag.OverdueLoans; // Sách quá hạn chưa trả
                
                ViewBag.TotalAuthors = await _context.Authors.CountAsync();
                ViewBag.TotalCategories = await _context.Categories.CountAsync();
                
                // Top 10 sách thường xuyên được mượn
                var popularBooks = await _context.Loans
                    .Include(l => l.Book)
                        .ThenInclude(b => b.Author)
                    .GroupBy(l => l.BookId)
                    .Select(g => new PopularBook
                    {
                        BookId = g.Key,
                        BookTitle = g.First().Book.Title,
                        LoanCount = g.Count(),
                        AuthorName = g.First().Book.Author != null ? g.First().Book.Author.Name : "N/A"
                    })
                    .OrderByDescending(b => b.LoanCount)
                    .Take(10)
                    .ToListAsync();
                ViewBag.PopularBooks = popularBooks;
                
                // Sách ít được mượn hoặc chưa được mượn (để mua mới)
                var allBooks = await _context.Books
                    .Include(b => b.Author)
                    .ToListAsync();
                
                var bookLoanCounts = await _context.Loans
                    .GroupBy(l => l.BookId)
                    .Select(g => new { BookId = g.Key, LoanCount = g.Count() })
                    .ToListAsync();
                
                var unpopularBooks = allBooks
                    .Select(b => new UnpopularBook
                    {
                        BookId = b.Id,
                        BookTitle = b.Title,
                        LoanCount = bookLoanCounts.FirstOrDefault(blc => blc.BookId == b.Id)?.LoanCount ?? 0,
                        TotalCopies = b.TotalCopies,
                        AvailableCopies = b.AvailableCopies,
                        AuthorName = b.Author?.Name ?? "N/A"
                    })
                    .OrderBy(b => b.LoanCount)
                    .ThenByDescending(b => b.TotalCopies)
                    .Take(10)
                    .ToList();
                ViewBag.UnpopularBooks = unpopularBooks;
                ViewBag.RecentLoans = await _context.Loans
                    .Include(l => l.Member)
                    .Include(l => l.Book)
                    .OrderByDescending(l => l.LoanDate)
                    .Take(5)
                    .ToListAsync();
                var booksByCategory = await _context.Books
                    .Include(b => b.Category)
                    .GroupBy(b => b.Category.Name)
                    .Select(g => new CategoryBookCount { CategoryName = g.Key ?? "Chưa phân loại", BookCount = g.Count() })
                    .ToListAsync();
                ViewBag.BooksByCategory = booksByCategory;
                
                var loansByMonth = await _context.Loans
                    .Where(l => l.LoanDate >= DateTime.Now.AddMonths(-6))
                    .GroupBy(l => new { Year = l.LoanDate.Year, Month = l.LoanDate.Month })
                    .Select(g => new MonthlyLoanCount { Month = $"{g.Key.Month}/{g.Key.Year}", LoanCount = g.Count() })
                    .OrderBy(x => x.Month)
                    .ToListAsync();
                ViewBag.LoansByMonth = loansByMonth;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading admin dashboard data.");
                return View();
            }
        }
    }
}

