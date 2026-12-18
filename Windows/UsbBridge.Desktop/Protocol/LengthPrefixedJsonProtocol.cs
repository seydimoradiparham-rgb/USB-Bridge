using System.Buffers.Binary;
using System.IO;
using System.Text.Json;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// A small, transport-independent framing layer: 4-byte big-endian payload length
/// followed by one UTF-8 JSON envelope. Rejects oversized frames before allocation.
/// </summary>
public static class LengthPrefixedJsonProtocol
{
    public const int MaxFrameBytes = 64 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static async ValueTask WriteAsync<T>(Stream stream, T message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        if (payload.Length is 0 or > MaxFrameBytes)
            throw new InvalidDataException($"Frame size must be between 1 and {MaxFrameBytes} bytes.");

        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async ValueTask<T?> ReadAsync<T>(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var header = new byte[sizeof(int)];
        if (!await ReadExactlyOrEofAsync(stream, header, allowEofAtStart: true, cancellationToken).ConfigureAwait(false))
            return default;

        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length is <= 0 or > MaxFrameBytes)
            throw new InvalidDataException($"Invalid frame length: {length}.");

        var payload = new byte[length];
        await ReadExactlyOrEofAsync(stream, payload, allowEofAtStart: false, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(payload, JsonOptions);
    }

    private static async ValueTask<bool> ReadExactlyOrEofAsync(
        Stream stream, Memory<byte> buffer, bool allowEofAtStart, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[offset..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                if (allowEofAtStart && offset == 0) return false;
                throw new EndOfStreamException("The stream ended in the middle of a protocol frame.");
            }
            offset += read;
        }
        return true;
    }
}

public sealed record ProtocolEnvelope(
    int Version,
    string Type,
    long Sequence,
    long TimestampMicros,
    JsonElement Payload);
