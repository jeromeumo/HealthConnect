using System.Collections.Concurrent;
using PatientAdministration.Models;

namespace PatientAdministration.Services;

public class PatientService
{
    private readonly ConcurrentDictionary<Guid, RegistrationRecord>
        _patients = new();

    private readonly Hl7MessageService _hl7MessageService;

    private record RegistrationRecord(
        Patient Patient,
        Hl7Message Message
    );

    public PatientService(Hl7MessageService hl7MessageService)
    {
        _hl7MessageService = hl7MessageService;
    }

    public Patient Register(RegisterPatientRequest request)
    {
        var id = Guid.NewGuid();

        var patient = new Patient
        {
            Id = id,
            PatientNumber = $"HC-{id:N}".ToUpperInvariant(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            DateOfBirth = request.DateOfBirth!.Value,
            AdministrativeSex = request.AdministrativeSex,
            RegisteredAt = DateTimeOffset.UtcNow
        };

        var message = _hl7MessageService
            .GenerateRegistration(patient);

        _patients[patient.Id] =
            new RegistrationRecord(patient, message);

        return patient;
    }

    public IEnumerable<Patient> GetAll()
    {
        return _patients.Values
            .Select(record => record.Patient)
            .ToArray();
    }

    public Patient? GetById(Guid id)
    {
        return _patients.TryGetValue(id, out var record)
            ? record.Patient
            : null;
    }

    public Hl7Message? GetHl7Message(Guid id)
    {
        return _patients.TryGetValue(id, out var record)
            ? record.Message
            : null;
    }
}