using medicalapp.Models;
using medicalapp.Models.ViewModels;

namespace medicalapp.Services;

public interface IInvoiceService
{
    Task<GenerateInvoiceResult> GenerateForAppointmentAsync(
        GenerateInvoiceRequest request,
        CancellationToken cancellationToken = default);

    Task<MarkInvoicePaidResult> MarkAsPaidAsync(
        int invoiceId,
        string paymentMethod,
        CancellationToken cancellationToken = default);

    Task<SyncLhdnResult> SyncWithLhdnAsync(
        int invoiceId,
        CancellationToken cancellationToken = default);

    Task<List<Invoice>> GetInvoicesAsync(
        InvoiceListFilter filter,
        CancellationToken cancellationToken = default);

    Task<InvoiceListViewModel> GetListPageAsync(
        InvoiceListFilter filter,
        InvoiceListPageKind pageKind,
        CancellationToken cancellationToken = default);

    Task<Invoice?> GetByIdAsync(
        int id,
        int? patientId = null,
        CancellationToken cancellationToken = default);

    Task<InvoiceDetailsViewModel?> GetDetailsPageAsync(
        int id,
        InvoiceDetailsPageKind pageKind,
        int? patientId = null,
        CancellationToken cancellationToken = default);
}

public sealed class InvoiceListFilter
{
    public int? PatientId { get; init; }
    public string? Status { get; init; }
    public string? LhdnStatus { get; init; }
    public string? SearchTerm { get; init; }
}

public sealed class GenerateInvoiceRequest
{
    public int AppointmentId { get; init; }
    public string CreatedBy { get; init; } = string.Empty;
}

public sealed class GenerateInvoiceResult
{
    public bool Success { get; init; }
    public bool AppointmentNotFound { get; init; }
    public bool AlreadyExists { get; init; }
    public int InvoiceId { get; init; }

    public static GenerateInvoiceResult Created(int invoiceId) =>
        new() { Success = true, InvoiceId = invoiceId };

    public static GenerateInvoiceResult Existing(int invoiceId) =>
        new() { Success = true, AlreadyExists = true, InvoiceId = invoiceId };

    public static GenerateInvoiceResult NotFound() =>
        new() { AppointmentNotFound = true };
}

public sealed class MarkInvoicePaidResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public string? PaymentReference { get; init; }

    public static MarkInvoicePaidResult Succeeded(string paymentReference) =>
        new() { Success = true, PaymentReference = paymentReference };

    public static MarkInvoicePaidResult InvoiceNotFound() =>
        new() { NotFound = true };
}

public sealed class SyncLhdnResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public string? LhdnReferenceId { get; init; }

    public static SyncLhdnResult Succeeded(string lhdnReferenceId) =>
        new() { Success = true, LhdnReferenceId = lhdnReferenceId };

    public static SyncLhdnResult InvoiceNotFound() =>
        new() { NotFound = true };
}
