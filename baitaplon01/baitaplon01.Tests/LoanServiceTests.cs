using Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using baitaplon01.Data;
using baitaplon01.Models;
using baitaplon01.Controllers;

namespace baitaplon01.Tests
{
    public class LoanServiceTests
    {
        private ApplicationDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        private IConfiguration GetTestConfiguration()
        {
            var config = new Dictionary<string, string?>
            {
                { "LoanSettings:LoanDays", "14" },
                { "LoanSettings:RenewalDays", "14" },
                { "LoanSettings:MaxRenewals", "3" },
                { "LoanSettings:FinePerDay", "5000" }
            };

            return new ConfigurationBuilder()
                .AddInMemoryCollection(config)
                .Build();
        }

        [Fact]
        public async Task CreateLoan_ShouldDecreaseAvailableCopies()
        {
            // Arrange
            using var context = GetInMemoryDbContext();
            var logger = LoggerFactory.Create(builder => builder.AddConsole()).CreateLogger<LoansController>();
            var config = GetTestConfiguration();

            var author = new Author { Name = "Test Author" };
            var category = new Category { Name = "Test Category" };
            var member = new Member 
            { 
                MemberCode = "MEM001", 
                FullName = "Test Member", 
                Email = "test@test.com",
                PhoneNumber = "0123456789"
            };
            var book = new Book 
            { 
                Title = "Test Book", 
                AuthorId = 1, 
                CategoryId = 1,
                TotalCopies = 5,
                AvailableCopies = 5
            };

            context.Authors.Add(author);
            context.Categories.Add(category);
            context.Members.Add(member);
            context.Books.Add(book);
            await context.SaveChangesAsync();

            book.AuthorId = author.Id;
            book.CategoryId = category.Id;
            await context.SaveChangesAsync();

            var controller = new LoansController(context, logger, config);

            // Act
            var loan = new Loan
            {
                MemberId = member.Id,
                BookId = book.Id,
                LoanDate = DateTime.Now,
                DueDate = DateTime.Now.AddDays(14),
                Status = "Borrowed"
            };

            var result = await controller.Create(loan);

            // Assert
            var updatedBook = await context.Books.FindAsync(book.Id);
            Assert.Equal(4, updatedBook?.AvailableCopies);
        }

        [Fact]
        public async Task ReturnLoan_ShouldIncreaseAvailableCopies()
        {
            // Arrange
            using var context = GetInMemoryDbContext();
            var logger = LoggerFactory.Create(builder => builder.AddConsole()).CreateLogger<LoansController>();
            var config = GetTestConfiguration();

            var author = new Author { Name = "Test Author" };
            var category = new Category { Name = "Test Category" };
            var member = new Member 
            { 
                MemberCode = "MEM001", 
                FullName = "Test Member", 
                Email = "test@test.com",
                PhoneNumber = "0123456789"
            };
            var book = new Book 
            { 
                Title = "Test Book", 
                AuthorId = 1, 
                CategoryId = 1,
                TotalCopies = 5,
                AvailableCopies = 4
            };

            context.Authors.Add(author);
            context.Categories.Add(category);
            context.Members.Add(member);
            context.Books.Add(book);
            await context.SaveChangesAsync();

            book.AuthorId = author.Id;
            book.CategoryId = category.Id;
            await context.SaveChangesAsync();

            var loan = new Loan
            {
                MemberId = member.Id,
                BookId = book.Id,
                LoanDate = DateTime.Now.AddDays(-10),
                DueDate = DateTime.Now.AddDays(4),
                Status = "Borrowed"
            };

            context.Loans.Add(loan);
            await context.SaveChangesAsync();

            var controller = new LoansController(context, logger, config);

            // Act
            await controller.ReturnConfirmed(loan.Id);

            // Assert
            var updatedBook = await context.Books.FindAsync(book.Id);
            var updatedLoan = await context.Loans.FindAsync(loan.Id);
            Assert.Equal(5, updatedBook?.AvailableCopies);
            Assert.Equal("Returned", updatedLoan?.Status);
        }

        [Fact]
        public async Task CalculateFine_ShouldReturnCorrectAmount()
        {
            // Arrange
            using var context = GetInMemoryDbContext();
            var logger = LoggerFactory.Create(builder => builder.AddConsole()).CreateLogger<LoansController>();
            var config = GetTestConfiguration();

            var author = new Author { Name = "Test Author" };
            var category = new Category { Name = "Test Category" };
            var member = new Member 
            { 
                MemberCode = "MEM001", 
                FullName = "Test Member", 
                Email = "test@test.com",
                PhoneNumber = "0123456789"
            };
            var book = new Book 
            { 
                Title = "Test Book", 
                AuthorId = 1, 
                CategoryId = 1,
                TotalCopies = 5,
                AvailableCopies = 4
            };

            context.Authors.Add(author);
            context.Categories.Add(category);
            context.Members.Add(member);
            context.Books.Add(book);
            await context.SaveChangesAsync();

            book.AuthorId = author.Id;
            book.CategoryId = category.Id;
            await context.SaveChangesAsync();

            var dueDate = DateTime.Now.AddDays(-5); // 5 days overdue
            var loan = new Loan
            {
                MemberId = member.Id,
                BookId = book.Id,
                LoanDate = DateTime.Now.AddDays(-19),
                DueDate = dueDate,
                Status = "Borrowed"
            };

            context.Loans.Add(loan);
            await context.SaveChangesAsync();

            var controller = new LoansController(context, logger, config);

            // Act
            await controller.ReturnConfirmed(loan.Id);

            // Assert
            var updatedLoan = await context.Loans.FindAsync(loan.Id);
            var expectedFine = 5 * 5000; // 5 days * 5000 VNĐ
            Assert.Equal(expectedFine, updatedLoan?.FineAmount);
        }

        [Fact]
        public async Task RenewLoan_ShouldExtendDueDate()
        {
            // Arrange
            using var context = GetInMemoryDbContext();
            var logger = LoggerFactory.Create(builder => builder.AddConsole()).CreateLogger<LoansController>();
            var config = GetTestConfiguration();

            var author = new Author { Name = "Test Author" };
            var category = new Category { Name = "Test Category" };
            var member = new Member 
            { 
                MemberCode = "MEM001", 
                FullName = "Test Member", 
                Email = "test@test.com",
                PhoneNumber = "0123456789"
            };
            var book = new Book 
            { 
                Title = "Test Book", 
                AuthorId = 1, 
                CategoryId = 1,
                TotalCopies = 5,
                AvailableCopies = 4
            };

            context.Authors.Add(author);
            context.Categories.Add(category);
            context.Members.Add(member);
            context.Books.Add(book);
            await context.SaveChangesAsync();

            book.AuthorId = author.Id;
            book.CategoryId = category.Id;
            await context.SaveChangesAsync();

            var originalDueDate = DateTime.Now.AddDays(5);
            var loan = new Loan
            {
                MemberId = member.Id,
                BookId = book.Id,
                LoanDate = DateTime.Now.AddDays(-9),
                DueDate = originalDueDate,
                Status = "Borrowed",
                RenewalCount = 0
            };

            context.Loans.Add(loan);
            await context.SaveChangesAsync();

            var controller = new LoansController(context, logger, config);

            // Act
            await controller.RenewConfirmed(loan.Id);

            // Assert
            var updatedLoan = await context.Loans.FindAsync(loan.Id);
            var expectedDueDate = originalDueDate.AddDays(14);
            Assert.Equal(expectedDueDate.Date, updatedLoan?.DueDate.Date);
            Assert.Equal(1, updatedLoan?.RenewalCount);
        }
    }
}

