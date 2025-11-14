using Microsoft.AspNetCore.Identity;
using baitaplon01.Models;
using Microsoft.EntityFrameworkCore;

namespace baitaplon01.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(ApplicationDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            // Database should already be migrated at this point
            // Verify Identity tables exist before proceeding
            bool identityTablesExist = false;
            try
            {
                await context.Database.ExecuteSqlRawAsync("SELECT TOP 1 1 FROM AspNetRoles");
                identityTablesExist = true;
            }
            catch
            {
                identityTablesExist = false;
            }

            if (!identityTablesExist)
            {
                // Return early if Identity tables don't exist - migration should handle this
                return;
            }

            // Create roles
            string[] roles = { "Admin", "Librarian", "Member" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // Create default admin user
            if (!context.Users.Any(u => u.UserName == "admin@library.com"))
            {
                var adminUser = new ApplicationUser
                {
                    UserName = "admin@library.com",
                    Email = "admin@library.com",
                    FullName = "Quản trị viên",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.Now
                };

                var result = await userManager.CreateAsync(adminUser, "Admin@123");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }

            // Create default librarian
            if (!context.Users.Any(u => u.UserName == "librarian@library.com"))
            {
                var librarianUser = new ApplicationUser
                {
                    UserName = "librarian@library.com",
                    Email = "librarian@library.com",
                    FullName = "Thủ thư",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.Now
                };

                var result = await userManager.CreateAsync(librarianUser, "Librarian@123");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(librarianUser, "Librarian");
                }
            }

            // Seed Categories
            if (!context.Categories.Any())
            {
                var categories = new[]
                {
                    new Category { Name = "Văn học", Description = "Tiểu thuyết, truyện ngắn, thơ" },
                    new Category { Name = "Khoa học", Description = "Sách khoa học tự nhiên và xã hội" },
                    new Category { Name = "Lịch sử", Description = "Sách về lịch sử Việt Nam và thế giới" },
                    new Category { Name = "Công nghệ", Description = "Lập trình, công nghệ thông tin" },
                    new Category { Name = "Kinh tế", Description = "Kinh tế học, quản trị kinh doanh" },
                    new Category { Name = "Giáo dục", Description = "Sách giáo khoa, tài liệu học tập" }
                };

                await context.Categories.AddRangeAsync(categories);
                await context.SaveChangesAsync();
            }

            // Seed Authors
            if (!context.Authors.Any())
            {
                var authors = new[]
                {
                    new Author { Name = "Nguyễn Du", Biography = "Đại thi hào dân tộc Việt Nam", Nationality = "Việt Nam", DateOfBirth = new DateTime(1765, 1, 3) },
                    new Author { Name = "Nam Cao", Biography = "Nhà văn hiện thực xuất sắc", Nationality = "Việt Nam", DateOfBirth = new DateTime(1915, 10, 29) },
                    new Author { Name = "Vũ Trọng Phụng", Biography = "Nhà văn trào phúng", Nationality = "Việt Nam", DateOfBirth = new DateTime(1912, 10, 20) },
                    new Author { Name = "Nguyễn Nhật Ánh", Biography = "Nhà văn viết cho tuổi mới lớn", Nationality = "Việt Nam", DateOfBirth = new DateTime(1955, 5, 7) },
                    new Author { Name = "J.K. Rowling", Biography = "Tác giả bộ truyện Harry Potter", Nationality = "Anh", DateOfBirth = new DateTime(1965, 7, 31) },
                    new Author { Name = "Ngô Tất Tố", Biography = "Nhà văn, nhà báo, nhà nghiên cứu văn hóa", Nationality = "Việt Nam", DateOfBirth = new DateTime(1894, 9, 20) },
                    new Author { Name = "Hồ Chí Minh", Biography = "Chủ tịch nước, nhà thơ, nhà văn", Nationality = "Việt Nam", DateOfBirth = new DateTime(1890, 5, 19) },
                    new Author { Name = "Tô Hoài", Biography = "Nhà văn nổi tiếng với tác phẩm Dế Mèn phiêu lưu ký", Nationality = "Việt Nam", DateOfBirth = new DateTime(1920, 9, 27) },
                    new Author { Name = "Nguyễn Huy Thiệp", Biography = "Nhà văn đương đại nổi tiếng", Nationality = "Việt Nam", DateOfBirth = new DateTime(1950, 4, 29) },
                    new Author { Name = "Paulo Coelho", Biography = "Tiểu thuyết gia người Brazil", Nationality = "Brazil", DateOfBirth = new DateTime(1947, 8, 24) },
                    new Author { Name = "Haruki Murakami", Biography = "Tiểu thuyết gia người Nhật Bản", Nationality = "Nhật Bản", DateOfBirth = new DateTime(1949, 1, 12) },
                    new Author { Name = "Stephen King", Biography = "Nhà văn kinh dị nổi tiếng", Nationality = "Mỹ", DateOfBirth = new DateTime(1947, 9, 21) },
                    new Author { Name = "Bill Gates", Biography = "Đồng sáng lập Microsoft", Nationality = "Mỹ", DateOfBirth = new DateTime(1955, 10, 28) },
                    new Author { Name = "Robert C. Martin", Biography = "Kỹ sư phần mềm, tác giả Clean Code", Nationality = "Mỹ", DateOfBirth = new DateTime(1952, 12, 5) }
                };

                await context.Authors.AddRangeAsync(authors);
                await context.SaveChangesAsync();
            }

            // Seed Books
            if (!context.Books.Any())
            {
                var categories = context.Categories.ToList();
                var authors = context.Authors.ToList();

                if (categories.Any() && authors.Any())
                {
                    var books = new[]
                    {
                        new Book
                        {
                            Title = "Truyện Kiều",
                            ISBN = "9786040000001",
                            AuthorId = authors.First(a => a.Name == "Nguyễn Du").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1820,
                            Publisher = "NXB Văn học",
                            PageCount = 3254,
                            Description = "Tác phẩm kinh điển của văn học Việt Nam",
                            TotalCopies = 10,
                            AvailableCopies = 10, // Sẽ được giảm khi seed loans
                            Location = "Kệ A1",
                            Price = 50000
                        },
                        new Book
                        {
                            Title = "Chí Phèo",
                            ISBN = "9786040000002",
                            AuthorId = authors.First(a => a.Name == "Nam Cao").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1941,
                            Publisher = "NXB Văn học",
                            PageCount = 200,
                            Description = "Truyện ngắn nổi tiếng của Nam Cao",
                            TotalCopies = 8,
                            AvailableCopies = 8, // Sẽ được giảm khi seed loans
                            Location = "Kệ A2",
                            Price = 35000
                        },
                        new Book
                        {
                            Title = "Số đỏ",
                            ISBN = "9786040000003",
                            AuthorId = authors.First(a => a.Name == "Vũ Trọng Phụng").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1936,
                            Publisher = "NXB Văn học",
                            PageCount = 280,
                            Description = "Tiểu thuyết trào phúng xuất sắc",
                            TotalCopies = 6,
                            AvailableCopies = 6, // Sẽ được giảm khi seed loans
                            Location = "Kệ A3",
                            Price = 40000
                        },
                        new Book
                        {
                            Title = "Harry Potter và Hòn đá Phù thủy",
                            ISBN = "9786040000004",
                            AuthorId = authors.First(a => a.Name == "J.K. Rowling").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1997,
                            Publisher = "NXB Trẻ",
                            PageCount = 320,
                            Description = "Cuốn đầu tiên trong bộ truyện Harry Potter",
                            TotalCopies = 15,
                            AvailableCopies = 15, // Sẽ được giảm khi seed loans
                            Location = "Kệ B1",
                            Price = 120000
                        },
                        new Book
                        {
                            Title = "Dế Mèn phiêu lưu ký",
                            ISBN = "9786040000005",
                            AuthorId = authors.First(a => a.Name == "Tô Hoài").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1941,
                            Publisher = "NXB Kim Đồng",
                            PageCount = 180,
                            Description = "Truyện thiếu nhi kinh điển",
                            TotalCopies = 12,
                            AvailableCopies = 12, // Sẽ được giảm khi seed loans
                            Location = "Kệ B2",
                            Price = 45000
                        },
                        new Book
                        {
                            Title = "Nhật ký trong tù",
                            ISBN = "9786040000006",
                            AuthorId = authors.First(a => a.Name == "Hồ Chí Minh").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1942,
                            Publisher = "NXB Văn học",
                            PageCount = 150,
                            Description = "Tập thơ nổi tiếng của Bác Hồ",
                            TotalCopies = 20,
                            AvailableCopies = 20,
                            Location = "Kệ A4",
                            Price = 30000
                        },
                        new Book
                        {
                            Title = "Nhà giả kim",
                            ISBN = "9786040000007",
                            AuthorId = authors.First(a => a.Name == "Paulo Coelho").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1988,
                            Publisher = "NXB Trẻ",
                            PageCount = 163,
                            Description = "Tiểu thuyết triết học nổi tiếng",
                            TotalCopies = 10,
                            AvailableCopies = 10,
                            Location = "Kệ B3",
                            Price = 80000
                        },
                        new Book
                        {
                            Title = "Rừng Na Uy",
                            ISBN = "9786040000008",
                            AuthorId = authors.First(a => a.Name == "Haruki Murakami").Id,
                            CategoryId = categories.First(c => c.Name == "Văn học").Id,
                            PublicationYear = 1987,
                            Publisher = "NXB Hội Nhà văn",
                            PageCount = 296,
                            Description = "Tiểu thuyết đương đại Nhật Bản",
                            TotalCopies = 8,
                            AvailableCopies = 8,
                            Location = "Kệ B4",
                            Price = 150000
                        },
                        new Book
                        {
                            Title = "Clean Code",
                            ISBN = "9786040000009",
                            AuthorId = authors.First(a => a.Name == "Robert C. Martin").Id,
                            CategoryId = categories.First(c => c.Name == "Công nghệ").Id,
                            PublicationYear = 2008,
                            Publisher = "Prentice Hall",
                            PageCount = 464,
                            Description = "Hướng dẫn viết code sạch và dễ đọc",
                            TotalCopies = 5,
                            AvailableCopies = 5,
                            Location = "Kệ C1",
                            Price = 200000
                        },
                        new Book
                        {
                            Title = "Lịch sử Việt Nam",
                            ISBN = "9786040000010",
                            AuthorId = authors.First(a => a.Name == "Ngô Tất Tố").Id,
                            CategoryId = categories.First(c => c.Name == "Lịch sử").Id,
                            PublicationYear = 1940,
                            Publisher = "NXB Giáo dục",
                            PageCount = 500,
                            Description = "Tổng quan lịch sử Việt Nam",
                            TotalCopies = 10,
                            AvailableCopies = 10,
                            Location = "Kệ D1",
                            Price = 100000
                        },
                        new Book
                        {
                            Title = "Kinh tế học đại cương",
                            ISBN = "9786040000011",
                            AuthorId = authors.First(a => a.Name == "Bill Gates").Id,
                            CategoryId = categories.First(c => c.Name == "Kinh tế").Id,
                            PublicationYear = 2015,
                            Publisher = "NXB Kinh tế",
                            PageCount = 400,
                            Description = "Giáo trình kinh tế học cơ bản",
                            TotalCopies = 8,
                            AvailableCopies = 8,
                            Location = "Kệ E1",
                            Price = 120000
                        },
                        new Book
                        {
                            Title = "Vật lý đại cương",
                            ISBN = "9786040000012",
                            AuthorId = authors.First(a => a.Name == "Stephen King").Id,
                            CategoryId = categories.First(c => c.Name == "Khoa học").Id,
                            PublicationYear = 2020,
                            Publisher = "NXB Giáo dục",
                            PageCount = 600,
                            Description = "Giáo trình vật lý đại cương",
                            TotalCopies = 6,
                            AvailableCopies = 6,
                            Location = "Kệ F1",
                            Price = 150000
                        }
                    };

                    await context.Books.AddRangeAsync(books);
                    await context.SaveChangesAsync();
                }
            }

            // Seed Members
            if (!context.Members.Any())
            {
                var members = new[]
                {
                    new Member
                    {
                        MemberCode = "MEM001",
                        FullName = "Nguyễn Văn A",
                        Email = "nguyenvana@example.com",
                        PhoneNumber = "0901234567",
                        Address = "123 Đường ABC, Quận 1, TP.HCM",
                        DateOfBirth = new DateTime(1990, 5, 15),
                        Gender = "Nam",
                        RegistrationDate = DateTime.Now.AddMonths(-6),
                        IsActive = true
                    },
                    new Member
                    {
                        MemberCode = "MEM002",
                        FullName = "Trần Thị B",
                        Email = "tranthib@example.com",
                        PhoneNumber = "0902345678",
                        Address = "456 Đường XYZ, Quận 2, TP.HCM",
                        DateOfBirth = new DateTime(1995, 8, 20),
                        Gender = "Nữ",
                        RegistrationDate = DateTime.Now.AddMonths(-3),
                        IsActive = true
                    },
                    new Member
                    {
                        MemberCode = "MEM003",
                        FullName = "Lê Văn C",
                        Email = "levanc@example.com",
                        PhoneNumber = "0903456789",
                        Address = "789 Đường DEF, Quận 3, TP.HCM",
                        DateOfBirth = new DateTime(1992, 3, 10),
                        Gender = "Nam",
                        RegistrationDate = DateTime.Now.AddMonths(-4),
                        IsActive = true
                    },
                    new Member
                    {
                        MemberCode = "MEM004",
                        FullName = "Phạm Thị D",
                        Email = "phamthid@example.com",
                        PhoneNumber = "0904567890",
                        Address = "321 Đường GHI, Quận 5, TP.HCM",
                        DateOfBirth = new DateTime(1998, 7, 25),
                        Gender = "Nữ",
                        RegistrationDate = DateTime.Now.AddMonths(-2),
                        IsActive = true
                    },
                    new Member
                    {
                        MemberCode = "MEM005",
                        FullName = "Hoàng Văn E",
                        Email = "hoangvane@example.com",
                        PhoneNumber = "0905678901",
                        Address = "654 Đường JKL, Quận 7, TP.HCM",
                        DateOfBirth = new DateTime(1988, 11, 5),
                        Gender = "Nam",
                        RegistrationDate = DateTime.Now.AddMonths(-8),
                        IsActive = true
                    }
                };

                await context.Members.AddRangeAsync(members);
                await context.SaveChangesAsync();
            }

            // Seed Sample Loans - 50 phiếu mượn
            if (!context.Loans.Any())
            {
                var members = context.Members.ToList();
                var books = context.Books.ToList();

                if (members.Any() && books.Any())
                {
                    try
                    {
                        var loans = new List<Loan>();
                        var random = new Random();
                        var finePerDay = 5000m;
                        var processedBy = "admin@library.com";

                        // Tạo 50 phiếu mượn với dữ liệu đa dạng
                        int loanCount = 0;
                        int maxAttempts = 200; // Tối đa 200 lần thử để tạo 50 phiếu
                        int attempts = 0;
                        
                        while (loanCount < 50 && attempts < maxAttempts)
                        {
                            attempts++;
                            
                            // Chọn ngẫu nhiên member và book
                            var member = members[random.Next(members.Count)];
                            var book = books[random.Next(books.Count)];

                            // Quyết định trạng thái: 30% đang mượn, 70% đã trả
                            bool isBorrowed = loanCount < 15; // 15 phiếu đang mượn
                            
                            if (isBorrowed)
                            {
                                // Đang mượn: 10 phiếu chưa quá hạn, 5 phiếu quá hạn
                                bool isOverdue = loanCount >= 10; // 5 phiếu quá hạn
                                
                                if (isOverdue)
                                {
                                    // Quá hạn: mượn từ 15-30 ngày trước, hạn trả từ 1-10 ngày trước
                                    var daysAgo = random.Next(15, 31);
                                    var overdueDays = random.Next(1, 11);
                                    var loanDate = DateTime.Now.AddDays(-daysAgo);
                                    var dueDate = DateTime.Now.AddDays(-overdueDays);
                                    
                                    if (book.AvailableCopies > 0)
                                    {
                                        loans.Add(new Loan
                                        {
                                            MemberId = member.Id,
                                            BookId = book.Id,
                                            LoanDate = loanDate,
                                            DueDate = dueDate,
                                            Status = "Borrowed",
                                            FineAmount = overdueDays * finePerDay,
                                            ProcessedBy = processedBy,
                                            CreatedAt = loanDate
                                        });
                                        book.AvailableCopies--;
                                        loanCount++;
                                    }
                                }
                                else
                                {
                                    // Chưa quá hạn: mượn từ 1-10 ngày trước, hạn trả từ 1-14 ngày sau
                                    var daysAgo = random.Next(1, 11);
                                    var daysRemaining = random.Next(1, 15);
                                    var loanDate = DateTime.Now.AddDays(-daysAgo);
                                    var dueDate = DateTime.Now.AddDays(daysRemaining);
                                    
                                    if (book.AvailableCopies > 0)
                                    {
                                        loans.Add(new Loan
                                        {
                                            MemberId = member.Id,
                                            BookId = book.Id,
                                            LoanDate = loanDate,
                                            DueDate = dueDate,
                                            Status = "Borrowed",
                                            FineAmount = 0,
                                            ProcessedBy = processedBy,
                                            CreatedAt = loanDate
                                        });
                                        book.AvailableCopies--;
                                        loanCount++;
                                    }
                                }
                            }
                            else
                            {
                                // Đã trả: 25 phiếu đúng hạn, 10 phiếu quá hạn
                                bool wasOverdue = loanCount >= 40; // 10 phiếu quá hạn
                                
                                if (wasOverdue)
                                {
                                    // Đã trả nhưng quá hạn: mượn từ 20-60 ngày trước
                                    var daysAgo = random.Next(20, 61);
                                    var overdueDays = random.Next(1, 8);
                                    var loanDate = DateTime.Now.AddDays(-daysAgo);
                                    var dueDate = DateTime.Now.AddDays(-(daysAgo - 14 + overdueDays));
                                    var returnDate = DateTime.Now.AddDays(-(daysAgo - 14));
                                    
                                    loans.Add(new Loan
                                    {
                                        MemberId = member.Id,
                                        BookId = book.Id,
                                        LoanDate = loanDate,
                                        DueDate = dueDate,
                                        ReturnDate = returnDate,
                                        Status = "Returned",
                                        FineAmount = overdueDays * finePerDay,
                                        ProcessedBy = processedBy,
                                        CreatedAt = loanDate,
                                        UpdatedAt = returnDate
                                    });
                                    loanCount++;
                                }
                                else
                                {
                                    // Đã trả đúng hạn: mượn từ 15-45 ngày trước
                                    var daysAgo = random.Next(15, 46);
                                    var loanDate = DateTime.Now.AddDays(-daysAgo);
                                    var dueDate = loanDate.AddDays(14);
                                    var returnDate = dueDate.AddDays(random.Next(-2, 3)); // Trả trong khoảng -2 đến +2 ngày so với hạn
                                    
                                    loans.Add(new Loan
                                    {
                                        MemberId = member.Id,
                                        BookId = book.Id,
                                        LoanDate = loanDate,
                                        DueDate = dueDate,
                                        ReturnDate = returnDate,
                                        Status = "Returned",
                                        FineAmount = 0,
                                        ProcessedBy = processedBy,
                                        CreatedAt = loanDate,
                                        UpdatedAt = returnDate
                                    });
                                    loanCount++;
                                }
                            }
                        }

                        if (loans.Any())
                        {
                            await context.Loans.AddRangeAsync(loans);
                            await context.SaveChangesAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log lỗi nhưng không throw để không làm gián đoạn quá trình seed
                        // Exception sẽ được log ở Program.cs
                        throw new Exception($"Lỗi khi seed loans: {ex.Message}", ex);
                    }
                }
            }
        }
    }
}

