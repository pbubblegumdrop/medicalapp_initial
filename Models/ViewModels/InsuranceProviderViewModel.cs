namespace medicalapp.Models.ViewModels
{
    public class InsuranceProviderViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Code { get; set; }
        public bool IsActive { get; set; }
        public int PatientCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}