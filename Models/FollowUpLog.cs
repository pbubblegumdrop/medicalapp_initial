public class FollowUpLog
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public string Message { get; set; }
    public DateTime SentDate { get; set; }
    public string SentBy { get; set; }
    public bool IsAcknowledged { get; set; } // If patient responded
    public string? ResponseNotes { get; set; }
}