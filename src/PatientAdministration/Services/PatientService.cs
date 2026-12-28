using PatientAdministration.Data;
using PatientAdministration.Models;

namespace PatientAdministration.Services;

public class PatientService
{
    private readonly SqlRegistrationRepository _repository;
    private readonly Hl7MessageService _hl7MessageService;

    public PatientService(
        SqlRegistrationRepository repository,
        Hl7MessageService hl7MessageService)
    {
        _repository = repository;
        _hl7MessageService = hl7MessageService;
    }

    public async Task<Patient> RegisterAsync(
        RegisterPatientRequest request,
        CancellationToken token = default)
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

        var message =
            _hl7MessageService.GenerateRegistration(patient);

        await _repository.SaveAsync(patient, message, token);

        return patient;
    }

    public Task<IReadOnlyList<Patient>> GetAllAsync(
        CancellationToken token = default)
    {
        return _repository.GetPatientsAsync(null, token);
    }

    public async Task<Patient?> GetByIdAsync(
        Guid id,
        CancellationToken token = default)
    {
        var patients =
            await _repository.GetPatientsAsync(id, token);

        return patients.SingleOrDefault();
    }

    public Task<Hl7Message?> GetHl7MessageAsync(
        Guid id,
        CancellationToken token = default)
    {
        return _repository.GetHl7MessageAsync(id, token);
    }
}