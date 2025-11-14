using System.Diagnostics;
using baitaplon01.Models;
using baitaplon01.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace baitaplon01.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var dashboardData = new DashboardViewModel();
            
            try
            {
                // Lấy thông tin member nếu đã đăng nhập
                Member? currentMember = null;
                int memberActiveLoans = 0;
                int memberOverdueLoans = 0;
                
                if (User.Identity?.IsAuthenticated == true)
                {
                    var userEmail = User.Identity.Name;
                    currentMember = await _context.Members
                        .FirstOrDefaultAsync(m => m.Email == userEmail);
                    
                    if (currentMember != null)
                    {
                        memberActiveLoans = await _context.Loans
                            .CountAsync(l => l.MemberId == currentMember.Id && l.Status == "Borrowed");
                        memberOverdueLoans = await _context.Loans
                            .CountAsync(l => l.MemberId == currentMember.Id && l.Status == "Borrowed" && l.DueDate < DateTime.Now);
                    }
                }

                // Lấy sách nổi bật (mượn nhiều nhất) - xử lý trường hợp không có loans
                List<Book> popularBooks = new();
                try
                {
                    var popularBookIds = await _context.Loans
                        .Where(l => l.Book != null)
                        .GroupBy(l => l.BookId)
                        .Select(g => new
                        {
                            BookId = g.Key,
                            LoanCount = g.Count()
                        })
                        .OrderByDescending(x => x.LoanCount)
                        .Take(6)
                        .Select(x => x.BookId)
                        .ToListAsync();

                    if (popularBookIds.Any())
                    {
                        popularBooks = await _context.Books
                            .Include(b => b.Author)
                            .Include(b => b.Category)
                            .Where(b => popularBookIds.Contains(b.Id))
                            .ToListAsync();
                    }
                    else
                    {
                        // Nếu không có loans, lấy sách mới nhất
                        popularBooks = await _context.Books
                            .Include(b => b.Author)
                            .Include(b => b.Category)
                            .OrderByDescending(b => b.CreatedAt)
                            .Take(6)
                            .ToListAsync();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error loading popular books, using latest books instead");
                    popularBooks = await _context.Books
                        .Include(b => b.Author)
                        .Include(b => b.Category)
                        .OrderByDescending(b => b.CreatedAt)
                        .Take(6)
                        .ToListAsync();
                }

                // Lấy sách mới nhất
                var latestBooks = await _context.Books
                    .Include(b => b.Author)
                    .Include(b => b.Category)
                    .OrderByDescending(b => b.CreatedAt)
                    .Take(6)
                    .ToListAsync();

                // Lấy thống kê - đảm bảo không có exception
                var totalBooks = await _context.Books.CountAsync();
                var totalAvailableBooks = await _context.Books.AnyAsync() 
                    ? await _context.Books.SumAsync(b => (int?)b.AvailableCopies) ?? 0 
                    : 0;
                var totalMembers = await _context.Members.CountAsync(m => m.IsActive);
                var activeLoans = await _context.Loans.CountAsync(l => l.Status == "Borrowed");
                var overdueLoans = await _context.Loans.CountAsync(l => l.Status == "Borrowed" && l.DueDate < DateTime.Now);
                var totalAuthors = await _context.Authors.CountAsync();
                var totalCategories = await _context.Categories.CountAsync();

                _logger.LogInformation("Dashboard Stats - Books: {TotalBooks}, Available: {AvailableBooks}, Members: {Members}, ActiveLoans: {ActiveLoans}, Overdue: {OverdueLoans}, Authors: {Authors}, Categories: {Categories}",
                    totalBooks, totalAvailableBooks, totalMembers, activeLoans, overdueLoans, totalAuthors, totalCategories);

                dashboardData = new DashboardViewModel
                {
                    TotalBooks = totalBooks,
                    TotalAvailableBooks = totalAvailableBooks,
                    TotalMembers = totalMembers,
                    ActiveLoans = activeLoans,
                    OverdueLoans = overdueLoans,
                    TotalAuthors = totalAuthors,
                    TotalCategories = totalCategories,
                    RecentLoans = await _context.Loans
                        .Include(l => l.Member)
                        .Include(l => l.Book)
                        .OrderByDescending(l => l.LoanDate)
                        .Take(5)
                        .ToListAsync(),
                    BooksByCategory = await _context.Books
                        .Include(b => b.Category)
                        .Where(b => b.Category != null)
                        .GroupBy(b => b.Category!.Name)
                        .Select(g => new CategoryBookCount
                        {
                            CategoryName = g.Key ?? "Chưa phân loại",
                            BookCount = g.Count()
                        })
                        .ToListAsync(),
                    LoansByMonth = (await _context.Loans
                        .Where(l => l.LoanDate >= DateTime.Now.AddMonths(-6))
                        .GroupBy(l => new { Year = l.LoanDate.Year, Month = l.LoanDate.Month })
                        .Select(g => new
                        {
                            Year = g.Key.Year,
                            Month = g.Key.Month,
                            LoanCount = g.Count()
                        })
                        .OrderBy(x => x.Year)
                        .ThenBy(x => x.Month)
                        .ToListAsync())
                        .Select(x => new MonthlyLoanCount
                        {
                            Month = $"{x.Month}/{x.Year}",
                            LoanCount = x.LoanCount
                        })
                        .ToList(),
                    PopularBooks = popularBooks,
                    LatestBooks = latestBooks,
                    MemberActiveLoans = memberActiveLoans,
                    MemberOverdueLoans = memberOverdueLoans
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading dashboard data. Exception: {ExceptionMessage}, StackTrace: {StackTrace}", 
                    ex.Message, ex.StackTrace);
            }

            return View(dashboardData);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }

    public class DashboardViewModel
    {
        public int TotalBooks { get; set; }
        public int TotalAvailableBooks { get; set; }
        public int TotalMembers { get; set; }
        public int ActiveLoans { get; set; }
        public int OverdueLoans { get; set; }
        public int TotalAuthors { get; set; }
        public int TotalCategories { get; set; }
        public List<Loan> RecentLoans { get; set; } = new();
        public List<CategoryBookCount> BooksByCategory { get; set; } = new();
        public List<MonthlyLoanCount> LoansByMonth { get; set; } = new();
        public List<Book> PopularBooks { get; set; } = new();
        public List<Book> LatestBooks { get; set; } = new();
        public int MemberActiveLoans { get; set; }
        public int MemberOverdueLoans { get; set; }
    }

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
}
