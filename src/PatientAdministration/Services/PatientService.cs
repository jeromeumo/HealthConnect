using System.Collections.Concurrent;
using PatientAdministration.Models;

namespace PatientAdministration.Services;

public class PatientService
{
    private readonly ConcurrentDictionary<Guid, Patient> _patients = new();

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

        _patients[patient.Id] = patient;

        return patient;
    }

    public IEnumerable<Patient> GetAll()
    {
        return _patients.Values.ToArray();
    }

    public Patient? GetById(Guid id)
    {
        return _patients.TryGetValue(id, out var patient)
            ? patient
            : null;
    }
}