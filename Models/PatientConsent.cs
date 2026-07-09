using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace medicalapp.Models
{
    public class PatientConsent
    {
        public int Id { get; set; }

        [Required]
        public int PatientId { get; set; }
        [ForeignKey("PatientId")]
        public Patient Patient { get; set; }

        [Required]
        public int ReferralId { get; set; }
        [ForeignKey("ReferralId")]
        public Referral Referral { get; set; }

        public string ConsentType { get; set; } = "Referral";
        public string Status { get; set; } = "Pending";

        public DateTime? SignedDate { get; set; }
        public string? SignedBy { get; set; }
        public string? SignatureMethod { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}