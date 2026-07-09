namespace medicalapp.Models.ViewModels;

public enum InvoiceListPageKind
{
    Admin,
    Receptionist,
    Patient
}

public class InvoiceListViewModel
{
    public InvoiceListPageKind PageKind { get; set; }
    public List<InvoiceListItemViewModel> Invoices { get; set; } = new();

    public string SelectedStatus { get; set; } = "All";
    public string SelectedLhdnStatus { get; set; } = "All";
    public string? SearchTerm { get; set; }

    public List<string> AvailableStatuses { get; set; } = new();

    public int TotalCount { get; set; }
    public int SyncedCount { get; set; }
    public int PendingSyncCount { get; set; }
    public int UnpaidCount { get; set; }
    public int PaidCount { get; set; }
}

public class InvoiceListItemViewModel
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsSyncedWithLhdn { get; set; }
    public string? LhdnReferenceId { get; set; }
}
