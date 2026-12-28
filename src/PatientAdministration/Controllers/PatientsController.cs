using Microsoft.AspNetCore.Mvc;
using System.Net.Sockets;
using PatientAdministration.Models;
using PatientAdministration.Services;
using PatientAdministration.Data;

namespace PatientAdministration.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController : ControllerBase
{
    private readonly PatientService _patientService;
    private readonly MllpClient _mllpClient;
    private readonly SqlDeliveryRepository _deliveryRepository;

    public PatientsController(
        PatientService patientService,
        MllpClient mllpClient,
        SqlDeliveryRepository deliveryRepository)
    {
        _patientService = patientService;
        _mllpClient = mllpClient;
        _deliveryRepository = deliveryRepository;
    }

    // Register a new patient and generate an HL7 message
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

    // Retrieve all registered patients
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Patient>>> GetAll(
        CancellationToken token)
    {
        return Ok(await _patientService.GetAllAsync(token));
    }

    // Retrieve a specific patient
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

    // Retrieve the patient's HL7 registration message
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

    // Transmit HL7 message and record delivery outcome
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

        // Create a persistent delivery attempt
        var attemptId = await _deliveryRepository
            .BeginAsync(message.MessageControlId, token);

        // Prevent duplicate or concurrent transmission
        if (!attemptId.HasValue)
        {
            return Conflict(new
            {
                messageControlId = message.MessageControlId,
                error = "Message is not eligible for transmission."
            });
        }

        MllpSendResult? result = null;

        string status;
        string? error = null;
        int statusCode;

        try
        {
            // Transmit HL7 message to the integration engine
            result = await _mllpClient.SendAsync(
                message, token);

            // Determine the message delivery outcome
            status = result.AcknowledgementCode switch
            {
                "AA" => "Accepted",
                "AE" => "ApplicationError",
                "AR" => "Rejected",
                _ => "Uncertain"
            };

            statusCode = status == "Accepted" ? 200 : 502;
        }
        catch (MllpConnectionException)
        {
            status = "TransportFailed";
            statusCode = 502;

            error = "Unable to connect to integration engine.";
        }
        catch (OperationCanceledException)
        {
            status = "Uncertain";
            statusCode = 504;

            error = "Delivery could not be confirmed.";
        }
        catch (Exception ex)
            when (ex is SocketException or IOException)
        {
            status = "Uncertain";
            statusCode = 502;

            error = "A valid acknowledgement was not received.";
        }

        // Persist the delivery outcome in SQL Server
        await _deliveryRepository.CompleteAsync(
            message.MessageControlId,
            attemptId.Value,
            status,
            result?.AcknowledgementCode,
            result?.Acknowledgement,
            error,
            CancellationToken.None);

        // Return the delivery result
        return StatusCode(statusCode, new
        {
            messageControlId = message.MessageControlId,
            attemptId = attemptId.Value,
            status,
            acknowledgementCode = result?.AcknowledgementCode,
            acknowledgement = result?.Acknowledgement,
            error
        });
    }
}