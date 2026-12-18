using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// Duplex stream over an already enumerated WinUSB bulk IN/OUT endpoint pair.
/// The owning WinUsbDeviceSession must remain alive while this stream is used.
/// </summary>
public sealed class WinUsbBulkStream : Stream
{
    private readonly WinUsbDeviceSession _session;
    private readonly byte _inputPipe;
    private readonly byte _outputPipe;
    private bool _disposed;

    internal WinUsbBulkStream(WinUsbDeviceSession session, byte inputPipe, byte outputPipe)
    {
        _session = session;
        _inputPipe = inputPipe;
        _outputPipe = outputPipe;
    }

    public override bool CanRead => !_disposed;
    public override bool CanSeek => false;
    public override bool CanWrite => !_disposed;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBuffer(buffer, offset, count);
        ThrowIfDisposed();
        if (count == 0) return 0;
        var chunk = new byte[count];
        if (!WinUsbReadPipe(_session.InterfaceHandle, _inputPipe, chunk, (uint)count,
                out var transferred, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WinUSB bulk read failed.");
        if (transferred > count) throw new IOException("WinUSB returned an invalid read length.");
        Buffer.BlockCopy(chunk, 0, buffer, offset, (int)transferred);
        return (int)transferred;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBuffer(buffer, offset, count);
        ThrowIfDisposed();
        var remaining = count;
        var currentOffset = offset;
        while (remaining > 0)
        {
            var chunk = new byte[remaining];
            Buffer.BlockCopy(buffer, currentOffset, chunk, 0, remaining);
            if (!WinUsbWritePipe(_session.InterfaceHandle, _outputPipe, chunk, (uint)remaining,
                    out var transferred, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "WinUSB bulk write failed.");
            if (transferred == 0 || transferred > remaining)
                throw new IOException("WinUSB returned an invalid write length.");
            currentOffset += (int)transferred;
            remaining -= (int)transferred;
        }
    }

    public override void Flush() { ThrowIfDisposed(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            try { _session.AbortPipe(_inputPipe); } catch { /* Device may already be unplugged. */ }
            try { _session.AbortPipe(_outputPipe); } catch { /* Device may already be unplugged. */ }
        }
        base.Dispose(disposing);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WinUsbBulkStream));
    }

    private static void ValidateBuffer(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (offset < 0 || count < 0 || offset > buffer.Length - count)
            throw new ArgumentOutOfRangeException(nameof(offset));
    }

    [DllImport("winusb.dll", EntryPoint = "WinUsb_ReadPipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbReadPipe(
        IntPtr interfaceHandle, byte pipeId, [Out] byte[] buffer,
        uint bufferLength, out uint lengthTransferred, IntPtr overlapped);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_WritePipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbWritePipe(
        IntPtr interfaceHandle, byte pipeId, [In] byte[] buffer,
        uint bufferLength, out uint lengthTransferred, IntPtr overlapped);
}
