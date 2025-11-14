using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;

namespace baitaplon01.Controllers
{
    [Authorize]
    public class MemberLoansController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<MemberLoansController> _logger;
        private readonly IConfiguration _configuration;

        public MemberLoansController(ApplicationDbContext context, ILogger<MemberLoansController> logger, IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
        }

        // GET: MemberLoans/Details/5 - Chi tiết phiếu mượn của thành viên
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thành viên.";
                return RedirectToAction(nameof(MyLoans));
            }

            var loan = await _context.Loans
                .Include(l => l.Book)
                    .ThenInclude(b => b.Author)
                .Include(l => l.Book)
                    .ThenInclude(b => b.Category)
                .Include(l => l.Member)
                .FirstOrDefaultAsync(l => l.Id == id && l.MemberId == member.Id);

            if (loan == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu mượn này hoặc bạn không có quyền xem.";
                return RedirectToAction(nameof(MyLoans));
            }

            // Tính phạt nếu quá hạn
            if (loan.Status == "Borrowed" && loan.DueDate < DateTime.Now)
            {
                var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
                var daysOverdue = (DateTime.Now - loan.DueDate).Days;
                var calculatedFine = daysOverdue * finePerDay;
                
                if (loan.FineAmount < calculatedFine)
                {
                    loan.FineAmount = calculatedFine;
                    await _context.SaveChangesAsync();
                }
            }

            // Kiểm tra xem đã thanh toán phạt chưa
            var hasPaidFine = false;
            if (loan.FineAmount > 0)
            {
                hasPaidFine = await _context.Payments
                    .AnyAsync(p => p.LoanId == loan.Id && p.PaymentType == "Fine" && p.Status == "Paid");
            }

            ViewBag.HasPaidFine = hasPaidFine;
            return View(loan);
        }

        // GET: MemberLoans - Lịch sử mượn sách của thành viên
        public async Task<IActionResult> MyLoans()
        {
            // Lấy email của user hiện tại
            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            // Tìm thành viên theo email
            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thành viên. Vui lòng liên hệ quản trị viên.";
                return RedirectToAction("Index", "Home");
            }

            // Lấy danh sách phiếu mượn của thành viên
            var loans = await _context.Loans
                .Include(l => l.Book)
                    .ThenInclude(b => b.Author)
                .Include(l => l.Book)
                    .ThenInclude(b => b.Category)
                .Where(l => l.MemberId == member.Id)
                .OrderByDescending(l => l.LoanDate)
                .ToListAsync();

            // Lấy danh sách payment đã thanh toán để kiểm tra
            var paidFineLoanIds = await _context.Payments
                .Where(p => p.PaymentType == "Fine" && p.Status == "Paid" && p.LoanId.HasValue)
                .Select(p => p.LoanId!.Value)
                .ToListAsync();

            ViewBag.Member = member;
            ViewBag.PaidFineLoanIds = paidFineLoanIds;
            return View(loans);
        }

        // GET: MemberLoans/RequestLoan/5 - Yêu cầu mượn sách
        public async Task<IActionResult> RequestLoan(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thành viên.";
                return RedirectToAction("Index", "Books");
            }

            if (!member.IsActive)
            {
                TempData["ErrorMessage"] = "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên.";
                return RedirectToAction("Index", "Books");
            }

            var book = await _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null)
            {
                return NotFound();
            }

            if (book.AvailableCopies <= 0)
            {
                TempData["ErrorMessage"] = "Sách này hiện không có sẵn để mượn.";
                return RedirectToAction("Details", "Books", new { id });
            }

            // Kiểm tra xem thành viên có đang mượn quá nhiều sách không
            var activeLoansCount = await _context.Loans
                .CountAsync(l => l.MemberId == member.Id && l.Status == "Borrowed");

            ViewBag.Book = book;
            ViewBag.Member = member;
            ViewBag.ActiveLoansCount = activeLoansCount;
            ViewBag.LoanDays = 14; // Số ngày mượn mặc định

            return View();
        }

        // POST: MemberLoans/RequestLoan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestLoan(int bookId, int loanDays, string paymentMethod = "Online")
        {
            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null || !member.IsActive)
            {
                TempData["ErrorMessage"] = "Tài khoản không hợp lệ hoặc đã bị khóa.";
                return RedirectToAction("Index", "Books");
            }

            var book = await _context.Books.FindAsync(bookId);
            if (book == null || book.AvailableCopies <= 0)
            {
                TempData["ErrorMessage"] = "Sách không có sẵn để mượn.";
                return RedirectToAction("Index", "Books");
            }

            try
            {
                var loanFee = _configuration.GetValue<decimal>("LoanSettings:LoanFee", 0);
                
                var loan = new Loan
                {
                    MemberId = member.Id,
                    BookId = bookId,
                    LoanDate = DateTime.Now,
                    DueDate = DateTime.Now.AddDays(loanDays),
                    Status = loanFee > 0 ? "Pending" : "Borrowed", // Chờ thanh toán nếu có phí
                    FineAmount = 0,
                    ProcessedBy = "System",
                    CreatedAt = DateTime.Now,
                    Notes = loanFee > 0 ? $"Phương thức thanh toán: {(paymentMethod == "Online" ? "Trực tuyến qua PayOS" : "Khi nhận sách")}" : null
                };

                // Chỉ giảm AvailableCopies nếu không có phí mượn hoặc đã thanh toán
                if (loanFee == 0)
                {
                    book.AvailableCopies--;
                }

                _context.Add(loan);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Member {MemberId} requested loan for book {BookId} with payment method: {PaymentMethod}.", 
                    member.Id, bookId, paymentMethod);
                
                if (loanFee > 0)
                {
                    if (paymentMethod == "Online")
                    {
                        // Thanh toán trực tuyến - redirect đến PayOS
                        TempData["InfoMessage"] = $"Phiếu mượn đã được tạo. Vui lòng thanh toán phí mượn {loanFee:N0} VNĐ để kích hoạt.";
                        return RedirectToAction("CreateLoanFee", "Payment", new { loanId = loan.Id });
                    }
                    else
                    {
                        // Thanh toán khi nhận sách
                        TempData["SuccessMessage"] = $"Yêu cầu mượn sách '{book.Title}' đã được tạo thành công! " +
                            $"Vui lòng đến thư viện để thanh toán phí mượn {loanFee:N0} VNĐ và nhận sách. " +
                            $"Hạn trả: {loan.DueDate:dd/MM/yyyy}";
                        return RedirectToAction(nameof(MyLoans));
                    }
                }
                else
                {
                    TempData["SuccessMessage"] = $"Yêu cầu mượn sách '{book.Title}' đã được gửi thành công! Hạn trả: {loan.DueDate:dd/MM/yyyy}";
                    return RedirectToAction(nameof(MyLoans));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating loan request for member {MemberId} and book {BookId}.", member.Id, bookId);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tạo yêu cầu mượn sách.";
                return RedirectToAction("Details", "Books", new { id = bookId });
            }
        }

        // GET: MemberLoans/RequestReturn/5 - Yêu cầu trả sách
        public async Task<IActionResult> RequestReturn(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thành viên.";
                return RedirectToAction(nameof(MyLoans));
            }

            var loan = await _context.Loans
                .Include(l => l.Book)
                    .ThenInclude(b => b.Author)
                .Include(l => l.Member)
                .FirstOrDefaultAsync(l => l.Id == id && l.MemberId == member.Id);

            if (loan == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu mượn này.";
                return RedirectToAction(nameof(MyLoans));
            }

            if (loan.Status != "Borrowed")
            {
                TempData["ErrorMessage"] = "Chỉ có thể yêu cầu trả sách đang được mượn.";
                return RedirectToAction(nameof(MyLoans));
            }

            // Tính phạt nếu quá hạn
            var returnDate = DateTime.Now;
            var fineAmount = 0m;
            var isOverdue = returnDate > loan.DueDate;
            
            if (isOverdue)
            {
                var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
                var daysOverdue = (returnDate - loan.DueDate).Days;
                fineAmount = daysOverdue * finePerDay;
                
                // Cập nhật fine amount nếu chưa có
                if (loan.FineAmount < fineAmount)
                {
                    loan.FineAmount = fineAmount;
                    await _context.SaveChangesAsync();
                }
            }

            // Kiểm tra xem đã thanh toán phạt chưa
            var hasPaidFine = false;
            if (fineAmount > 0)
            {
                hasPaidFine = await _context.Payments
                    .AnyAsync(p => p.LoanId == loan.Id && p.PaymentType == "Fine" && p.Status == "Paid");
            }

            ViewBag.FineAmount = fineAmount;
            ViewBag.IsOverdue = isOverdue;
            ViewBag.DaysOverdue = isOverdue ? (returnDate - loan.DueDate).Days : 0;
            ViewBag.HasPaidFine = hasPaidFine;

            return View(loan);
        }

        // POST: MemberLoans/RequestReturn/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestReturnConfirmed(int id)
        {
            var userEmail = User.Identity?.Name;
            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var member = await _context.Members
                .FirstOrDefaultAsync(m => m.Email == userEmail);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thành viên.";
                return RedirectToAction(nameof(MyLoans));
            }

            try
            {
                var loan = await _context.Loans
                    .Include(l => l.Book)
                    .FirstOrDefaultAsync(l => l.Id == id && l.MemberId == member.Id);

                if (loan == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy phiếu mượn này.";
                    return RedirectToAction(nameof(MyLoans));
                }

                if (loan.Status != "Borrowed")
                {
                    TempData["ErrorMessage"] = "Chỉ có thể yêu cầu trả sách đang được mượn.";
                    return RedirectToAction(nameof(MyLoans));
                }

                // Tính phạt nếu quá hạn
                var returnDate = DateTime.Now;
                var fineAmount = 0m;
                if (returnDate > loan.DueDate)
                {
                    var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
                    var daysOverdue = (returnDate - loan.DueDate).Days;
                    fineAmount = daysOverdue * finePerDay;
                    loan.FineAmount = fineAmount;
                }

                // Kiểm tra xem đã thanh toán phạt chưa (nếu có)
                if (fineAmount > 0)
                {
                    var paidFine = await _context.Payments
                        .AnyAsync(p => p.LoanId == id && p.PaymentType == "Fine" && p.Status == "Paid");
                    
                    if (!paidFine)
                    {
                        // Chưa thanh toán phạt - yêu cầu thanh toán trước
                        await _context.SaveChangesAsync();
                        TempData["InfoMessage"] = $"Sách quá hạn. Vui lòng thanh toán tiền phạt {fineAmount:N0} VNĐ trước khi trả sách.";
                        return RedirectToAction("CreateFine", "Payment", new { loanId = id });
                    }
                }

                // Cập nhật loan với yêu cầu trả sách (có thể thêm status "ReturnRequested" hoặc để admin xử lý)
                // Ở đây tôi sẽ để admin xử lý, chỉ cập nhật Notes
                loan.Notes = string.IsNullOrEmpty(loan.Notes) 
                    ? $"Yêu cầu trả sách: {returnDate:dd/MM/yyyy HH:mm}" 
                    : $"{loan.Notes}\nYêu cầu trả sách: {returnDate:dd/MM/yyyy HH:mm}";
                loan.UpdatedAt = returnDate;
                
                await _context.SaveChangesAsync();

                _logger.LogInformation("Member {MemberId} requested return for loan {LoanId}.", member.Id, id);
                TempData["SuccessMessage"] = $"Yêu cầu trả sách '{loan.Book.Title}' đã được gửi thành công! " +
                    $"{(fineAmount > 0 ? $"Tiền phạt đã được thanh toán: {fineAmount:N0} VNĐ. " : "")}" +
                    $"Vui lòng đến thư viện để hoàn tất thủ tục trả sách.";
                return RedirectToAction(nameof(MyLoans));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing return request for loan {LoanId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xử lý yêu cầu trả sách.";
                return RedirectToAction(nameof(MyLoans));
            }
        }
    }
}

