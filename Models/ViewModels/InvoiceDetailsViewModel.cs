namespace medicalapp.Models.ViewModels;

public enum InvoiceDetailsPageKind
{
    Admin,
    Receptionist,
    Patient
}

public class InvoiceDetailsViewModel
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;
    public string? PatientIc { get; set; }
    public string? PatientPhone { get; set; }
    public string? PatientEmail { get; set; }

    public string DoctorName { get; set; } = string.Empty;
    public string? DoctorSpecialization { get; set; }

    public DateTime IssueDate { get; set; }
    public DateTime? DueDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }

    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public string? PaymentMethod { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? PaymentReference { get; set; }

    public bool IsSyncedWithLhdn { get; set; }
    public string? LhdnReferenceId { get; set; }
    public DateTime? LhdnSyncDate { get; set; }

    public DateTime? AppointmentDate { get; set; }
    public TimeSpan? AppointmentStartTime { get; set; }
    public TimeSpan? AppointmentEndTime { get; set; }

    public bool ShowPatientContactDetails { get; set; }
    public bool ShowPaymentActions { get; set; }
    public bool ShowLhdnSync { get; set; }
    public bool ShowPrintAction { get; set; }
    public bool UseExtendedPaymentMethods { get; set; }
    public string BackAction { get; set; } = "Invoices";
    public string BackLabel { get; set; } = "Back to Invoices";
}
