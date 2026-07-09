using medicalapp.Data;
using medicalapp.Models;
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
            var status = filter.Status.ToLower();
            query = query.Where(i => i.Status.ToLower() == status);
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

    private async Task<string> GenerateInvoiceNumberAsync(CancellationToken cancellationToken)
    {
        var invoiceCount = await _context.Invoices.CountAsync(cancellationToken) + 1;
        return $"INV-{DateTime.Now.Year}-{invoiceCount:D4}";
    }

    private static string GeneratePaymentReference() =>
        $"PAY-{DateTime.Now.Year}-{Random.Shared.Next(10000, 99999)}";
}
