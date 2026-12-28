namespace PatientAdministration.Models;

public record Hl7Message(
    string MessageControlId,
    string Payload
);