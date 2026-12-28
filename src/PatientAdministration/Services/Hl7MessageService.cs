using System.Globalization;
using PatientAdministration.Models;

namespace PatientAdministration.Services;

public class Hl7MessageService
{
    public Hl7Message GenerateRegistration(Patient patient)
    {
        var timestamp = patient.RegisteredAt
            .UtcDateTime
            .ToString("yyyyMMddHHmmss",
                CultureInfo.InvariantCulture) + "+0000";

        var messageId = Guid.NewGuid()
            .ToString("N")[..20]
            .ToUpperInvariant();

        var dateOfBirth = patient.DateOfBirth
            .ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        var firstName = Escape(patient.FirstName);
        var lastName = Escape(patient.LastName);

        var segments = new[]
        {
            $@"MSH|^~\&|PAS|HEALTHCONNECT|INTEGRATION|HEALTHCONNECT|{timestamp}||ADT^A04^ADT_A01|{messageId}|T|2.5||||||UNICODE UTF-8",

            $"EVN|A04|{timestamp}",

            $"PID|1||{Escape(patient.PatientNumber)}^^^HEALTHCONNECT^PI||{lastName}^{firstName}||{dateOfBirth}|{patient.AdministrativeSex}",

            "PV1|1|O"
        };

        var payload = string.Join("\r", segments) + "\r";

        return new Hl7Message(messageId, payload);
    }

    private static string Escape(string value)
    {
        return value
            .Replace("\\", @"\E\")
            .Replace("|", @"\F\")
            .Replace("^", @"\S\")
            .Replace("~", @"\R\")
            .Replace("&", @"\T\");
    }
}