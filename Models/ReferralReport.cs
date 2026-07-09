using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using medicalapp.Models; 

public class ReferralReport
{
    public int Id { get; set; }

    [Required]
    public int PatientId { get; set; }
    [ForeignKey("PatientId")]
    public Patient Patient { get; set; }

    [Required]
    public int FromDoctorId { get; set; }
    [ForeignKey("FromDoctorId")]
    public Doctor FromDoctor { get; set; }

    [Required]
    public int ToDoctorId { get; set; }
    [ForeignKey("ToDoctorId")]
    public Doctor ToDoctor { get; set; }

    [Required]
    public string Summary { get; set; } // The referral summary


    

    public string? Reason { get; set; }
    public string? Notes { get; set; }

    // Attachments
    public string? FileName { get; set; }
    public string? FileUrl { get; set; }

    public string Status { get; set; } = "Pending"; // Pending, Accepted, Rejected

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ResponseAt { get; set; }
}