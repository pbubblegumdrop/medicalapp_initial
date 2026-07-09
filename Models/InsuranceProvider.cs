using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models
{
    public class InsuranceProvider
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public string? Code { get; set; } // e.g., "AIA", "GE", "PRU"
        public string? ContactPhone { get; set; }
        public string? Email { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
    }
}