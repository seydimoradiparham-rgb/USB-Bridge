package com.usbbridge.android

import android.content.Context
import android.hardware.usb.UsbAccessory
import android.hardware.usb.UsbManager
import android.os.ParcelFileDescriptor
import android.os.SystemClock
import org.json.JSONObject
import java.io.Closeable
import java.io.EOFException
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.IOException
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.charset.StandardCharsets
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicLong

/**
 * Android Open Accessory data channel.
 *
 * The Windows host must complete the AOA negotiation first. This class only
 * opens an accessory that Android already exposes; it does not perform AOA
 * negotiation or claim that a USB device is connected.
 */
class UsbAccessoryTransport(
    context: Context,
    private val onState: (String) -> Unit,
    private val onMessage: (JSONObject) -> Unit
) : Closeable {
    companion object {
        const val MAX_FRAME_BYTES = 64 * 1024
    }

    private val usbManager = context.applicationContext.getSystemService(Context.USB_SERVICE) as UsbManager
    private val writeLock = Any()
    private val sequence = AtomicLong(0)

    @Volatile private var descriptor: ParcelFileDescriptor? = null
    @Volatile private var input: FileInputStream? = null
    @Volatile private var output: FileOutputStream? = null
    @Volatile private var reader: ExecutorService? = null

    @Synchronized
    fun connect(): Boolean {
        if (descriptor != null) return true
        val accessory: UsbAccessory = usbManager.accessoryList?.firstOrNull() ?: run {
            onState("No Android USB accessory is available")
            return false
        }

        val pfd = try {
            usbManager.openAccessory(accessory)
        } catch (error: SecurityException) {
            onState("USB accessory permission denied · " + (error.message ?: "permission required"))
            return false
        } ?: run {
            onState("Android could not open the USB accessory")
            return false
        }

        try {
            descriptor = pfd
            input = FileInputStream(pfd.fileDescriptor)
            output = FileOutputStream(pfd.fileDescriptor)
            reader = Executors.newSingleThreadExecutor { runnable ->
                Thread(runnable, "UsbBridge-AOA-Reader").apply { isDaemon = true }
            }
            onState("Accessory channel opened · " + (accessory.model ?: "USB accessory"))
            reader?.execute { readLoop() }
            send(JSONObject()
                .put("version", 1)
                .put("type", "hello")
                .put("sequence", sequence.incrementAndGet())
                .put("timestampMicros", SystemClock.elapsedRealtimeNanos() / 1_000L)
                .put("payload", JSONObject().put("platform", "android").put("transport", "aoa")))
            return true
        } catch (error: Exception) {
            try { pfd.close() } catch (_: IOException) { }
            descriptor = null
            input = null
            output = null
            reader?.shutdownNow()
            reader = null
            onState("Accessory open failed · " + (error.message ?: "unknown error"))
            return false
        }
    }

    fun send(message: JSONObject): Boolean {
        val bytes = message.toString().toByteArray(StandardCharsets.UTF_8)
        if (bytes.isEmpty() || bytes.size > MAX_FRAME_BYTES) {
            onState("Message rejected · invalid frame size")
            return false
        }

        synchronized(writeLock) {
            val stream = output ?: return false
            return try {
                val header = ByteBuffer.allocate(4).order(ByteOrder.BIG_ENDIAN).putInt(bytes.size).array()
                stream.write(header)
                stream.write(bytes)
                stream.flush()
                true
            } catch (error: IOException) {
                onState("Accessory write failed · " + (error.message ?: "I/O error"))
                false
            }
        }
    }

    private fun readLoop() {
        val stream = input ?: return
        var terminalState: String? = null
        try {
            val header = ByteArray(4)
            while (descriptor != null) {
                readFully(stream, header)
                val length = ByteBuffer.wrap(header).order(ByteOrder.BIG_ENDIAN).int
                if (length !in 1..MAX_FRAME_BYTES) throw IOException("Invalid frame length: " + length)
                val payload = ByteArray(length)
                readFully(stream, payload)
                val json = JSONObject(String(payload, StandardCharsets.UTF_8))
                if (json.optInt("version", -1) != 1) throw IOException("Unsupported protocol version")
                if (json.optString("type").isBlank()) throw IOException("Protocol message type is missing")
                if (!json.has("sequence") || !json.has("timestampMicros") || !json.has("payload")) {
                    throw IOException("Protocol envelope is incomplete")
                }
                when (json.optString("type")) {
                    "ping" -> send(JSONObject()
                        .put("version", 1)
                        .put("type", "pong")
                        .put("sequence", sequence.incrementAndGet())
                        .put("timestampMicros", SystemClock.elapsedRealtimeNanos() / 1_000L)
                        .put("payload", JSONObject().put("echoSequence", json.optLong("sequence"))))
                }
                onMessage(json)
            }
        } catch (_: EOFException) {
            if (descriptor != null) terminalState = "Accessory stream ended"
        } catch (error: IOException) {
            if (descriptor != null) terminalState = "Accessory read failed · " + (error.message ?: "I/O error")
        } catch (error: Exception) {
            if (descriptor != null) terminalState = "Invalid accessory message · " + (error.message ?: "parse error")
        } finally {
            if (descriptor != null) close()
            terminalState?.let(onState)
        }
    }

    @Throws(IOException::class)
    private fun readFully(stream: FileInputStream, target: ByteArray) {
        var offset = 0
        while (offset < target.size) {
            val count = stream.read(target, offset, target.size - offset)
            if (count < 0) throw EOFException("Accessory disconnected")
            if (count == 0) continue
            offset += count
        }
    }

    override fun close() {
        var closeWarning: String? = null
        synchronized(writeLock) {
            val pfd = descriptor
            descriptor = null
            input = null
            output = null
            reader?.shutdownNow()
            reader = null
            try {
                pfd?.close()
            } catch (error: IOException) {
                closeWarning = error.message ?: "I/O error"
            }
        }
        if (closeWarning != null) onState("Accessory close warning · " + closeWarning)
        onState("Accessory channel closed")
    }
}
