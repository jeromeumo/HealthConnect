namespace PatientAdministration.Models;

public class Patient
{
    public Guid Id { get; set; }

    public string PatientNumber { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public DateOnly DateOfBirth { get; set; }

    public string AdministrativeSex { get; set; } = string.Empty;

    public DateTimeOffset RegisteredAt { get; set; }
}