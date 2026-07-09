using medicalapp.Models;

namespace medicalapp.Models.ViewModels
{
    public class PatientMedicalReportDetailsViewModel
    {
        public int Id { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
        public DateTime RequestDate { get; set; }
        public DateTime? ResponseDate { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
        public string? ReportSummary { get; set; }
        public string? ReportContent { get; set; }
        public string? RejectionReason { get; set; }

        public bool CanDownload => Status == "Approved";

        public static PatientMedicalReportDetailsViewModel FromRequest(MedicalReportRequest request)
        {
            var doctor = request.Doctor;
            var doctorName = doctor?.User != null
                ? $"Dr. {doctor.User.FirstName} {doctor.User.LastName}"
                : "Unknown Doctor";

            return new PatientMedicalReportDetailsViewModel
            {
                Id = request.Id,
                Status = request.Status,
                Reason = request.Reason,
                DoctorName = doctorName,
                RequestDate = request.RequestDate,
                ResponseDate = request.ResponseDate,
                DateFrom = request.DateFrom,
                DateTo = request.DateTo,
                ReportSummary = request.ReportSummary,
                ReportContent = request.ReportContent,
                RejectionReason = request.RejectionReason
            };
        }
    }
}
