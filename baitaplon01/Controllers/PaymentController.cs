using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;
using baitaplon01.Services;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace baitaplon01.Controllers
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PayOSService _payOSService;
        private readonly ILogger<PaymentController> _logger;
        private readonly IConfiguration _configuration;

        public PaymentController(
            ApplicationDbContext context,
            PayOSService payOSService,
            ILogger<PaymentController> logger,
            IConfiguration configuration)
        {
            _context = context;
            _payOSService = payOSService;
            _logger = logger;
            _configuration = configuration;
        }

        // GET: Payment/CreateLoanFee/{loanId}
        [HttpGet]
        [Route("Payment/CreateLoanFee/{loanId}")]
        public async Task<IActionResult> CreateLoanFee(int loanId)
        {
            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null)
            {
                return NotFound();
            }

            // Kiểm tra quyền: chỉ member sở hữu loan hoặc admin/librarian
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Librarian");
            var member = await _context.Members.FirstOrDefaultAsync(m => m.Email == userEmail);

            if (!isAdmin && (member == null || member.Id != loan.MemberId))
            {
                return Forbid();
            }

            // Kiểm tra xem đã có payment chưa
            var existingPayment = await _context.Payments
                .FirstOrDefaultAsync(p => p.LoanId == loanId && p.PaymentType == "LoanFee" && p.Status == "Paid");

            if (existingPayment != null)
            {
                TempData["InfoMessage"] = "Phí mượn sách đã được thanh toán.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            var loanFee = _configuration.GetValue<decimal>("LoanSettings:LoanFee", 0);
            if (loanFee <= 0)
            {
                TempData["InfoMessage"] = "Hiện tại không có phí mượn sách.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            ViewBag.Loan = loan;
            ViewBag.Amount = loanFee;
            return View();
        }

        // POST: Payment/CreateLoanFee
        [HttpPost]
        [Route("Payment/CreateLoanFee")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateLoanFeePost(int loanId)
        {
            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null)
            {
                return NotFound();
            }

            // Kiểm tra quyền
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Librarian");
            var member = await _context.Members.FirstOrDefaultAsync(m => m.Email == userEmail);

            if (!isAdmin && (member == null || member.Id != loan.MemberId))
            {
                return Forbid();
            }

            var loanFee = _configuration.GetValue<decimal>("LoanSettings:LoanFee", 0);
            if (loanFee <= 0)
            {
                TempData["ErrorMessage"] = "Không có phí mượn sách.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            try
            {
                // Tạo order code duy nhất cho PayOS
                // PayOS yêu cầu orderCode là int (max: 2,147,483,647)
                // Sử dụng Unix timestamp (seconds) để đảm bảo unique và hợp lệ
                // Format: Unix timestamp (10 chữ số) - đảm bảo unique và tăng dần
                var unixTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var orderCode = (int)(unixTimestamp % 2147483647L);
                // Đảm bảo orderCode > 0 và có ít nhất 6 chữ số để tránh trùng
                if (orderCode <= 100000)
                {
                    // Nếu quá nhỏ, thêm một số ngẫu nhiên
                    var random = new Random();
                    orderCode = (int)(unixTimestamp % 1000000000L) + random.Next(100000, 999999);
                    if (orderCode <= 0) orderCode = Math.Abs((int)unixTimestamp) + 100000;
                }

                // Tạo payment record
                var payment = new Payment
                {
                    ReferenceId = $"LOAN-{loanId}-{DateTime.Now:yyyyMMddHHmmss}",
                    PaymentType = "LoanFee",
                    LoanId = loanId,
                    Amount = loanFee,
                    Description = $"Phí mượn sách: {loan.Book.Title}",
                    Status = "Pending",
                    CreatedBy = User.Identity?.Name,
                    CreatedAt = DateTime.Now
                };

                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();

                // Tạo payment link từ PayOS
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var cancelUrl = $"{baseUrl}/Payment/Cancel?paymentId={payment.Id}";
                var returnUrl = $"{baseUrl}/Payment/Success?paymentId={payment.Id}";

                var items = new List<PayOSService.Item>
                {
                    new PayOSService.Item
                    {
                        name = loan.Book.Title,
                        quantity = 1,
                        price = (long)(loanFee)
                    }
                };

                _logger.LogInformation("Creating PayOS payment link for Loan {LoanId}, OrderCode: {OrderCode}, Amount: {Amount}", 
                    loanId, orderCode, loanFee);

                var payOSResponse = await _payOSService.CreatePaymentLinkAsync(
                    orderCode,
                    (long)(loanFee),
                    payment.Description,
                    cancelUrl,
                    returnUrl,
                    items
                );

                _logger.LogInformation("PayOS Response received: Code={Code}, Desc={Desc}, HasData={HasData}", 
                    payOSResponse?.code, payOSResponse?.desc, payOSResponse?.data != null);

                if (payOSResponse?.data?.checkoutUrl != null)
                {
                    payment.PayOSCode = payOSResponse.data.paymentLinkId;
                    payment.PaymentLink = payOSResponse.data.checkoutUrl;
                    // Lưu orderCode vào PayOSResponse để có thể query lại sau
                    var responseWithOrderCode = new
                    {
                        orderCode = orderCode,
                        payOSResponse = payOSResponse
                    };
                    payment.PayOSResponse = JsonSerializer.Serialize(responseWithOrderCode);
                    payment.UpdatedAt = DateTime.Now;

                    await _context.SaveChangesAsync();

                    _logger.LogInformation("Payment link created successfully for Loan {LoanId}, Payment {PaymentId}, URL: {Url}", 
                        loanId, payment.Id, payOSResponse.data.checkoutUrl);
                    return Redirect(payOSResponse.data.checkoutUrl);
                }
                else
                {
                    payment.Status = "Failed";
                    payment.UpdatedAt = DateTime.Now;
                    payment.PayOSResponse = JsonSerializer.Serialize(payOSResponse);
                    await _context.SaveChangesAsync();

                    var errorMessage = $"Không thể tạo link thanh toán. ";
                    if (payOSResponse != null)
                    {
                        errorMessage += $"Code: {payOSResponse.code}, ";
                        errorMessage += $"Mô tả: {payOSResponse.desc ?? "Lỗi không xác định"}";
                    }
                    else
                    {
                        errorMessage += "Không nhận được phản hồi từ PayOS.";
                    }

                    _logger.LogError("Failed to create payment link. Response: {Response}", 
                        JsonSerializer.Serialize(payOSResponse));
                    TempData["ErrorMessage"] = errorMessage;
                    
                    // Redirect về trang phù hợp
                    var isAdminPost = User.IsInRole("Admin") || User.IsInRole("Librarian");
                    if (isAdminPost)
                    {
                        return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                    }
                    else
                    {
                        return RedirectToAction("MyLoans", "MemberLoans");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating payment for loan {LoanId}. Exception: {Exception}", loanId, ex.ToString());
                
                // Cập nhật payment status nếu đã tạo
                try
                {
                    var existingPayment = await _context.Payments
                        .FirstOrDefaultAsync(p => p.LoanId == loanId && p.PaymentType == "LoanFee" && p.Status == "Pending");
                    if (existingPayment != null)
                    {
                        existingPayment.Status = "Failed";
                        existingPayment.UpdatedAt = DateTime.Now;
                        existingPayment.PayOSResponse = $"Error: {ex.Message}";
                        await _context.SaveChangesAsync();
                    }
                }
                catch { }

                var errorMsg = "Đã xảy ra lỗi khi tạo thanh toán.";
                if (ex.Message.Contains("PayOS"))
                {
                    errorMsg += $" {ex.Message}";
                }
                else
                {
                    errorMsg += " Vui lòng kiểm tra logs để biết chi tiết.";
                }

                TempData["ErrorMessage"] = errorMsg;
                
                // Redirect về trang phù hợp
                var isAdminPost = User.IsInRole("Admin") || User.IsInRole("Librarian");
                if (isAdminPost)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }
        }

        // GET: Payment/CreateFine/{loanId}
        [HttpGet]
        [Route("Payment/CreateFine/{loanId}")]
        public async Task<IActionResult> CreateFine(int loanId)
        {
            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null)
            {
                return NotFound();
            }

            // Kiểm tra quyền: chỉ member sở hữu loan hoặc admin/librarian
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Librarian");
            var member = await _context.Members.FirstOrDefaultAsync(m => m.Email == userEmail);

            if (!isAdmin && (member == null || member.Id != loan.MemberId))
            {
                return Forbid();
            }

            // Tính phạt nếu chưa có
            if (loan.Status == "Borrowed" && loan.DueDate < DateTime.Now && loan.FineAmount == 0)
            {
                var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
                var daysOverdue = (DateTime.Now - loan.DueDate).Days;
                loan.FineAmount = daysOverdue * finePerDay;
            }

            if (loan.FineAmount <= 0)
            {
                TempData["InfoMessage"] = "Không có tiền phạt.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            // Kiểm tra xem đã có payment chưa
            var existingPayment = await _context.Payments
                .FirstOrDefaultAsync(p => p.LoanId == loanId && p.PaymentType == "Fine" && p.Status == "Paid");

            if (existingPayment != null)
            {
                TempData["InfoMessage"] = "Tiền phạt đã được thanh toán.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            ViewBag.Loan = loan;
            ViewBag.Amount = loan.FineAmount;
            return View();
        }

        // POST: Payment/CreateFine
        [HttpPost]
        [Route("Payment/CreateFine")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFinePost(int loanId)
        {
            var loan = await _context.Loans
                .Include(l => l.Member)
                .Include(l => l.Book)
                .FirstOrDefaultAsync(l => l.Id == loanId);

            if (loan == null)
            {
                return NotFound();
            }

            // Kiểm tra quyền
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin") || User.IsInRole("Librarian");
            var member = await _context.Members.FirstOrDefaultAsync(m => m.Email == userEmail);

            if (!isAdmin && (member == null || member.Id != loan.MemberId))
            {
                return Forbid();
            }

            // Tính phạt nếu chưa có
            if (loan.Status == "Borrowed" && loan.DueDate < DateTime.Now && loan.FineAmount == 0)
            {
                var finePerDay = _configuration.GetValue<decimal>("LoanSettings:FinePerDay", 5000);
                var daysOverdue = (DateTime.Now - loan.DueDate).Days;
                loan.FineAmount = daysOverdue * finePerDay;
            }

            if (loan.FineAmount <= 0)
            {
                TempData["ErrorMessage"] = "Không có tiền phạt.";
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            try
            {
                // Tạo order code duy nhất cho PayOS
                // PayOS yêu cầu orderCode là int (max: 2,147,483,647)
                // Sử dụng Unix timestamp (seconds) để đảm bảo unique và hợp lệ
                // Format: Unix timestamp (10 chữ số) - đảm bảo unique và tăng dần
                var unixTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var orderCode = (int)(unixTimestamp % 2147483647L);
                // Đảm bảo orderCode > 0 và có ít nhất 6 chữ số để tránh trùng
                if (orderCode <= 100000)
                {
                    // Nếu quá nhỏ, thêm một số ngẫu nhiên
                    var random = new Random();
                    orderCode = (int)(unixTimestamp % 1000000000L) + random.Next(100000, 999999);
                    if (orderCode <= 0) orderCode = Math.Abs((int)unixTimestamp) + 100000;
                }

                // Tạo payment record
                var payment = new Payment
                {
                    ReferenceId = $"FINE-{loanId}-{DateTime.Now:yyyyMMddHHmmss}",
                    PaymentType = "Fine",
                    LoanId = loanId,
                    Amount = loan.FineAmount,
                    Description = $"Tiền phạt trả sách quá hạn: {loan.Book.Title}",
                    Status = "Pending",
                    CreatedBy = User.Identity?.Name,
                    CreatedAt = DateTime.Now
                };

                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();

                // Tạo payment link từ PayOS
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var cancelUrl = $"{baseUrl}/Payment/Cancel?paymentId={payment.Id}";
                var returnUrl = $"{baseUrl}/Payment/Success?paymentId={payment.Id}";

                var items = new List<PayOSService.Item>
                {
                    new PayOSService.Item
                    {
                        name = $"Tiền phạt: {loan.Book.Title}",
                        quantity = 1,
                        price = (long)(loan.FineAmount)
                    }
                };

                _logger.LogInformation("Creating PayOS payment link for Fine Loan {LoanId}, OrderCode: {OrderCode}, Amount: {Amount}", 
                    loanId, orderCode, loan.FineAmount);

                var payOSResponse = await _payOSService.CreatePaymentLinkAsync(
                    orderCode,
                    (long)(loan.FineAmount),
                    payment.Description,
                    cancelUrl,
                    returnUrl,
                    items
                );

                _logger.LogInformation("PayOS Response received: Code={Code}, Desc={Desc}, HasData={HasData}", 
                    payOSResponse?.code, payOSResponse?.desc, payOSResponse?.data != null);

                if (payOSResponse?.data?.checkoutUrl != null)
                {
                    payment.PayOSCode = payOSResponse.data.paymentLinkId;
                    payment.PaymentLink = payOSResponse.data.checkoutUrl;
                    // Lưu orderCode vào PayOSResponse để có thể query lại sau
                    var responseWithOrderCode = new
                    {
                        orderCode = orderCode,
                        payOSResponse = payOSResponse
                    };
                    payment.PayOSResponse = JsonSerializer.Serialize(responseWithOrderCode);
                    payment.UpdatedAt = DateTime.Now;

                    await _context.SaveChangesAsync();

                    _logger.LogInformation("Payment link created successfully for Fine Loan {LoanId}, Payment {PaymentId}, URL: {Url}", 
                        loanId, payment.Id, payOSResponse.data.checkoutUrl);
                    return Redirect(payOSResponse.data.checkoutUrl);
                }
                else
                {
                    payment.Status = "Failed";
                    payment.UpdatedAt = DateTime.Now;
                    payment.PayOSResponse = JsonSerializer.Serialize(payOSResponse);
                    await _context.SaveChangesAsync();

                    var errorMessage = $"Không thể tạo link thanh toán. ";
                    if (payOSResponse != null)
                    {
                        errorMessage += $"Code: {payOSResponse.code}, ";
                        errorMessage += $"Mô tả: {payOSResponse.desc ?? "Lỗi không xác định"}";
                    }
                    else
                    {
                        errorMessage += "Không nhận được phản hồi từ PayOS.";
                    }

                    _logger.LogError("Failed to create fine payment link. Response: {Response}", 
                        JsonSerializer.Serialize(payOSResponse));
                    TempData["ErrorMessage"] = errorMessage;
                    
                    // Redirect về trang phù hợp
                    if (isAdmin)
                    {
                        return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                    }
                    else
                    {
                        return RedirectToAction("MyLoans", "MemberLoans");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating fine payment for loan {LoanId}. Exception: {Exception}", loanId, ex.ToString());
                
                // Cập nhật payment status nếu đã tạo
                try
                {
                    var existingPayment = await _context.Payments
                        .FirstOrDefaultAsync(p => p.LoanId == loanId && p.PaymentType == "Fine" && p.Status == "Pending");
                    if (existingPayment != null)
                    {
                        existingPayment.Status = "Failed";
                        existingPayment.UpdatedAt = DateTime.Now;
                        existingPayment.PayOSResponse = $"Error: {ex.Message}";
                        await _context.SaveChangesAsync();
                    }
                }
                catch { }

                var errorMsg = "Đã xảy ra lỗi khi tạo thanh toán.";
                if (ex.Message.Contains("PayOS"))
                {
                    errorMsg += $" {ex.Message}";
                }
                else
                {
                    errorMsg += " Vui lòng kiểm tra logs để biết chi tiết.";
                }

                TempData["ErrorMessage"] = errorMsg;
                
                // Redirect về trang phù hợp
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = loanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }
        }

        // GET: Payment/Success
        [HttpGet]
        public async Task<IActionResult> Success(int paymentId, string? code = null, string? status = null, int? orderCode = null, string? cancel = null, string? id = null)
        {
            // Log tất cả query parameters để debug
            _logger.LogInformation("Payment Success page accessed - All Query Params: {QueryString}", Request.QueryString);
            _logger.LogInformation("Payment Success - PaymentId: {PaymentId}, Code: {Code}, Status: {Status}, OrderCode: {OrderCode}, Cancel: {Cancel}, Id: {Id}", 
                paymentId, code, status, orderCode, cancel, id);

            // Theo logic PHP: PayOS trả về status=PAID và orderCode trong URL
            // PayOS cũng trả về id (paymentLinkId) - có thể dùng để tìm payment nhanh hơn
            Payment? payment = null;
            
            // Ưu tiên 1: Tìm theo id (paymentLinkId) nếu có - nhanh nhất
            if (!string.IsNullOrEmpty(id))
            {
                _logger.LogInformation("Searching for payment by PayOSCode (id): {Id}", id);
                payment = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .FirstOrDefaultAsync(p => p.PayOSCode == id);
                
                if (payment != null)
                {
                    _logger.LogInformation("Found payment {PaymentId} by PayOSCode {Id}", payment.Id, id);
                }
            }
            
            // Ưu tiên 2: Tìm theo orderCode nếu chưa tìm thấy
            if (payment == null && orderCode.HasValue && orderCode.Value > 0)
            {
                // Tìm payment theo orderCode (parse từ PayOSResponse)
                _logger.LogInformation("Searching for payment by orderCode: {OrderCode}", orderCode.Value);
                
                var allPayments = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .Where(p => p.PayOSResponse != null)
                    .ToListAsync();
                
                foreach (var p in allPayments)
                {
                    try
                    {
                        if (string.IsNullOrEmpty(p.PayOSResponse)) continue;
                        
                        var responseJson = JsonSerializer.Deserialize<JsonElement>(p.PayOSResponse);
                        int? storedOrderCode = null;
                        
                        if (responseJson.TryGetProperty("orderCode", out var orderCodeElement))
                        {
                            storedOrderCode = orderCodeElement.GetInt32();
                        }
                        else if (responseJson.TryGetProperty("payOSResponse", out var payOSResponseElement))
                        {
                            if (payOSResponseElement.TryGetProperty("data", out var dataElement))
                            {
                                if (dataElement.TryGetProperty("orderCode", out var dataOrderCode))
                                {
                                    storedOrderCode = dataOrderCode.GetInt32();
                                }
                            }
                        }
                        
                        if (storedOrderCode == orderCode.Value)
                        {
                            payment = p;
                            _logger.LogInformation("Found payment {PaymentId} by orderCode {OrderCode}", p.Id, orderCode.Value);
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error parsing PayOSResponse for payment {PaymentId}", p.Id);
                    }
                }
            }
            
            // Ưu tiên 3: Dùng paymentId nếu không tìm thấy
            if (payment == null)
            {
                _logger.LogInformation("Searching for payment by paymentId: {PaymentId}", paymentId);
                payment = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .FirstOrDefaultAsync(p => p.Id == paymentId);
                
                if (payment != null)
                {
                    _logger.LogInformation("Found payment {PaymentId} by paymentId", payment.Id);
                }
            }

            if (payment == null)
            {
                _logger.LogWarning("Payment not found - PaymentId: {PaymentId}, OrderCode: {OrderCode}", paymentId, orderCode);
                return NotFound();
            }

            _logger.LogInformation("Payment {PaymentId} current status: {Status}, PaymentType: {PaymentType}, LoanStatus: {LoanStatus}", 
                payment.Id, payment.Status, payment.PaymentType, payment.Loan?.Status);

            // Kiểm tra URL parameters từ PayOS (theo logic PHP)
            bool isPaymentSuccess = false;
            bool isCancelled = !string.IsNullOrEmpty(cancel) && cancel.ToLower() == "true";
            
            // Theo PHP: kiểm tra status === 'PAID'
            if (!string.IsNullOrEmpty(status) && status.ToUpper() == "PAID")
            {
                isPaymentSuccess = true;
                _logger.LogInformation("Payment {PaymentId} success indicated by URL parameter status=PAID", payment.Id);
            }
            // Hoặc code === '00'
            else if (!string.IsNullOrEmpty(code) && code == "00")
            {
                isPaymentSuccess = true;
                _logger.LogInformation("Payment {PaymentId} success indicated by URL parameter code=00", payment.Id);
            }

            // Nếu có dấu hiệu thanh toán thành công từ PayOS, cập nhật ngay (theo logic PHP)
            if (isPaymentSuccess && !isCancelled)
            {
                // Kiểm tra idempotent: chỉ cập nhật nếu chưa thanh toán
                if (payment.Status != "Paid")
                {
                    _logger.LogInformation("Updating payment {PaymentId} status to Paid (status=PAID or code=00 detected)", payment.Id);
                    
                    // Transaction để đảm bảo atomicity (theo PHP)
                    using var transaction = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        payment.Status = "Paid";
                        payment.UpdatedAt = DateTime.Now;

                        // Xử lý theo loại thanh toán
                        if (payment.PaymentType == "LoanFee" && payment.Loan != null)
                        {
                            // Kích hoạt loan sau khi thanh toán phí mượn thành công (theo PHP: UPDATE bookings SET payment_status = 'PAID')
                            if (payment.Loan.Status == "Pending")
                            {
                                _logger.LogInformation("Activating loan {LoanId} after payment {PaymentId} success", payment.Loan.Id, payment.Id);
                                payment.Loan.Status = "Borrowed";
                                payment.Loan.UpdatedAt = DateTime.Now;
                                
                                // Giảm số lượng sách có sẵn
                                var book = await _context.Books.FindAsync(payment.Loan.BookId);
                                if (book != null)
                                {
                                    if (book.AvailableCopies > 0)
                                    {
                                        book.AvailableCopies--;
                                        _logger.LogInformation("Decreased available copies for book {BookId}. New count: {Count}", book.Id, book.AvailableCopies);
                                    }
                                    else
                                    {
                                        _logger.LogWarning("Book {BookId} has no available copies to decrease", book.Id);
                                    }
                                }
                                
                                _logger.LogInformation("Loan {LoanId} activated after payment {PaymentId} success", payment.Loan.Id, payment.Id);
                            }
                            else
                            {
                                _logger.LogInformation("Loan {LoanId} status is already {Status}, no need to update", payment.Loan.Id, payment.Loan.Status);
                            }
                        }
                        else if (payment.PaymentType == "Fine" && payment.Loan != null)
                        {
                            // Cập nhật fine amount nếu cần
                            if (payment.Loan.FineAmount < payment.Amount)
                            {
                                payment.Loan.FineAmount = payment.Amount;
                            }
                            _logger.LogInformation("Fine payment {PaymentId} confirmed for Loan {LoanId}", payment.Id, payment.Loan.Id);
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        _logger.LogInformation("Payment {PaymentId} status updated to Paid and saved (transaction committed)", payment.Id);
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        _logger.LogError(ex, "Error updating payment {PaymentId} - transaction rolled back. Exception: {Exception}", payment.Id, ex.ToString());
                        // Không throw để user vẫn có thể xem trang, nhưng log lỗi
                    }
                }
                else
                {
                    _logger.LogInformation("Payment {PaymentId} already marked as Paid, skipping update", payment.Id);
                }
            }
            else if (isCancelled)
            {
                _logger.LogInformation("Payment {PaymentId} was cancelled by user (cancel=true)", payment.Id);
            }
            else
            {
                _logger.LogWarning("Payment {PaymentId} - No success indicators found. Status: {Status}, Code: {Code}, Cancel: {Cancel}", 
                    payment.Id, status, code, cancel);
            }
            
            // Đảm bảo loan status được cập nhật nếu payment đã Paid (kể cả khi đã Paid từ trước)
            if (payment.Status == "Paid" && payment.PaymentType == "LoanFee" && payment.Loan != null && payment.Loan.Status == "Pending")
            {
                _logger.LogInformation("Payment {PaymentId} is Paid but loan {LoanId} is still Pending. Activating loan...", payment.Id, payment.Loan.Id);
                payment.Loan.Status = "Borrowed";
                payment.Loan.UpdatedAt = DateTime.Now;
                
                var book = await _context.Books.FindAsync(payment.Loan.BookId);
                if (book != null && book.AvailableCopies > 0)
                {
                    book.AvailableCopies--;
                }
                
                await _context.SaveChangesAsync();
                _logger.LogInformation("Loan {LoanId} activated after payment {PaymentId} was already Paid", payment.Loan.Id, payment.Id);
            }

            // Reload payment để có dữ liệu mới nhất (dùng payment.Id thay vì paymentId để đảm bảo đúng)
            payment = await _context.Payments
                .Include(p => p.Loan)
                    .ThenInclude(l => l.Book)
                .FirstOrDefaultAsync(p => p.Id == payment.Id);

            _logger.LogInformation("Final payment {PaymentId} status: {Status}, LoanStatus: {LoanStatus}", 
                payment.Id, payment?.Status, payment?.Loan?.Status);

            // Đảm bảo loan status được cập nhật nếu payment đã Paid
            if (payment != null && payment.Status == "Paid" && payment.PaymentType == "LoanFee" && payment.Loan != null && payment.Loan.Status == "Pending")
            {
                _logger.LogInformation("Final check: Payment {PaymentId} is Paid but loan {LoanId} is still Pending. Updating...", payment.Id, payment.Loan.Id);
                payment.Loan.Status = "Borrowed";
                payment.Loan.UpdatedAt = DateTime.Now;
                
                var book = await _context.Books.FindAsync(payment.Loan.BookId);
                if (book != null && book.AvailableCopies > 0)
                {
                    book.AvailableCopies--;
                }
                
                await _context.SaveChangesAsync();
                _logger.LogInformation("Loan {LoanId} status updated to Borrowed in final check", payment.Loan.Id);
                
                // Reload lại lần nữa
                payment = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .FirstOrDefaultAsync(p => p.Id == payment.Id);
            }

            ViewBag.Payment = payment;
            return View();
        }

        // GET: Payment/Cancel
        [HttpGet]
        public async Task<IActionResult> Cancel(int paymentId)
        {
            var payment = await _context.Payments
                .Include(p => p.Loan)
                .FirstOrDefaultAsync(p => p.Id == paymentId);

            if (payment != null && payment.Status == "Pending")
            {
                payment.Status = "Cancelled";
                payment.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            if (payment?.LoanId != null)
            {
                // Kiểm tra quyền để redirect về trang phù hợp
                var userEmail = User.Identity?.Name;
                var isAdmin = User.IsInRole("Admin") || User.IsInRole("Librarian");
                
                if (isAdmin)
                {
                    return RedirectToAction("Details", "Loans", new { area = "Admin", id = payment.LoanId });
                }
                else
                {
                    return RedirectToAction("MyLoans", "MemberLoans");
                }
            }

            return RedirectToAction("Index", "Home");
        }

        // POST: Payment/Webhook
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Webhook()
        {
            try
            {
                using var reader = new StreamReader(Request.Body, Encoding.UTF8);
                var webhookData = await reader.ReadToEndAsync();

                _logger.LogInformation("PayOS Webhook received: {Data}", webhookData);

                // Lấy signature từ header
                var signature = Request.Headers["x-payos-signature"].FirstOrDefault();
                if (string.IsNullOrEmpty(signature))
                {
                    _logger.LogWarning("Webhook signature missing");
                    return BadRequest("Signature missing");
                }

                // Verify signature
                if (!_payOSService.VerifyWebhookSignature(webhookData, signature))
                {
                    _logger.LogWarning("Webhook signature verification failed");
                    return BadRequest("Invalid signature");
                }

                // Parse webhook data
                var webhook = JsonSerializer.Deserialize<PayOSService.WebhookData>(webhookData, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (webhook?.data == null)
                {
                    return BadRequest("Invalid webhook data");
                }

                // Tìm payment theo orderCode (cần lưu orderCode vào Payment model)
                // Tạm thời tìm theo PayOSCode hoặc ReferenceId
                var payment = await _context.Payments
                    .Include(p => p.Loan)
                        .ThenInclude(l => l.Book)
                    .FirstOrDefaultAsync(p => p.PayOSCode == webhook.data.paymentLinkId);

                if (payment == null)
                {
                    _logger.LogWarning("Payment not found for PayOS code: {Code}", webhook.data.paymentLinkId);
                    return Ok(); // Trả về OK để PayOS không gửi lại
                }

                // Cập nhật trạng thái payment
                if (webhook.code == "00" && webhook.data.code == "PAYMENT_SUCCESS")
                {
                    payment.Status = "Paid";
                    payment.PayOSResponse = webhookData;
                    payment.UpdatedAt = DateTime.Now;

                    // Xử lý theo loại thanh toán
                    if (payment.PaymentType == "LoanFee" && payment.Loan != null)
                    {
                        // Kích hoạt loan sau khi thanh toán phí mượn thành công
                        if (payment.Loan.Status == "Pending")
                        {
                            payment.Loan.Status = "Borrowed";
                            payment.Loan.UpdatedAt = DateTime.Now;
                            
                            // Giảm số lượng sách có sẵn
                            var book = await _context.Books.FindAsync(payment.Loan.BookId);
                            if (book != null && book.AvailableCopies > 0)
                            {
                                book.AvailableCopies--;
                            }
                            
                            _logger.LogInformation("Loan {LoanId} activated after payment {PaymentId}", payment.Loan.Id, payment.Id);
                        }
                    }
                    else if (payment.PaymentType == "Fine" && payment.Loan != null)
                    {
                        // Cập nhật fine amount nếu cần
                        if (payment.Loan.FineAmount < payment.Amount)
                        {
                            payment.Loan.FineAmount = payment.Amount;
                        }
                        _logger.LogInformation("Fine payment {PaymentId} processed for Loan {LoanId}", payment.Id, payment.Loan.Id);
                    }

                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Payment {PaymentId} marked as Paid via webhook", payment.Id);
                }
                else
                {
                    payment.Status = "Failed";
                    payment.PayOSResponse = webhookData;
                    payment.UpdatedAt = DateTime.Now;
                    await _context.SaveChangesAsync();
                }

                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing PayOS webhook");
                return StatusCode(500, "Internal server error");
            }
        }
    }
}

