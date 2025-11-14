using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SeedDataController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<SeedDataController> _logger;

        public SeedDataController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ILogger<SeedDataController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        [HttpPost]
        public async Task<IActionResult> SeedBooks()
        {
            try
            {
                // Đảm bảo có categories và authors
                var categories = await _context.Categories.ToListAsync();
                var authors = await _context.Authors.ToListAsync();

                if (!categories.Any())
                {
                    categories = new List<Category>
                    {
                        new Category { Name = "Văn học", Description = "Tiểu thuyết, truyện ngắn, thơ" },
                        new Category { Name = "Khoa học", Description = "Sách khoa học tự nhiên và xã hội" },
                        new Category { Name = "Lịch sử", Description = "Sách về lịch sử Việt Nam và thế giới" },
                        new Category { Name = "Công nghệ", Description = "Lập trình, công nghệ thông tin" },
                        new Category { Name = "Kinh tế", Description = "Kinh tế học, quản trị kinh doanh" },
                        new Category { Name = "Giáo dục", Description = "Sách giáo khoa, tài liệu học tập" },
                        new Category { Name = "Tâm lý học", Description = "Sách về tâm lý và phát triển bản thân" },
                        new Category { Name = "Y học", Description = "Sách về y học và sức khỏe" }
                    };
                    await _context.Categories.AddRangeAsync(categories);
                    await _context.SaveChangesAsync();
                }

                if (!authors.Any())
                {
                    authors = new List<Author>
                    {
                        new Author { Name = "Nguyễn Du", Nationality = "Việt Nam", DateOfBirth = new DateTime(1765, 1, 1) },
                        new Author { Name = "Nam Cao", Nationality = "Việt Nam", DateOfBirth = new DateTime(1915, 10, 29) },
                        new Author { Name = "Vũ Trọng Phụng", Nationality = "Việt Nam", DateOfBirth = new DateTime(1912, 10, 20) },
                        new Author { Name = "Nguyễn Nhật Ánh", Nationality = "Việt Nam", DateOfBirth = new DateTime(1955, 5, 7) },
                        new Author { Name = "Paulo Coelho", Nationality = "Brazil", DateOfBirth = new DateTime(1947, 8, 24) },
                        new Author { Name = "Haruki Murakami", Nationality = "Nhật Bản", DateOfBirth = new DateTime(1949, 1, 12) },
                        new Author { Name = "J.K. Rowling", Nationality = "Anh", DateOfBirth = new DateTime(1965, 7, 31) },
                        new Author { Name = "Stephen King", Nationality = "Mỹ", DateOfBirth = new DateTime(1947, 9, 21) },
                        new Author { Name = "Dan Brown", Nationality = "Mỹ", DateOfBirth = new DateTime(1964, 6, 22) },
                        new Author { Name = "Nguyễn Ngọc Tư", Nationality = "Việt Nam", DateOfBirth = new DateTime(1976, 4, 20) },
                        new Author { Name = "Nguyễn Huy Thiệp", Nationality = "Việt Nam", DateOfBirth = new DateTime(1950, 4, 29) },
                        new Author { Name = "Bảo Ninh", Nationality = "Việt Nam", DateOfBirth = new DateTime(1952, 10, 18) },
                        new Author { Name = "Bill Gates", Nationality = "Mỹ", DateOfBirth = new DateTime(1955, 10, 28) },
                        new Author { Name = "Elon Musk", Nationality = "Mỹ", DateOfBirth = new DateTime(1971, 6, 28) },
                        new Author { Name = "Dale Carnegie", Nationality = "Mỹ", DateOfBirth = new DateTime(1888, 11, 24) }
                    };
                    await _context.Authors.AddRangeAsync(authors);
                    await _context.SaveChangesAsync();
                    authors = await _context.Authors.ToListAsync();
                }

                // Tạo 50 sách
                var random = new Random();
                var bookTitles = new[]
                {
                    "Truyện Kiều", "Chí Phèo", "Số đỏ", "Dế mèn phiêu lưu ký", "Tôi thấy hoa vàng trên cỏ xanh",
                    "Nhà giả kim", "Rừng Na Uy", "Harry Potter và Hòn đá phù thủy", "It", "Mật mã Da Vinci",
                    "Cánh đồng bất tận", "Tướng về hưu", "Nỗi buồn chiến tranh", "The Road Ahead", "Tesla, SpaceX",
                    "Đắc nhân tâm", "Quẳng gánh lo đi và vui sống", "7 thói quen của người thành đạt",
                    "Tư duy nhanh và chậm", "Sapiens: Lược sử loài người", "Homo Deus", "21 bài học cho thế kỷ 21",
                    "Clean Code", "The Pragmatic Programmer", "Design Patterns", "C# in Depth", "ASP.NET Core in Action",
                    "Lịch sử Việt Nam", "Đại Việt sử ký toàn thư", "Lịch sử thế giới", "Chiến tranh và hòa bình",
                    "Những người khốn khổ", "Bố già", "Chúa tể của những chiếc nhẫn", "Game of Thrones",
                    "Tâm lý học đám đông", "Tư duy tích cực", "Sức mạnh của thói quen", "Atomic Habits",
                    "Y học cổ truyền", "Sức khỏe và dinh dưỡng", "Yoga và thiền định", "Chạy bộ và sức khỏe",
                    "Kinh tế học vĩ mô", "Kinh tế học vi mô", "Quản trị kinh doanh", "Marketing căn bản",
                    "Giáo dục trẻ em", "Phương pháp học tập hiệu quả", "Tâm lý học giáo dục", "Sư phạm học"
                };

                var publishers = new[]
                {
                    "NXB Văn học", "NXB Trẻ", "NXB Kim Đồng", "NXB Giáo dục", "NXB Khoa học và Kỹ thuật",
                    "NXB Chính trị Quốc gia", "NXB Thế giới", "NXB Hội Nhà văn", "NXB Tổng hợp TP.HCM"
                };

                var locations = new[] { "Kệ A1", "Kệ A2", "Kệ B1", "Kệ B2", "Kệ C1", "Kệ C2", "Kệ D1", "Kệ D2" };

                var books = new List<Book>();
                var existingBooksCount = await _context.Books.CountAsync();
                var booksToCreate = 50 - existingBooksCount;

                if (booksToCreate > 0)
                {
                    for (int i = 0; i < booksToCreate; i++)
                    {
                        var titleIndex = (existingBooksCount + i) % bookTitles.Length;
                        var title = bookTitles[titleIndex];
                        if (existingBooksCount + i > 0)
                        {
                            title = $"{title} - Tập {existingBooksCount + i + 1}";
                        }

                        var book = new Book
                        {
                            Title = title,
                            ISBN = $"978604{random.Next(1000000, 9999999)}",
                            AuthorId = authors[random.Next(authors.Count)].Id,
                            CategoryId = categories[random.Next(categories.Count)].Id,
                            PublicationYear = random.Next(1950, 2024),
                            Publisher = publishers[random.Next(publishers.Length)],
                            PageCount = random.Next(100, 800),
                            Description = $"Mô tả chi tiết về cuốn sách {title}. Đây là một tác phẩm đáng đọc.",
                            TotalCopies = random.Next(5, 20),
                            AvailableCopies = 0, // Sẽ được cập nhật sau
                            Location = locations[random.Next(locations.Length)],
                            Price = random.Next(30000, 200000),
                            CreatedAt = DateTime.Now.AddDays(-random.Next(0, 365))
                        };

                        // Set AvailableCopies = TotalCopies ban đầu
                        book.AvailableCopies = book.TotalCopies;
                        books.Add(book);
                    }

                    await _context.Books.AddRangeAsync(books);
                    await _context.SaveChangesAsync();
                }

                // Tạo members nếu chưa có
                var members = await _context.Members.ToListAsync();
                if (members.Count < 10)
                {
                    var memberNames = new[]
                    {
                        "Nguyễn Văn An", "Trần Thị Bình", "Lê Văn Cường", "Phạm Thị Dung", "Hoàng Văn Em",
                        "Vũ Thị Phương", "Đặng Văn Giang", "Bùi Thị Hoa", "Đỗ Văn Hùng", "Ngô Thị Lan"
                    };

                    var newMembers = new List<Member>();
                    for (int i = members.Count; i < 10; i++)
                    {
                        var member = new Member
                        {
                            MemberCode = $"MEM{1000 + i:D4}",
                            FullName = memberNames[i % memberNames.Length],
                            Email = $"member{i + 1}@library.com",
                            PhoneNumber = $"09{random.Next(10000000, 99999999)}",
                            Address = $"Số {random.Next(1, 200)} Đường ABC, Quận XYZ, TP.HCM",
                            DateOfBirth = new DateTime(random.Next(1980, 2005), random.Next(1, 13), random.Next(1, 29)),
                            Gender = random.Next(2) == 0 ? "Nam" : "Nữ",
                            RegistrationDate = DateTime.Now.AddDays(-random.Next(0, 365)),
                            IsActive = true
                        };
                        newMembers.Add(member);
                    }

                    await _context.Members.AddRangeAsync(newMembers);
                    await _context.SaveChangesAsync();
                    members = await _context.Members.ToListAsync();
                }

                // Tạo loans để có dữ liệu thống kê
                var allBooks = await _context.Books.ToListAsync();
                var existingLoansCount = await _context.Loans.CountAsync();

                if (existingLoansCount < 30 && allBooks.Any() && members.Any())
                {
                    var newLoans = new List<Loan>();
                    var loansToCreate = 30 - existingLoansCount;

                    for (int i = 0; i < loansToCreate && i < allBooks.Count; i++)
                    {
                        var book = allBooks[random.Next(allBooks.Count)];
                        var member = members[random.Next(members.Count)];
                        var loanDate = DateTime.Now.AddDays(-random.Next(0, 180));
                        var dueDate = loanDate.AddDays(14);
                        var status = random.Next(3) switch
                        {
                            0 => "Borrowed",
                            1 => "Returned",
                            _ => "Borrowed"
                        };

                        var loan = new Loan
                        {
                            MemberId = member.Id,
                            BookId = book.Id,
                            LoanDate = loanDate,
                            DueDate = dueDate,
                            ReturnDate = status == "Returned" ? dueDate.AddDays(-random.Next(0, 5)) : null,
                            Status = status,
                            RenewalCount = random.Next(0, 3),
                            FineAmount = status == "Borrowed" && dueDate < DateTime.Now ? random.Next(10000, 50000) : 0,
                            CreatedAt = loanDate
                        };

                        newLoans.Add(loan);

                        // Giảm AvailableCopies nếu status là Borrowed
                        if (status == "Borrowed" && book.AvailableCopies > 0)
                        {
                            book.AvailableCopies--;
                        }
                    }

                    await _context.Loans.AddRangeAsync(newLoans);
                    await _context.SaveChangesAsync();
                }

                var totalBooksAfter = await _context.Books.CountAsync();
                var totalMembersAfter = await _context.Members.CountAsync();
                var totalLoansAfter = await _context.Loans.CountAsync();
                
                TempData["SuccessMessage"] = $"Đã seed thành công! Tổng số: {totalBooksAfter} sách, {totalMembersAfter} thành viên, {totalLoansAfter} phiếu mượn.";
                return RedirectToAction("Index", "AdminHome");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error seeding data");
                TempData["ErrorMessage"] = $"Lỗi khi seed dữ liệu: {ex.Message}";
                return RedirectToAction("Index", "AdminHome");
            }
        }
    }
}

