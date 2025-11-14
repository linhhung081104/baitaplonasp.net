using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;
using baitaplon01.Models.ViewModels;

namespace baitaplon01.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<AccountController> _logger;
        private readonly ApplicationDbContext _context;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ILogger<AccountController> logger,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var result = await _signInManager.PasswordSignInAsync(
                    model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    _logger.LogInformation("User {Email} logged in successfully.", model.Email);
                    return RedirectToLocal(returnUrl);
                }

                ModelState.AddModelError(string.Empty, "Đăng nhập không thành công. Vui lòng kiểm tra lại thông tin.");
                _logger.LogWarning("Failed login attempt for {Email}.", model.Email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login for {Email}.", model.Email);
                var errorMessage = "Đã xảy ra lỗi. Vui lòng thử lại sau.";
                
                // Show more details in development
                if (HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
                {
                    errorMessage += $" Chi tiết: {ex.Message}";
                }
                
                ModelState.AddModelError(string.Empty, errorMessage);
            }

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var user = new ApplicationUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    FullName = model.FullName,
                    CreatedAt = DateTime.Now
                };

                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(user, "Member");
                    
                    // Tự động tạo Member record
                    try
                    {
                        // Tạo mã thành viên tự động
                        var memberCount = await _context.Members.CountAsync();
                        var memberCode = $"MEM{(memberCount + 1):D4}";
                        
                        // Kiểm tra mã đã tồn tại chưa
                        while (await _context.Members.AnyAsync(m => m.MemberCode == memberCode))
                        {
                            memberCount++;
                            memberCode = $"MEM{memberCount:D4}";
                        }

                        var member = new Member
                        {
                            MemberCode = memberCode,
                            FullName = model.FullName,
                            Email = model.Email,
                            PhoneNumber = "", // Có thể để trống, user cập nhật sau
                            RegistrationDate = DateTime.Now,
                            IsActive = true,
                            CreatedAt = DateTime.Now
                        };

                        _context.Members.Add(member);
                        await _context.SaveChangesAsync();
                        _logger.LogInformation("Member {MemberCode} created for user {Email}.", memberCode, model.Email);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not create Member record for user {Email}. User account created but Member record missing.", model.Email);
                        // Vẫn tiếp tục đăng nhập dù không tạo được Member
                    }

                    await _signInManager.SignInAsync(user, isPersistent: false);
                    _logger.LogInformation("User {Email} registered successfully.", model.Email);
                    return RedirectToAction("Index", "Home");
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during registration for {Email}.", model.Email);
                ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi. Vui lòng thử lại sau.");
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            _logger.LogInformation("User logged out.");
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }
    }
}

