using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace medicalapp.Models
{
    public class Patient
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }
        [ForeignKey("UserId")]
        public ApplicationUser User { get; set; }

        // Medical Information - Make these nullable
        public string? BloodType { get; set; }
        public string? Allergies { get; set; }
        public string? ChronicConditions { get; set; } //isNCDrisk
        
        public string? CurrentMedications { get; set; } //delete later

        // Emergency Contact - Make these nullable
        public string? EmergencyContactName { get; set; }
        public string? EmergencyContactPhone { get; set; }
        public string? EmergencyContactRelationship { get; set; }

        // Critical Alerts (Jehovah's Witness, DNR, etc.)
        public string? SpecialNotes { get; set; }
        public string? Conditions { get; set; }        // Other conditions (ADHD, Asthma, PCOS)
        // Insurance
        public string? InsuranceProvider { get; set; }
        public string? InsurancePolicyNumber { get; set; }
        public DateTime? InsuranceExpiryDate { get; set; }

        // Medical History - Make these nullable
        public string? PastSurgeries { get; set; }
        public string? FamilyHistory { get; set; }
        public string? SocialHistory { get; set; }
        public string? DoctorNotes { get; set; }

        // Audit
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }

        // Navigation properties

        public List<Appointment> Appointments { get; set; } = new();
        public List<Prescription> Prescriptions { get; set; } = new();
        public List<MedicalRecord> MedicalRecords { get; set; } = new(); 
        public List<MedicalReportRequest> MedicalReportRequests { get; set; } = new();
        public List<Invoice> Invoices { get; set; } = new();
        public List<Referral> Referrals { get; set; } = new();//level-based referral for KKM-compliant architecture
        public DateTime? LastFollowUpDate { get; set; }
        public bool IsHighRiskNCD { get; set; } = false;
    }
        
}