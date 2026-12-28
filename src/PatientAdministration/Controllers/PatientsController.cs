using Microsoft.AspNetCore.Mvc;
using PatientAdministration.Models;
using PatientAdministration.Services;

namespace PatientAdministration.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patientService;

    public PatientsController(PatientService patientService)
    {
        _patientService = patientService;
    }

    [HttpPost]
    public ActionResult<Patient> Register(
        RegisterPatientRequest request)
    {
        // Validate date of birth
        if (request.DateOfBirth.HasValue &&
            request.DateOfBirth.Value >
            DateOnly.FromDateTime(DateTime.UtcNow))
        {
            ModelState.AddModelError(
                nameof(request.DateOfBirth),
                "Date of birth cannot be in the future.");

            return ValidationProblem(ModelState);
        }

        // Prevent control characters in patient names
        if (request.FirstName.Any(char.IsControl) ||
            request.LastName.Any(char.IsControl))
        {
            ModelState.AddModelError(
                "PatientName",
                "Patient names cannot contain control characters.");

            return ValidationProblem(ModelState);
        }

        // Register patient and generate HL7 message
        var patient = _patientService.Register(request);

        return CreatedAtAction(
            nameof(GetById),
            new { id = patient.Id },
            patient);
    }

    [HttpGet]
    public ActionResult<IEnumerable<Patient>> GetAll()
    {
        return Ok(_patientService.GetAll());
    }

    [HttpGet("{id:guid}")]
    public ActionResult<Patient> GetById(Guid id)
    {
        var patient = _patientService.GetById(id);

        if (patient == null)
        {
            return NotFound();
        }

        return Ok(patient);
    }

    [HttpGet("{id:guid}/hl7")]
    public IActionResult GetHl7Message(Guid id)
    {
        var message = _patientService.GetHl7Message(id);

        if (message == null)
        {
            return NotFound();
        }

        return Content(
            message.Payload,
            "text/plain",
            System.Text.Encoding.UTF8);
    }
}