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
    public async Task<ActionResult<Patient>> Register(
        RegisterPatientRequest request,
        CancellationToken token)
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

        var patient = await _patientService
            .RegisterAsync(request, token);

        return CreatedAtAction(
            nameof(GetById),
            new { id = patient.Id },
            patient);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Patient>>> GetAll(
        CancellationToken token)
    {
        return Ok(await _patientService.GetAllAsync(token));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Patient>> GetById(
        Guid id,
        CancellationToken token)
    {
        var patient = await _patientService
            .GetByIdAsync(id, token);

        return patient == null
            ? NotFound()
            : Ok(patient);
    }

    [HttpGet("{id:guid}/hl7")]
    public async Task<IActionResult> GetHl7Message(
        Guid id,
        CancellationToken token)
    {
        var message = await _patientService
            .GetHl7MessageAsync(id, token);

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
        CancellationToken token)
    {
        var message = await _patientService
            .GetHl7MessageAsync(id, token);

        if (message == null)
        {
            return NotFound();
        }

        try
        {
            var result = await _mllpClient
                .SendAsync(message, token);

            return result.AcknowledgementCode == "AA"
                ? Ok(result)
                : StatusCode(502, result);
        }
        catch (OperationCanceledException)
            when (!token.IsCancellationRequested)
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