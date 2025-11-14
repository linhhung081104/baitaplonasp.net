using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace baitaplon01.Models
{
    public class Book
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tiêu đề sách là bắt buộc")]
        [StringLength(200, ErrorMessage = "Tiêu đề không được vượt quá 200 ký tự")]
        [Display(Name = "Tiêu đề")]
        public string Title { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "ISBN")]
        public string? ISBN { get; set; }

        [Required(ErrorMessage = "Tác giả là bắt buộc")]
        [Display(Name = "Tác giả")]
        public int AuthorId { get; set; }

        [Required(ErrorMessage = "Thể loại là bắt buộc")]
        [Display(Name = "Thể loại")]
        public int CategoryId { get; set; }

        [Display(Name = "Năm xuất bản")]
        [Range(1000, 9999, ErrorMessage = "Năm xuất bản không hợp lệ")]
        public int? PublicationYear { get; set; }

        [Display(Name = "Nhà xuất bản")]
        [StringLength(100)]
        public string? Publisher { get; set; }

        [Display(Name = "Số trang")]
        [Range(1, int.MaxValue, ErrorMessage = "Số trang phải lớn hơn 0")]
        public int? PageCount { get; set; }

        [Display(Name = "Mô tả")]
        [StringLength(1000)]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Số lượng là bắt buộc")]
        [Display(Name = "Tổng số lượng")]
        [Range(0, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn hoặc bằng 0")]
        public int TotalCopies { get; set; } = 0;

        [Display(Name = "Số lượng có sẵn")]
        [Range(0, int.MaxValue)]
        public int AvailableCopies { get; set; } = 0;

        [Display(Name = "Vị trí")]
        [StringLength(50)]
        public string? Location { get; set; }

        [Display(Name = "Giá")]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue, ErrorMessage = "Giá phải lớn hơn hoặc bằng 0")]
        public decimal? Price { get; set; }

        [Display(Name = "Hình ảnh")]
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        [ForeignKey("AuthorId")]
        public virtual Author Author { get; set; } = null!;

        [ForeignKey("CategoryId")]
        public virtual Category Category { get; set; } = null!;

        public virtual ICollection<Loan> Loans { get; set; } = new List<Loan>();
    }
}

