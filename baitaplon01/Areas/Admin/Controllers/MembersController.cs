using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class MembersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<MembersController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;

        public MembersController(ApplicationDbContext context, ILogger<MembersController> logger, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
        }

        // GET: Admin/Members
        public async Task<IActionResult> Index(string searchString)
        {
            var members = from m in _context.Members select m;

            if (!string.IsNullOrEmpty(searchString))
            {
                members = members.Where(m => m.FullName.Contains(searchString) 
                    || m.MemberCode.Contains(searchString)
                    || m.Email.Contains(searchString)
                    || (m.PhoneNumber != null && m.PhoneNumber.Contains(searchString)));
            }

            return View(await members.OrderBy(m => m.FullName).ToListAsync());
        }

        // GET: Admin/Members/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members
                .Include(m => m.Loans)
                    .ThenInclude(l => l.Book)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (member == null)
            {
                return NotFound();
            }

            return View(member);
        }

        // GET: Admin/Members/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Admin/Members/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("MemberCode,FullName,Email,PhoneNumber,Address,DateOfBirth,Gender,Notes")] Member member)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    if (await _context.Members.AnyAsync(m => m.MemberCode == member.MemberCode))
                    {
                        ModelState.AddModelError("MemberCode", "Mã thành viên đã tồn tại.");
                        return View(member);
                    }

                    member.RegistrationDate = DateTime.Now;
                    member.CreatedAt = DateTime.Now;
                    _context.Add(member);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Member {MemberCode} created successfully.", member.MemberCode);
                    TempData["SuccessMessage"] = "Thêm thành viên thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating member {MemberCode}.", member.MemberCode);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi thêm thành viên.");
                }
            }
            return View(member);
        }

        // GET: Admin/Members/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members.FindAsync(id);
            if (member == null)
            {
                return NotFound();
            }
            return View(member);
        }

        // POST: Admin/Members/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,MemberCode,FullName,Email,PhoneNumber,Address,DateOfBirth,Gender,RegistrationDate,IsActive,Notes,CreatedAt")] Member member)
        {
            if (id != member.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    if (await _context.Members.AnyAsync(m => m.MemberCode == member.MemberCode && m.Id != id))
                    {
                        ModelState.AddModelError("MemberCode", "Mã thành viên đã tồn tại.");
                        return View(member);
                    }

                    member.UpdatedAt = DateTime.Now;
                    _context.Update(member);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Member {MemberId} updated successfully.", id);
                    TempData["SuccessMessage"] = "Cập nhật thành viên thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    if (!MemberExists(member.Id))
                    {
                        return NotFound();
                    }
                    _logger.LogError(ex, "Concurrency error updating member {MemberId}.", id);
                    ModelState.AddModelError(string.Empty, "Dữ liệu đã bị thay đổi. Vui lòng thử lại.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error updating member {MemberId}.", id);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi cập nhật thành viên.");
                }
            }
            return View(member);
        }

        // GET: Admin/Members/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members
                .Include(m => m.Loans)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (member == null)
            {
                return NotFound();
            }

            if (member.Loans.Any(l => l.Status == "Borrowed"))
            {
                TempData["ErrorMessage"] = "Không thể xóa thành viên này vì đang có sách đang mượn.";
                return RedirectToAction(nameof(Index));
            }

            return View(member);
        }

        // POST: Admin/Members/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var member = await _context.Members.FindAsync(id);
                if (member != null)
                {
                    _context.Members.Remove(member);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Member {MemberId} deleted successfully.", id);
                    TempData["SuccessMessage"] = "Xóa thành viên thành công!";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting member {MemberId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa thành viên.";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/Members/QuickCreateMember
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> QuickCreateMember([FromBody] QuickCreateMemberModel model)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(model.FullName) || string.IsNullOrWhiteSpace(model.Email))
                {
                    return Json(new { success = false, message = "Họ tên và Email là bắt buộc." });
                }

                // Kiểm tra email đã tồn tại chưa
                if (await _context.Members.AnyAsync(m => m.Email == model.Email))
                {
                    return Json(new { success = false, message = "Email này đã được sử dụng." });
                }

                // Tạo mã thành viên tự động
                var memberCount = await _context.Members.CountAsync();
                var memberCode = $"MEM{(memberCount + 1):D4}";
                while (await _context.Members.AnyAsync(m => m.MemberCode == memberCode))
                {
                    memberCount++;
                    memberCode = $"MEM{memberCount:D4}";
                }

                // Tạo ApplicationUser
                var user = new ApplicationUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    EmailConfirmed = true
                };

                // Mật khẩu mặc định: "Password123!" (thành viên có thể đổi sau)
                var password = "Password123!";
                var createUserResult = await _userManager.CreateAsync(user, password);
                
                if (!createUserResult.Succeeded)
                {
                    var errors = string.Join(", ", createUserResult.Errors.Select(e => e.Description));
                    return Json(new { success = false, message = $"Lỗi tạo tài khoản: {errors}" });
                }

                // Gán role Member
                await _userManager.AddToRoleAsync(user, "Member");

                // Tạo Member record
                var member = new Member
                {
                    MemberCode = memberCode,
                    FullName = model.FullName,
                    Email = model.Email,
                    PhoneNumber = model.PhoneNumber ?? "",
                    Address = model.Address ?? "",
                    RegistrationDate = DateTime.Now,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                };

                _context.Members.Add(member);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Quick create member {MemberCode} ({Email}) successful.", memberCode, model.Email);

                return Json(new 
                { 
                    success = true, 
                    memberId = member.Id, 
                    memberName = $"{member.FullName} ({member.MemberCode})",
                    message = $"Tạo tài khoản thành công! Mật khẩu mặc định: {password}"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in QuickCreateMember");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }

        private bool MemberExists(int id)
        {
            return _context.Members.Any(e => e.Id == id);
        }
    }

    public class QuickCreateMemberModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? Address { get; set; }
    }
}

