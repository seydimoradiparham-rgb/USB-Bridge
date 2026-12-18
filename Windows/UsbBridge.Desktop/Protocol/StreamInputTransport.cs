using System.IO;
using UsbBridge.Desktop.Models;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// Bidirectional protocol session over any readable/writable stream. The stream
/// can later be supplied by a USB accessory backend; this class does not pretend
/// to discover or open USB hardware itself.
/// </summary>
public sealed class StreamInputTransport : IAsyncDisposable
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private Task? _receiveTask;
    private int _started;
    private int _disposed;

    public event Action<ProtocolEnvelope>? MessageReceived;
    public event Action<Exception?>? Closed;

    public StreamInputTransport(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanWrite)
            throw new ArgumentException("The transport stream must support both reading and writing.", nameof(stream));
        _stream = stream;
        _leaveOpen = leaveOpen;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        _receiveTask = Task.Run(ReceiveLoopAsync);
    }

    public async ValueTask SendInputAsync(BridgeInputEvent inputEvent, GameProfile? profile = null, CancellationToken cancellationToken = default)
    {
        var envelope = InputEventEncoder.Encode(inputEvent, profile);
        await SendAsync(envelope, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask SendAsync(ProtocolEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Volatile.Read(ref _started) == 0)
            throw new InvalidOperationException("Start the transport before sending messages.");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
        await _sendGate.WaitAsync(linked.Token).ConfigureAwait(false);
        try
        {
            await LengthPrefixedJsonProtocol.WriteAsync(_stream, envelope, linked.Token).ConfigureAwait(false);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task ReceiveLoopAsync()
    {
        Exception? failure = null;
        try
        {
            while (!_shutdown.IsCancellationRequested)
            {
                var message = await LengthPrefixedJsonProtocol.ReadAsync<ProtocolEnvelope>(_stream, _shutdown.Token)
                    .ConfigureAwait(false);
                if (message is null) break;
                if (message.Version != 1)
                    throw new InvalidDataException($"Unsupported protocol version: {message.Version}.");
                MessageReceived?.Invoke(message);
            }
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { }
        catch (Exception ex) { failure = ex; }
        finally
        {
            Closed?.Invoke(failure);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _shutdown.Cancel();
        if (!_leaveOpen) await _stream.DisposeAsync().ConfigureAwait(false);
        if (_receiveTask is not null)
        {
            try { await _receiveTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _sendGate.Dispose();
        _shutdown.Dispose();
    }
}
