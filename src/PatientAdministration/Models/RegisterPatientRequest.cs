using System.ComponentModel.DataAnnotations;

namespace PatientAdministration.Models;

public class RegisterPatientRequest
{
    [Required]
    [StringLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    public DateOnly? DateOfBirth { get; set; }

    [Required]
    [RegularExpression("^(M|F|O|U)$")]
    public string AdministrativeSex { get; set; } = string.Empty;
}