using medicalapp.Models;

namespace medicalapp.Services;

public interface IMedicalReportPdfService
{
    byte[] Generate(MedicalReportRequest request, string patientName);
}

public class MedicalReportPdfService : IMedicalReportPdfService
{
    public byte[] Generate(MedicalReportRequest request, string patientName)
    {
        var doctorName = request.Doctor?.User != null
            ? $"Dr. {request.Doctor.User.FirstName} {request.Doctor.User.LastName}"
            : "Unknown Doctor";

        var lines = new List<string>
        {
            $"Patient: {patientName}",
            $"Doctor: {doctorName}",
            $"Request Date: {request.RequestDate:dd MMM yyyy}",
            $"Response Date: {request.ResponseDate?.ToString("dd MMM yyyy") ?? "N/A"}",
            $"Reason: {request.Reason}",
            ""
        };

        if (request.DateFrom.HasValue || request.DateTo.HasValue)
        {
            lines.Add($"Date Range: {request.DateFrom?.ToString("dd MMM yyyy") ?? "Start"} to {request.DateTo?.ToString("dd MMM yyyy") ?? "Present"}");
            lines.Add("");
        }

        if (!string.IsNullOrWhiteSpace(request.ReportSummary))
        {
            lines.Add("Summary:");
            lines.Add(request.ReportSummary);
            lines.Add("");
        }

        if (!string.IsNullOrWhiteSpace(request.ReportContent))
        {
            lines.Add("Full Report:");
            lines.Add(request.ReportContent);
        }

        return SimplePdfDocument.Create("SmartClinic Medical Report", lines);
    }
}
