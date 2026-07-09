using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class InvoiceService : IInvoiceService
{
    private readonly ApplicationDbContext _context;

    public InvoiceService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<GenerateInvoiceResult> GenerateForAppointmentAsync(
        GenerateInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.Id == request.AppointmentId, cancellationToken);

        if (appointment == null)
        {
            return GenerateInvoiceResult.NotFound();
        }

        var existingInvoice = await _context.Invoices
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.AppointmentId == request.AppointmentId, cancellationToken);

        if (existingInvoice != null)
        {
            return GenerateInvoiceResult.Existing(existingInvoice.Id);
        }

        var invoiceNumber = await GenerateInvoiceNumberAsync(cancellationToken);
        var doctorName = $"Dr. {appointment.Doctor.User.FirstName} {appointment.Doctor.User.LastName}";

        var invoice = new Invoice
        {
            AppointmentId = appointment.Id,
            PatientId = appointment.PatientId,
            InvoiceNumber = invoiceNumber,
            IssueDate = DateTime.Now,
            DueDate = DateTime.Now.AddDays(14),
            SubTotal = appointment.ConsultationFee,
            TaxAmount = appointment.TaxAmount,
            TotalAmount = appointment.TotalAmount,
            Status = "Unpaid",
            CreatedBy = request.CreatedBy,
            Notes = $"Consultation with {doctorName}"
        };

        _context.Invoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);

        return GenerateInvoiceResult.Created(invoice.Id);
    }

    public async Task<MarkInvoicePaidResult> MarkAsPaidAsync(
        int invoiceId,
        string paymentMethod,
        CancellationToken cancellationToken = default)
    {
        var invoice = await _context.Invoices
            .Include(i => i.Appointment)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);

        if (invoice == null)
        {
            return MarkInvoicePaidResult.InvoiceNotFound();
        }

        var paymentReference = GeneratePaymentReference();
        var paymentDate = DateTime.Now;

        invoice.Status = "Paid";
        invoice.PaymentDate = paymentDate;
        invoice.PaymentMethod = paymentMethod;
        invoice.PaymentReference = paymentReference;

        if (invoice.Appointment != null)
        {
            invoice.Appointment.IsPaid = true;
            invoice.Appointment.PaymentDate = paymentDate;
            invoice.Appointment.PaymentMethod = paymentMethod;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return MarkInvoicePaidResult.Succeeded(paymentReference);
    }

    public async Task<SyncLhdnResult> SyncWithLhdnAsync(
        int invoiceId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await _context.Invoices
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);

        if (invoice == null)
        {
            return SyncLhdnResult.InvoiceNotFound();
        }

        var lhdnReferenceId = $"LHDN-{DateTime.Now.Year}-{Random.Shared.Next(100000, 999999)}";

        invoice.IsSyncedWithLhdn = true;
        invoice.LhdnReferenceId = lhdnReferenceId;
        invoice.LhdnSyncDate = DateTime.Now;

        await _context.SaveChangesAsync(cancellationToken);

        return SyncLhdnResult.Succeeded(lhdnReferenceId);
    }

    public async Task<List<Invoice>> GetInvoicesAsync(
        InvoiceListFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Invoices
            .Include(i => i.Patient)
                .ThenInclude(p => p.User)
            .Include(i => i.Appointment)
                .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
            .AsQueryable();

        if (filter.PatientId.HasValue)
        {
            query = query.Where(i => i.PatientId == filter.PatientId.Value);
        }

        if (!string.IsNullOrEmpty(filter.Status) &&
            !string.Equals(filter.Status, "All", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(filter.Status, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(filter.Status, "synced", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.IsSyncedWithLhdn);
            }
            else
            {
                var status = filter.Status.ToLower();
                query = query.Where(i => i.Status.ToLower() == status);
            }
        }

        if (!string.IsNullOrEmpty(filter.LhdnStatus) &&
            !string.Equals(filter.LhdnStatus, "All", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(filter.LhdnStatus, "Synced", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.IsSyncedWithLhdn);
            }
            else if (string.Equals(filter.LhdnStatus, "Not Synced", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => !i.IsSyncedWithLhdn);
            }
        }

        if (!string.IsNullOrEmpty(filter.SearchTerm))
        {
            query = query.Where(i =>
                i.Patient.User.FirstName.Contains(filter.SearchTerm) ||
                i.Patient.User.LastName.Contains(filter.SearchTerm) ||
                i.InvoiceNumber.Contains(filter.SearchTerm));
        }

        return await query
            .OrderByDescending(i => i.IssueDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<InvoiceListViewModel> GetListPageAsync(
        InvoiceListFilter filter,
        InvoiceListPageKind pageKind,
        CancellationToken cancellationToken = default)
    {
        var invoices = await GetInvoicesAsync(filter, cancellationToken);
        var items = invoices.Select(MapListItem).ToList();

        var viewModel = new InvoiceListViewModel
        {
            PageKind = pageKind,
            Invoices = items,
            SelectedStatus = filter.Status ?? (pageKind == InvoiceListPageKind.Admin ? "All" : "all"),
            SelectedLhdnStatus = filter.LhdnStatus ?? "All",
            SearchTerm = filter.SearchTerm,
            TotalCount = items.Count,
            SyncedCount = items.Count(i => i.IsSyncedWithLhdn),
            PendingSyncCount = items.Count(i => i.Status == "Paid" && !i.IsSyncedWithLhdn),
            UnpaidCount = items.Count(i => i.Status == "Unpaid"),
            PaidCount = items.Count(i => i.Status == "Paid")
        };

        if (pageKind == InvoiceListPageKind.Admin)
        {
            viewModel.AvailableStatuses = await _context.Invoices
                .Select(i => i.Status)
                .Distinct()
                .OrderBy(s => s)
                .ToListAsync(cancellationToken);
        }

        return viewModel;
    }

    public async Task<Invoice?> GetByIdAsync(
        int id,
        int? patientId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Invoices
            .Include(i => i.Patient)
                .ThenInclude(p => p.User)
            .Include(i => i.Appointment)
                .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
            .Where(i => i.Id == id);

        if (patientId.HasValue)
        {
            query = query.Where(i => i.PatientId == patientId.Value);
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<InvoiceDetailsViewModel?> GetDetailsPageAsync(
        int id,
        InvoiceDetailsPageKind pageKind,
        int? patientId = null,
        CancellationToken cancellationToken = default)
    {
        var invoice = await GetByIdAsync(id, patientId, cancellationToken);
        return invoice == null ? null : MapDetails(invoice, pageKind);
    }

    private static InvoiceListItemViewModel MapListItem(Invoice invoice) =>
        new()
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            PatientName = FormatName(invoice.Patient?.User?.FirstName, invoice.Patient?.User?.LastName),
            DoctorName = FormatDoctorName(
                invoice.Appointment?.Doctor?.User?.FirstName,
                invoice.Appointment?.Doctor?.User?.LastName),
            IssueDate = invoice.IssueDate,
            TotalAmount = invoice.TotalAmount,
            Status = invoice.Status,
            IsSyncedWithLhdn = invoice.IsSyncedWithLhdn,
            LhdnReferenceId = invoice.LhdnReferenceId
        };

    private static InvoiceDetailsViewModel MapDetails(Invoice invoice, InvoiceDetailsPageKind pageKind)
    {
        var viewModel = new InvoiceDetailsViewModel
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            PatientName = FormatName(invoice.Patient?.User?.FirstName, invoice.Patient?.User?.LastName),
            PatientIc = invoice.Patient?.User?.ICNumber,
            PatientPhone = invoice.Patient?.User?.PhoneNumber,
            PatientEmail = invoice.Patient?.User?.Email,
            DoctorName = FormatDoctorName(
                invoice.Appointment?.Doctor?.User?.FirstName,
                invoice.Appointment?.Doctor?.User?.LastName),
            DoctorSpecialization = invoice.Appointment?.Doctor?.Specialization,
            IssueDate = invoice.IssueDate,
            DueDate = invoice.DueDate,
            Status = invoice.Status,
            SubTotal = invoice.SubTotal,
            TaxAmount = invoice.TaxAmount,
            TotalAmount = invoice.TotalAmount,
            PaymentMethod = invoice.PaymentMethod,
            PaymentDate = invoice.PaymentDate,
            PaymentReference = invoice.PaymentReference,
            Notes = invoice.Notes,
            IsSyncedWithLhdn = invoice.IsSyncedWithLhdn,
            LhdnReferenceId = invoice.LhdnReferenceId,
            LhdnSyncDate = invoice.LhdnSyncDate,
            AppointmentDate = invoice.Appointment?.AppointmentDate,
            AppointmentStartTime = invoice.Appointment?.StartTime,
            AppointmentEndTime = invoice.Appointment?.EndTime
        };

        switch (pageKind)
        {
            case InvoiceDetailsPageKind.Admin:
                viewModel.ShowPatientContactDetails = true;
                viewModel.ShowPaymentActions = true;
                viewModel.ShowLhdnSync = true;
                viewModel.ShowPrintAction = true;
                viewModel.UseExtendedPaymentMethods = true;
                viewModel.BackAction = "Invoices";
                viewModel.BackLabel = "Back to Invoices";
                break;
            case InvoiceDetailsPageKind.Receptionist:
                viewModel.ShowPatientContactDetails = true;
                viewModel.ShowPaymentActions = true;
                viewModel.ShowPrintAction = true;
                viewModel.UseExtendedPaymentMethods = true;
                viewModel.BackAction = "AllAppointments";
                viewModel.BackLabel = "Back to Schedule";
                break;
            case InvoiceDetailsPageKind.Patient:
                viewModel.ShowPatientContactDetails = true;
                viewModel.ShowPrintAction = true;
                viewModel.BackAction = "MyInvoices";
                viewModel.BackLabel = "Back to My Invoices";
                break;
        }

        return viewModel;
    }

    private static string FormatName(string? firstName, string? lastName) =>
        $"{firstName} {lastName}".Trim();

    private static string FormatDoctorName(string? firstName, string? lastName)
    {
        var name = FormatName(firstName, lastName);
        return string.IsNullOrEmpty(name) ? string.Empty : $"Dr. {name}";
    }

    private async Task<string> GenerateInvoiceNumberAsync(CancellationToken cancellationToken)
    {
        var invoiceCount = await _context.Invoices.CountAsync(cancellationToken) + 1;
        return $"INV-{DateTime.Now.Year}-{invoiceCount:D4}";
    }

    private static string GeneratePaymentReference() =>
        $"PAY-{DateTime.Now.Year}-{Random.Shared.Next(10000, 99999)}";
}
