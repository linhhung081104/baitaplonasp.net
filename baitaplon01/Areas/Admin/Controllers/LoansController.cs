using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class LoansController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<LoansController> _logger;
        private readonly IConfiguration _configuration;

        public LoansController(ApplicationDbContext context, ILogger<LoansController> logger, IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
        }

        // GET: Admin/Loans
        public async Task<IActionResult> Index(string status, string searchString)
        {
            var loans = _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                loans = loans.Where(l => l.Status == status);
            }

            if (!string.IsNullOrEmpty(searchString))
            {
                loans = loans.Where(l => l.Member.FullName.Contains(searchString) 
                    || l.Member.MemberCode.Contains(searchString)
                    || l.Book.Title.Contains(searchString));
            }

            return View(await loans.OrderByDescending(l => l.LoanDate).ToListAsync());
        }

        // GET: Admin/Loans/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (loan == null)
            {
                return NotFound();
            }

            if (loan.Status == "Borrowed" && loan.DueDate < DateTime.Now)
            {
                loan.FineAmount = CalculateFine(loan.DueDate, DateTime.Now);
            }

            return View(loan);
        }

        // GET: Admin/Loans/Create
        public IActionResult Create()
        {
            ViewData["MemberId"] = new SelectList(_context.Members.Where(m => m.IsActive), "Id", "FullName");
            ViewData["BookId"] = new SelectList(_context.Books.Where(b => b.AvailableCopies > 0), "Id", "Title");
            return View();
        }

        // POST: Admin/Loans/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Loan loan, string paymentMethod = "OnDelivery")
        {
            // Debug: Log giá trị nhận được
            _logger.LogInformation("Create Loan - MemberId: {MemberId}, BookId: {BookId}, PaymentMethod: {PaymentMethod}", 
                loan.MemberId, loan.BookId, paymentMethod);
            
            // Xóa lỗi ModelState cho MemberId và BookId nếu giá trị hợp lệ (> 0)
            // Vì [Required] trên int không hoạt động đúng (int mặc định là 0, không phải null)
            if (loan.MemberId > 0)
            {
                ModelState.Remove("MemberId");
                ModelState.Remove("Member"); // Xóa cả navigation property nếu có lỗi
            }
            else
            {
                ModelState.AddModelError("MemberId", "Vui lòng chọn thành viên.");
            }
            
            if (loan.BookId > 0)
            {
                ModelState.Remove("BookId");
                ModelState.Remove("Book"); // Xóa cả navigation property nếu có lỗi
            }
            else
            {
                ModelState.AddModelError("BookId", "Vui lòng chọn sách.");
            }
            
            // Kiểm tra validation thủ công nếu ModelState không valid
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ModelState is invalid. Errors: {Errors}", 
                    string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                ViewData["MemberId"] = new SelectList(_context.Members.Where(m => m.IsActive), "Id", "FullName", loan.MemberId);
                ViewData["BookId"] = new SelectList(_context.Books.Where(b => b.AvailableCopies > 0), "Id", "Title", loan.BookId);
                return View(loan);
            }
            
            if (ModelState.IsValid)
            {
                try
                {
                    var book = await _context.Books.FindAsync(loan.BookId);
                    if (book == null || book.AvailableCopies <= 0)
                    {
                        ModelState.AddModelError("BookId", "Sách không có sẵn để mượn.");
                        ViewData["MemberId"] = new SelectList(_context.Members.Where(m => m.IsActive), "Id", "FullName", loan.MemberId);
                        ViewData["BookId"] = new SelectList(_context.Books.Where(b => b.AvailableCopies > 0), "Id", "Title", loan.BookId);
                        return View(loan);
                    }

                    var loanFee = _configuration.GetValue<decimal>("LoanSettings:LoanFee", 0);
                    
                    // Nếu có phí mượn, xử lý theo phương thức thanh toán
                    if (loanFee > 0)
                    {
                        if (paymentMethod == "Online")
                        {
                            // Thanh toán trực tuyến - tạo loan với status "Pending"
                            loan.Status = "Pending";
                            loan.FineAmount = 0;
                            loan.ProcessedBy = User.Identity?.Name;
                            loan.CreatedAt = DateTime.Now;
                            loan.Notes = string.IsNullOrEmpty(loan.Notes) 
                                ? $"Phương thức thanh toán: Trực tuyến qua PayOS" 
                                : $"{loan.Notes}\nPhương thức thanh toán: Trực tuyến qua PayOS";

                            _context.Add(loan);
                            await _context.SaveChangesAsync();
                            
                            _logger.LogInformation("Loan {LoanId} created with pending online payment. Fee: {Fee}", loan.Id, loanFee);
                            TempData["SuccessMessage"] = $"Phiếu mượn đã được tạo. Vui lòng thanh toán phí mượn {loanFee:N0} VNĐ để kích hoạt.";
                            return RedirectToAction("CreateLoanFee", "Payment", new { loanId = loan.Id });
                        }
                        else
                        {
                            // Thanh toán tại cửa hàng - tạo loan với status "Borrowed" và tạo payment record "Paid"
                            loan.Status = "Borrowed";
                            loan.FineAmount = 0;
                            loan.ProcessedBy = User.Identity?.Name;
                            loan.CreatedAt = DateTime.Now;
                            loan.Notes = string.IsNullOrEmpty(loan.Notes) 
                                ? $"Phương thức thanh toán: Tại cửa hàng (Đã thanh toán)" 
                                : $"{loan.Notes}\nPhương thức thanh toán: Tại cửa hàng (Đã thanh toán)";

                            book.AvailableCopies--;

                            _context.Add(loan);
                            await _context.SaveChangesAsync();

                            // Tạo payment record cho thanh toán tại cửa hàng
                            var payment = new Payment
                            {
                                ReferenceId = $"LOAN-{loan.Id}-{DateTime.Now:yyyyMMddHHmmss}",
                                PaymentType = "LoanFee",
                                LoanId = loan.Id,
                                Amount = loanFee,
                                Description = $"Phí mượn sách: {book.Title} (Thanh toán tại cửa hàng)",
                                Status = "Paid",
                                CreatedBy = User.Identity?.Name,
                                CreatedAt = DateTime.Now,
                                UpdatedAt = DateTime.Now
                            };

                            _context.Payments.Add(payment);
                            await _context.SaveChangesAsync();
                            
                            _logger.LogInformation("Loan {LoanId} created with on-site payment. Fee: {Fee}", loan.Id, loanFee);
                            TempData["SuccessMessage"] = $"Tạo phiếu mượn thành công! Đã thanh toán {loanFee:N0} VNĐ tại cửa hàng.";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                    else
                    {
                        // Không có phí, tạo loan bình thường
                        loan.Status = "Borrowed";
                        loan.FineAmount = 0;
                        loan.ProcessedBy = User.Identity?.Name;
                        loan.CreatedAt = DateTime.Now;

                        book.AvailableCopies--;

                        _context.Add(loan);
                        await _context.SaveChangesAsync();
                        _logger.LogInformation("Loan {LoanId} created successfully.", loan.Id);
                        TempData["SuccessMessage"] = "Tạo phiếu mượn thành công!";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating loan.");
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi tạo phiếu mượn.");
                }
            }
            ViewData["MemberId"] = new SelectList(_context.Members.Where(m => m.IsActive), "Id", "FullName", loan.MemberId);
            ViewData["BookId"] = new SelectList(_context.Books.Where(b => b.AvailableCopies > 0), "Id", "Title", loan.BookId);
            return View(loan);
        }

        // GET: Admin/Loans/Return/5
        public async Task<IActionResult> Return(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (loan == null)
            {
                return NotFound();
            }

            if (loan.Status == "Returned")
            {
                TempData["ErrorMessage"] = "Sách này đã được trả rồi.";
                return RedirectToAction(nameof(Index));
            }

            var returnDate = DateTime.Now;
            if (returnDate > loan.DueDate)
            {
                loan.FineAmount = CalculateFine(loan.DueDate, returnDate);
            }

            return View(loan);
        }

        // POST: Admin/Loans/Return/5
        [HttpPost, ActionName("Return")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReturnConfirmed(int id, bool skipFinePayment = false)
        {
            try
            {
                var loan = await _context.Loans
                    .Include(l => l.Book)
                    .FirstOrDefaultAsync(l => l.Id == id);

                if (loan == null)
                {
                    return NotFound();
                }

                if (loan.Status == "Returned")
                {
                    TempData["ErrorMessage"] = "Sách này đã được trả rồi.";
                    return RedirectToAction(nameof(Index));
                }

                var returnDate = DateTime.Now;
                var fineAmount = 0m;
                
                if (returnDate > loan.DueDate)
                {
                    fineAmount = CalculateFine(loan.DueDate, returnDate);
                }

                // Nếu có phạt và chưa thanh toán, yêu cầu thanh toán trước
                if (fineAmount > 0 && !skipFinePayment)
                {
                    // Kiểm tra xem đã có payment thành công chưa
                    var paidFine = await _context.Payments
                        .AnyAsync(p => p.LoanId == id && p.PaymentType == "Fine" && p.Status == "Paid");
                    
                    if (!paidFine)
                    {
                        loan.FineAmount = fineAmount;
                        await _context.SaveChangesAsync();
                        TempData["InfoMessage"] = $"Sách quá hạn. Vui lòng thanh toán tiền phạt {fineAmount:N0} VNĐ trước khi trả sách.";
                        return RedirectToAction("CreateFine", "Payment", new { loanId = id });
                    }
                }

                // Trả sách
                loan.ReturnDate = returnDate;
                loan.Status = "Returned";
                loan.ProcessedBy = User.Identity?.Name;
                loan.UpdatedAt = DateTime.Now;
                loan.FineAmount = fineAmount;

                loan.Book.AvailableCopies++;

                await _context.SaveChangesAsync();
                _logger.LogInformation("Loan {LoanId} returned successfully.", id);
                TempData["SuccessMessage"] = $"Trả sách thành công!{(fineAmount > 0 ? $" Tiền phạt: {fineAmount:N0} VNĐ" : "")}";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error returning loan {LoanId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi trả sách.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Admin/Loans/Renew/5
        public async Task<IActionResult> Renew(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (loan == null)
            {
                return NotFound();
            }

            if (loan.Status != "Borrowed")
            {
                TempData["ErrorMessage"] = "Chỉ có thể gia hạn sách đang được mượn.";
                return RedirectToAction(nameof(Index));
            }

            var maxRenewals = _configuration.GetValue<int>("LoanSettings:MaxRenewals", 3);
            if (loan.RenewalCount >= maxRenewals)
            {
                TempData["ErrorMessage"] = $"Đã đạt số lần gia hạn tối đa ({maxRenewals} lần).";
                return RedirectToAction(nameof(Index));
            }

            return View(loan);
        }

        // POST: Admin/Loans/Renew/5
        [HttpPost, ActionName("Renew")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RenewConfirmed(int id)
        {
            try
            {
                var loan = await _context.Loans.FindAsync(id);

                if (loan == null)
                {
                    return NotFound();
                }

                if (loan.Status != "Borrowed")
                {
                    TempData["ErrorMessage"] = "Chỉ có thể gia hạn sách đang được mượn.";
                    return RedirectToAction(nameof(Index));
                }

                var maxRenewals = _configuration.GetValue<int>("LoanSettings:MaxRenewals", 3);
                if (loan.RenewalCount >= maxRenewals)
                {
                    TempData["ErrorMessage"] = $"Đã đạt số lần gia hạn tối đa ({maxRenewals} lần).";
                    return RedirectToAction(nameof(Index));
                }

                var renewalDays = _configuration.GetValue<int>("LoanSettings:RenewalDays", 14);
                loan.DueDate = loan.DueDate.AddDays(renewalDays);
                loan.RenewalCount++;
                loan.UpdatedAt = DateTime.Now;
                loan.ProcessedBy = User.Identity?.Name;

                await _context.SaveChangesAsync();
                _logger.LogInformation("Loan {LoanId} renewed successfully.", id);
                TempData["SuccessMessage"] = $"Gia hạn thành công! Ngày hẹn trả mới: {loan.DueDate:dd/MM/yyyy}";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renewing loan {LoanId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi gia hạn.";
                return RedirectToAction(nameof(Index));
            }
        }

        private decimal CalculateFine(DateTime dueDate, DateTime returnDate)
        {
            if (returnDate <= dueDate)
                return 0;

            var daysOverdue = (returnDate - dueDate).Days;
            var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
            return daysOverdue * finePerDay;
        }

        // GET: Admin/Loans/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (loan == null)
            {
                return NotFound();
            }

            if (loan.Status == "Borrowed")
            {
                TempData["ErrorMessage"] = "Không thể xóa phiếu mượn đang hoạt động.";
                return RedirectToAction(nameof(Index));
            }

            return View(loan);
        }

        // POST: Admin/Loans/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var loan = await _context.Loans.FindAsync(id);
                if (loan != null)
                {
                    _context.Loans.Remove(loan);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Loan {LoanId} deleted successfully.", id);
                    TempData["SuccessMessage"] = "Xóa phiếu mượn thành công!";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting loan {LoanId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa phiếu mượn.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}

