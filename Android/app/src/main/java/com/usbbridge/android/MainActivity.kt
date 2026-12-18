package com.usbbridge.android

import android.content.Intent
import android.hardware.usb.UsbManager
import android.os.Bundle
import android.view.InputDevice
import android.view.KeyEvent
import android.view.MotionEvent
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

private val Bg = Color(0xFF090B10)
private val Panel = Color(0xFF141923)
private val Panel2 = Color(0xFF1B2230)
private val Accent = Color(0xFF8B7CFF)
private val Green = Color(0xFF50D6A0)
private val Muted = Color(0xFF929BAD)

data class InputLog(val time: String, val label: String, val detail: String)

class MainActivity : ComponentActivity() {
    private val logs = mutableStateListOf<InputLog>()
    private var pointerCaptured by mutableStateOf(false)
    private var lastInput by mutableStateOf("Waiting for input")
    private var usbStatus by mutableStateOf("No USB accessory connected")
    private var usbConnected by mutableStateOf(false)
    private var remoteCursorX by mutableStateOf(0.5f)
    private var remoteCursorY by mutableStateOf(0.5f)
    private var remoteTypedText by mutableStateOf("")
    private val remotePressedKeys = mutableStateListOf<String>()
    private var remoteMouseButtons by mutableStateOf(0)
    private lateinit var accessoryTransport: UsbAccessoryTransport
    private val clock = SimpleDateFormat("HH:mm:ss", Locale.getDefault())

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = android.graphics.Color.rgb(9, 11, 16)
        window.navigationBarColor = android.graphics.Color.rgb(9, 11, 16)
        accessoryTransport = UsbAccessoryTransport(this,
            onState = { state -> runOnUiThread {
                usbStatus = state
                usbConnected = state.startsWith("Accessory channel opened")
                addLog("USB", state)
            } },
            onMessage = { message -> runOnUiThread {
                applyRemoteInput(message)
                addLog("USB RX", describeIncomingMessage(message))
            } }
        )
        setContent {
            MaterialTheme(colorScheme = darkColorScheme(primary = Accent, background = Bg, surface = Panel, onBackground = Color.White, onSurface = Color.White)) {
                BridgeHome(logs, pointerCaptured, lastInput, usbStatus, usbConnected,\n                    remoteCursorX, remoteCursorY, remoteTypedText, remotePressedKeys.toList(), remoteMouseButtons,
                    onUsbConnect = { accessoryTransport.connect() },
                    onUsbDisconnect = { accessoryTransport.close() },
                    onCapture = { enabled ->
                        if (enabled) {
                            window.decorView.requestFocus()
                            window.decorView.requestPointerCapture()
                        } else window.decorView.releasePointerCapture()
                    },
                    onClear = { logs.clear(); lastInput = "Waiting for input" })
            }
        }
        if (intent?.action == UsbManager.ACTION_USB_ACCESSORY_ATTACHED) {
            accessoryTransport.connect()
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        if (intent.action == UsbManager.ACTION_USB_ACCESSORY_ATTACHED) {
            accessoryTransport.connect()
        }
    }

    override fun onDestroy() {
        if (::accessoryTransport.isInitialized) accessoryTransport.close()
        super.onDestroy()
    }

    override fun onPause() {
        if (pointerCaptured) window.decorView.releasePointerCapture()
        super.onPause()
    }

    override fun onPointerCaptureChanged(hasCapture: Boolean) {
        super.onPointerCaptureChanged(hasCapture)
        pointerCaptured = hasCapture
        addLog("MOUSE", if (hasCapture) "Relative pointer capture enabled" else "Pointer capture released")
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (event.keyCode == KeyEvent.KEYCODE_ESCAPE && event.action == KeyEvent.ACTION_DOWN && pointerCaptured) {
            window.decorView.releasePointerCapture()
            return true
        }
        if (event.action == KeyEvent.ACTION_DOWN && event.repeatCount == 0) {
            addLog("KEY DOWN", KeyEvent.keyCodeToString(event.keyCode).removePrefix("KEYCODE_"))
        } else if (event.action == KeyEvent.ACTION_UP) {
            addLog("KEY UP", KeyEvent.keyCodeToString(event.keyCode).removePrefix("KEYCODE_"))
        }
        return super.dispatchKeyEvent(event)
    }

    override fun dispatchGenericMotionEvent(event: MotionEvent): Boolean {
        if (event.source and InputDevice.SOURCE_MOUSE == InputDevice.SOURCE_MOUSE ||
            event.source and InputDevice.SOURCE_MOUSE_RELATIVE == InputDevice.SOURCE_MOUSE_RELATIVE) {
            val dx = event.getAxisValue(MotionEvent.AXIS_RELATIVE_X)
            val dy = event.getAxisValue(MotionEvent.AXIS_RELATIVE_Y)
            if (dx != 0f || dy != 0f) addLog("MOUSE MOVE", "dX ${"%.1f".format(dx)} · dY ${"%.1f".format(dy)}")
            if (event.action == MotionEvent.ACTION_BUTTON_PRESS || event.action == MotionEvent.ACTION_BUTTON_RELEASE) {
                addLog("MOUSE BUTTON", "buttons=${event.buttonState}")
            }
        }
        return super.dispatchGenericMotionEvent(event)
    }


    /**
     * Executes received input inside this companion app's own test surface.
     * Android does not permit a normal app to inject arbitrary input into other apps.
     */
    private fun applyRemoteInput(message: org.json.JSONObject) {
        val payload = message.optJSONObject("payload") ?: org.json.JSONObject()
        when (message.optString("type")) {
            "mouse_move" -> {
                remoteCursorX = (remoteCursorX + payload.optDouble("deltaX", 0.0).toFloat() / 900f).coerceIn(0.02f, 0.98f)
                remoteCursorY = (remoteCursorY + payload.optDouble("deltaY", 0.0).toFloat() / 1400f).coerceIn(0.02f, 0.98f)
            }
            "mouse_button" -> {
                val bit = when (payload.optInt("button")) { 1 -> 1; 2 -> 2; 3 -> 4; else -> 0 }
                remoteMouseButtons = if (payload.optBoolean("isDown")) remoteMouseButtons or bit else remoteMouseButtons and bit.inv()
            }
            "key" -> {
                val key = payload.optString("key", "UNKNOWN")
                val down = payload.optBoolean("isDown")
                if (down) {
                    if (!remotePressedKeys.contains(key)) remotePressedKeys.add(key)
                    when {
                        key.length == 1 && key[0].isLetterOrDigit() -> if (remoteTypedText.length < 500) remoteTypedText += key
                        key == "SPACE" -> if (remoteTypedText.length < 500) remoteTypedText += " "
                        key == "BACKSPACE" -> if (remoteTypedText.isNotEmpty()) remoteTypedText = remoteTypedText.dropLast(1)
                        key == "ENTER" -> if (remoteTypedText.length < 500) remoteTypedText += "\n"
                    }
                } else remotePressedKeys.remove(key)
            }
            "release_all" -> {
                remotePressedKeys.clear()
                remoteMouseButtons = 0
            }
        }
    }

    private fun describeIncomingMessage(message: org.json.JSONObject): String {
        val type = message.optString("type", "message")
        val payload = message.optJSONObject("payload") ?: org.json.JSONObject()
        return when (type) {
            "key" -> "${payload.optString("key", "UNKNOWN")} ${if (payload.optBoolean("isDown")) "DOWN" else "UP"}"
            "mouse_move" -> "dX ${payload.optDouble("deltaX", 0.0)} · dY ${payload.optDouble("deltaY", 0.0)}"
            "mouse_button" -> "button ${payload.optInt("button")} ${if (payload.optBoolean("isDown")) "DOWN" else "UP"}"
            "mouse_wheel" -> "wheel ${payload.optDouble("delta", 0.0)}"
            "release_all" -> "release all input states"
            "hello_ack" -> "Windows host acknowledged · ${payload.optString("platform", "windows")}"
            "pong" -> "host response received"
            else -> type
        }
    }

    private fun addLog(label: String, detail: String) {
        lastInput = "$label · $detail"
        logs.add(0, InputLog(clock.format(Date()), label, detail))
        if (logs.size > 40) logs.removeAt(logs.lastIndex)
    }
}

@Composable
private fun BridgeHome(logs: List<InputLog>, pointerCaptured: Boolean, lastInput: String, usbStatus: String, usbConnected: Boolean, remoteCursorX: Float, remoteCursorY: Float, remoteTypedText: String, remotePressedKeys: List<String>, remoteMouseButtons: Int, onUsbConnect: () -> Unit, onUsbDisconnect: () -> Unit, onCapture: (Boolean) -> Unit, onClear: () -> Unit) {
    Surface(Modifier.fillMaxSize(), color = Bg) {
        Column(Modifier.fillMaxSize().padding(horizontal = 20.dp, vertical = 18.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.size(42.dp).background(Accent.copy(alpha = .16f), RoundedCornerShape(14.dp)), contentAlignment = Alignment.Center) {
                    Icon(Icons.Default.Cable, null, tint = Accent, modifier = Modifier.size(23.dp))
                }
                Spacer(Modifier.width(12.dp))
                Column(Modifier.weight(1f)) {
                    Text("USB BRIDGE", color = Color.White, fontSize = 21.sp, fontWeight = FontWeight.Black, letterSpacing = 1.8.sp)
                    Text("GAMING INPUT LAB", color = Muted, fontSize = 9.sp, letterSpacing = 2.sp)
                }
                Surface(color = if (pointerCaptured) Green.copy(.13f) else Panel2, shape = CircleShape) {
                    Row(Modifier.padding(horizontal = 11.dp, vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                        Box(Modifier.size(7.dp).background(if (pointerCaptured) Green else Muted, CircleShape))
                        Spacer(Modifier.width(7.dp))
                        Text(if (pointerCaptured) "CAPTURED" else "READY", color = if (pointerCaptured) Green else Muted, fontSize = 9.sp, fontWeight = FontWeight.Bold)
                    }
                }
            }
            Spacer(Modifier.height(14.dp))
            Surface(color = Panel, shape = RoundedCornerShape(18.dp)) {
                Row(Modifier.fillMaxWidth().padding(horizontal = 15.dp, vertical = 12.dp), verticalAlignment = Alignment.CenterVertically) {
                    Icon(Icons.Default.Cable, null, tint = if (usbConnected) Green else Accent, modifier = Modifier.size(22.dp))
                    Spacer(Modifier.width(10.dp))
                    Column(Modifier.weight(1f)) {
                        Text("USB ACCESSORY LINK", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 10.sp)
                        Text(usbStatus, color = Muted, fontSize = 9.sp, maxLines = 2)
                    }
                    Button(onClick = { if (usbConnected) onUsbDisconnect() else onUsbConnect() },
                        colors = ButtonDefaults.buttonColors(containerColor = if (usbConnected) Panel2 else Accent),
                        contentPadding = PaddingValues(horizontal = 12.dp, vertical = 8.dp)) {
                        Text(if (usbConnected) "DISCONNECT" else "SCAN", fontSize = 9.sp)
                    }
                }
            }
            Spacer(Modifier.height(18.dp))
            Text("INPUT TEST BENCH", color = Muted, fontSize = 10.sp, letterSpacing = 2.sp, fontWeight = FontWeight.Bold)
            Spacer(Modifier.height(10.dp))
            Surface(color = Panel, shape = RoundedCornerShape(22.dp)) {
                Column(Modifier.fillMaxWidth().padding(18.dp), verticalArrangement = Arrangement.spacedBy(13.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Default.Mouse, null, tint = Accent, modifier = Modifier.size(25.dp))
                        Spacer(Modifier.width(10.dp))
                        Column(Modifier.weight(1f)) {
                            Text("Relative mouse capture", color = Color.White, fontWeight = FontWeight.SemiBold)
                            Text("Hides the pointer while testing relative motion", color = Muted, fontSize = 11.sp)
                        }
                    }
                    Button(onClick = { onCapture(!pointerCaptured) }, modifier = Modifier.fillMaxWidth(), shape = RoundedCornerShape(13.dp), colors = ButtonDefaults.buttonColors(containerColor = if (pointerCaptured) Color(0xFF343B4B) else Accent)) {
                        Icon(if (pointerCaptured) Icons.Default.Mouse else Icons.Default.GpsFixed, null)
                        Spacer(Modifier.width(8.dp))
                        Text(if (pointerCaptured) "RELEASE MOUSE" else "CAPTURE MOUSE")
                    }
                    Text("Move a physical mouse after capture. Press Escape to release.", color = Muted, fontSize = 10.sp, lineHeight = 15.sp)
                }
            }
            Spacer(Modifier.height(12.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                MetricCard("KEYBOARD", "Live key events", Icons.Default.Keyboard, Modifier.weight(1f))
                MetricCard("MOUSE", "Relative movement", Icons.Default.Mouse, Modifier.weight(1f))
            }
            Spacer(Modifier.height(18.dp))
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text("LIVE EVENT LOG", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 12.sp, letterSpacing = 1.sp)
                    Text(lastInput, color = Muted, fontSize = 10.sp, maxLines = 1)
                }
                TextButton(onClick = onClear) { Text("CLEAR", color = Accent, fontSize = 10.sp) }
            }
            Surface(Modifier.weight(1f).fillMaxWidth(), color = Panel, shape = RoundedCornerShape(18.dp)) {
                if (logs.isEmpty()) {
                    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.Center) {
                        Icon(Icons.Default.Sensors, null, tint = Muted, modifier = Modifier.size(30.dp))
                        Spacer(Modifier.height(8.dp))
                        Text("No input events yet", color = Muted, fontSize = 12.sp)
                        Text("Press a key or move the mouse", color = Muted.copy(.7f), fontSize = 10.sp)
                    }
                } else {
                    LazyColumn(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        items(logs) { item ->
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                Text(item.time, color = Muted, fontSize = 9.sp)
                                Spacer(Modifier.width(9.dp))
                                Text(item.label, color = Accent, fontSize = 9.sp, fontWeight = FontWeight.Bold, modifier = Modifier.width(88.dp))
                                Text(item.detail, color = Color.White, fontSize = 10.sp, maxLines = 1)
                            }
                        }
                    }
                }
            }
            Spacer(Modifier.height(10.dp))
            Text("AOA RECEIVER READY · WINDOWS USB HOST BACKEND PENDING", color = Muted.copy(.65f), fontSize = 8.sp, letterSpacing = 1.sp, modifier = Modifier.align(Alignment.CenterHorizontally))
        }
    }
}

@Composable
private fun MetricCard(title: String, subtitle: String, icon: androidx.compose.ui.graphics.vector.ImageVector, modifier: Modifier = Modifier) {
    Surface(modifier, color = Panel, shape = RoundedCornerShape(16.dp)) {
        Row(Modifier.padding(14.dp), verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, null, tint = Accent, modifier = Modifier.size(22.dp))
            Spacer(Modifier.width(9.dp))
            Column {
                Text(title, color = Color.White, fontWeight = FontWeight.Bold, fontSize = 10.sp)
                Text(subtitle, color = Muted, fontSize = 9.sp)
            }
        }
    }
}
