using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Text;

namespace UsbBridge.Desktop.Protocol;

/// <summary>Minimal USB control-transfer contract needed by Android Open Accessory mode.</summary>
public interface IAoaControlChannel
{
    ValueTask<int> ControlTransferAsync(
        byte requestType,
        byte request,
        ushort value,
        ushort index,
        Memory<byte> data,
        CancellationToken cancellationToken = default);
}

public sealed record AoaIdentity(
    string Manufacturer,
    string Model,
    string Description,
    string Version,
    string Uri,
    string Serial)
{
    public void Validate()
    {
        foreach (var value in new[] { Manufacturer, Model, Description, Version, Uri, Serial })
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("All six AOA identification strings are required.");
            if (Encoding.UTF8.GetByteCount(value) + 1 > 255)
                throw new ArgumentException("Each AOA identification string must fit in a 255-byte control payload.");
        }
    }
}

public sealed record AoaNegotiationResult(int ProtocolVersion, ushort AccessoryVendorId, ushort AccessoryProductId);

/// <summary>
/// Executes the AOA 1.x vendor-control handshake. A concrete USB backend must
/// provide control transfers and then wait for the phone to re-enumerate.
/// </summary>
public static class AoaHandshake
{
    public const byte GetProtocolRequest = 51;
    public const byte SendStringRequest = 52;
    public const byte StartAccessoryRequest = 53;
    public const byte VendorDeviceIn = 0xC0;
    public const byte VendorDeviceOut = 0x40;
    public const ushort GoogleVendorId = 0x18D1;
    public const ushort AccessoryProductId = 0x2D00;
    public const ushort AccessoryAdbProductId = 0x2D01;

    public static async ValueTask<AoaNegotiationResult> NegotiateAsync(
        IAoaControlChannel channel,
        AoaIdentity identity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(identity);
        identity.Validate();

        var versionBuffer = new byte[2];
        var received = await channel.ControlTransferAsync(
            VendorDeviceIn, GetProtocolRequest, 0, 0, versionBuffer, cancellationToken).ConfigureAwait(false);
        if (received != 2)
            throw new IOException($"AOA GET_PROTOCOL returned {received} bytes; expected 2.");

        var protocolVersion = BinaryPrimitives.ReadUInt16LittleEndian(versionBuffer);
        if (protocolVersion < 1)
            throw new NotSupportedException($"Android accessory protocol version {protocolVersion} is not supported.");

        var strings = new[]
        {
            identity.Manufacturer,
            identity.Model,
            identity.Description,
            identity.Version,
            identity.Uri,
            identity.Serial
        };

        for (ushort index = 0; index < strings.Length; index++)
        {
            var bytes = Encoding.UTF8.GetBytes(strings[index] + "\0");
            var transferred = await channel.ControlTransferAsync(
                VendorDeviceOut, SendStringRequest, 0, index, bytes, cancellationToken).ConfigureAwait(false);
            if (transferred != bytes.Length)
                throw new IOException($"AOA SEND_STRING index {index} transferred {transferred} of {bytes.Length} bytes.");
        }

        var started = await channel.ControlTransferAsync(
            VendorDeviceOut, StartAccessoryRequest, 0, 0, Memory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        if (started < 0)
            throw new IOException("AOA START_ACCESSORY control transfer failed.");

        return new AoaNegotiationResult(protocolVersion, GoogleVendorId, AccessoryProductId);
    }
}
