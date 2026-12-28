using Microsoft.AspNetCore.Mvc;
using System.Net.Sockets;
using PatientAdministration.Models;
using PatientAdministration.Services;

namespace PatientAdministration.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patientService;
    private readonly MllpClient _mllpClient;

    public PatientsController(
        PatientService patientService,
        MllpClient mllpClient)
    {
        _patientService = patientService;
        _mllpClient = mllpClient;
    }

    [HttpPost]
    public ActionResult<Patient> Register(
        RegisterPatientRequest request)
    {
        if (request.DateOfBirth.HasValue &&
            request.DateOfBirth.Value >
            DateOnly.FromDateTime(DateTime.UtcNow))
        {
            ModelState.AddModelError(
                nameof(request.DateOfBirth),
                "Date of birth cannot be in the future.");

            return ValidationProblem(ModelState);
        }

        if (request.FirstName.Any(char.IsControl) ||
            request.LastName.Any(char.IsControl))
        {
            ModelState.AddModelError(
                "PatientName",
                "Patient names cannot contain control characters.");

            return ValidationProblem(ModelState);
        }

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

    [HttpPost("{id:guid}/send")]
    public async Task<IActionResult> SendHl7Message(
        Guid id,
        CancellationToken cancellationToken)
    {
        var message = _patientService.GetHl7Message(id);

        if (message == null)
        {
            return NotFound();
        }

        try
        {
            var result = await _mllpClient.SendAsync(
                message, cancellationToken);

            if (result.AcknowledgementCode == "AA")
            {
                return Ok(result);
            }

            return StatusCode(502, result);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return Problem(
                statusCode: 504,
                title: "Integration engine timeout");
        }
        catch (Exception ex)
            when (ex is SocketException or IOException)
        {
            return Problem(
                statusCode: 502,
                title: "HL7 transmission failed");
        }
    }
}