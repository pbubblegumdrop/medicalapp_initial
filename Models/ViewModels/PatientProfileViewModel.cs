using medicalapp.Models;

namespace medicalapp.Models.ViewModels
{
    public class PatientProfileViewModel
    {
        public Patient Patient { get; set; }
        public ApplicationUser User { get; set; }
        public List<Appointment> Appointments { get; set; } = new();
       
    //    // ✅ Editable fields
    //     public string PhoneNumber { get; set; }
    //     public string Email { get; set; }
    //     public string Address { get; set; }
    //     public string EmergencyContactName { get; set; }
    //     public string EmergencyContactPhone { get; set; }
    //     public string EmergencyContactRelationship { get; set; }
    
    
    }
}