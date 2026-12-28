using System.Net.Sockets;
using System.Text;
using PatientAdministration.Models;

namespace PatientAdministration.Services;

public record MllpSendResult(
    string MessageControlId,
    string AcknowledgementCode,
    string Acknowledgement
);

public sealed class MllpConnectionException : IOException
{
    public MllpConnectionException(
        string message,
        Exception innerException)
        : base(message, innerException)
    {
    }
}

public class MllpClient
{
    private const string Host = "127.0.0.1";
    private const int Port = 2575;

    public async Task<MllpSendResult> SendAsync(
        Hl7Message message,
        CancellationToken cancellationToken = default)
    {
        using var timeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        var token = timeout.Token;

        using var client = new TcpClient();

        try
        {
            await client.ConnectAsync(Host, Port, token);
        }
        catch (SocketException ex)
        {
            throw new MllpConnectionException(
                "Unable to connect to the integration engine.",
                ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new MllpConnectionException(
                "Connection timed out or was cancelled.",
                ex);
        }

        using var stream = client.GetStream();

        var frame = Encoding.UTF8.GetBytes(
            "\u000b" + message.Payload + "\u001c\r");

        await stream.WriteAsync(frame, token);

        var acknowledgement =
            await ReadFrameAsync(stream, token);

        var msa = acknowledgement
            .Split('\r', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(segment => segment.StartsWith("MSA|"));

        if (msa == null)
        {
            throw new IOException(
                "Acknowledgement does not contain an MSA segment.");
        }

        var fields = msa.Split('|');

        if (fields.Length < 3 ||
            fields[2] != message.MessageControlId)
        {
            throw new IOException(
                "Acknowledgement message ID does not match.");
        }

        if (fields[1] is not ("AA" or "AE" or "AR"))
        {
            throw new IOException(
                "Unsupported acknowledgement code.");
        }

        return new MllpSendResult(
            message.MessageControlId,
            fields[1],
            acknowledgement);
    }

    private static async Task<string> ReadFrameAsync(
        NetworkStream stream,
        CancellationToken token)
    {
        var buffer = new byte[1];

        async Task<byte> ReadByteAsync()
        {
            var count = await stream.ReadAsync(
                buffer.AsMemory(), token);

            if (count == 0)
            {
                throw new IOException(
                    "Connection closed before ACK was received.");
            }

            return buffer[0];
        }

        if (await ReadByteAsync() != 0x0B)
        {
            throw new IOException("Invalid MLLP start block.");
        }

        using var payload = new MemoryStream();

        while (true)
        {
            var value = await ReadByteAsync();

            if (value == 0x1C)
            {
                if (await ReadByteAsync() != 0x0D)
                {
                    throw new IOException(
                        "Invalid MLLP end block.");
                }

                break;
            }

            payload.WriteByte(value);

            if (payload.Length > 1024 * 1024)
            {
                throw new IOException("ACK exceeds size limit.");
            }
        }

        return Encoding.UTF8.GetString(payload.ToArray());
    }
}
