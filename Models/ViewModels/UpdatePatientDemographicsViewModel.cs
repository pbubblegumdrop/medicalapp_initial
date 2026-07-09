using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models.ViewModels
{
    public class UpdatePatientDemographicsViewModel
    {
        public int PatientId { get; set; }

        [Display(Name = "First Name")]
        public string FirstName { get; set; }

        [Display(Name = "Last Name")]
        public string LastName { get; set; }

        [Display(Name = "IC Number")]
        public string ICNumber { get; set; }

        [Phone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; }

        [EmailAddress]
        public string Email { get; set; }

        //public string Address { get; set; }

        [Display(Name = "Emergency Contact Name")]
        public string EmergencyContactName { get; set; }

        [Display(Name = "Emergency Contact Phone")]
        public string EmergencyContactPhone { get; set; }

        [Display(Name = "Emergency Contact Relationship")]
        public string EmergencyContactRelationship { get; set; }


        // ✅ Insurance Fields (Receptionist can update)
        [Display(Name = "Insurance Provider")]
        public string InsuranceProvider { get; set; }

        [Display(Name = "Insurance Policy Number")]
        public string InsurancePolicyNumber { get; set; }

        [Display(Name = "Insurance Expiry Date")]
        [DataType(DataType.Date)]
        public DateTime? InsuranceExpiryDate { get; set; }        
    }
}