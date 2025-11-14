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
    public class AuthorsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AuthorsController> _logger;

        public AuthorsController(ApplicationDbContext context, ILogger<AuthorsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Admin/Authors
        public async Task<IActionResult> Index(string searchString)
        {
            var authors = from a in _context.Authors select a;

            if (!string.IsNullOrEmpty(searchString))
            {
                authors = authors.Where(a => a.Name.Contains(searchString) 
                    || (a.Nationality != null && a.Nationality.Contains(searchString)));
            }

            return View(await authors.OrderBy(a => a.Name).ToListAsync());
        }

        // GET: Admin/Authors/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var author = await _context.Authors
                .Include(a => a.Books)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (author == null)
            {
                return NotFound();
            }

            return View(author);
        }

        // GET: Admin/Authors/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Admin/Authors/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Biography,DateOfBirth,Nationality")] Author author)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    author.CreatedAt = DateTime.Now;
                    _context.Add(author);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Author {AuthorName} created successfully.", author.Name);
                    TempData["SuccessMessage"] = "Thêm tác giả thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating author {AuthorName}.", author.Name);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi thêm tác giả.");
                }
            }
            return View(author);
        }

        // GET: Admin/Authors/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var author = await _context.Authors.FindAsync(id);
            if (author == null)
            {
                return NotFound();
            }
            return View(author);
        }

        // POST: Admin/Authors/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Biography,DateOfBirth,Nationality,CreatedAt")] Author author)
        {
            if (id != author.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    author.UpdatedAt = DateTime.Now;
                    _context.Update(author);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Author {AuthorId} updated successfully.", id);
                    TempData["SuccessMessage"] = "Cập nhật tác giả thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    if (!AuthorExists(author.Id))
                    {
                        return NotFound();
                    }
                    _logger.LogError(ex, "Concurrency error updating author {AuthorId}.", id);
                    ModelState.AddModelError(string.Empty, "Dữ liệu đã bị thay đổi. Vui lòng thử lại.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error updating author {AuthorId}.", id);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi cập nhật tác giả.");
                }
            }
            return View(author);
        }

        // GET: Admin/Authors/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var author = await _context.Authors
                .Include(a => a.Books)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (author == null)
            {
                return NotFound();
            }

            if (author.Books.Any())
            {
                TempData["ErrorMessage"] = "Không thể xóa tác giả này vì đang có sách liên quan.";
                return RedirectToAction(nameof(Index));
            }

            return View(author);
        }

        // POST: Admin/Authors/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var author = await _context.Authors.FindAsync(id);
                if (author != null)
                {
                    _context.Authors.Remove(author);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Author {AuthorId} deleted successfully.", id);
                    TempData["SuccessMessage"] = "Xóa tác giả thành công!";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting author {AuthorId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa tác giả.";
            }

            return RedirectToAction(nameof(Index));
        }

        private bool AuthorExists(int id)
        {
            return _context.Authors.Any(e => e.Id == id);
        }
    }
}

