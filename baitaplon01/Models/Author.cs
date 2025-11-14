using System.ComponentModel.DataAnnotations;

namespace baitaplon01.Models
{
    public class Author
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên tác giả là bắt buộc")]
        [StringLength(100, ErrorMessage = "Tên tác giả không được vượt quá 100 ký tự")]
        [Display(Name = "Tên tác giả")]
        public string Name { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Tiểu sử không được vượt quá 500 ký tự")]
        [Display(Name = "Tiểu sử")]
        public string? Biography { get; set; }

        [Display(Name = "Ngày sinh")]
        [DataType(DataType.Date)]
        public DateTime? DateOfBirth { get; set; }

        [Display(Name = "Quốc gia")]
        [StringLength(50)]
        public string? Nationality { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        // Navigation property
        public virtual ICollection<Book> Books { get; set; } = new List<Book>();
    }
}

