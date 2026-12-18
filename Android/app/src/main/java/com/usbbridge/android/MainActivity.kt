package com.usbbridge.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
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

private val Bg = Color(0xFF0B0D12)
private val Panel = Color(0xFF151923)
private val Accent = Color(0xFF8B7CFF)
private val Muted = Color(0xFF9299AA)

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent { MaterialTheme(colorScheme = darkColorScheme(primary = Accent, background = Bg, surface = Panel)) { BridgeHome() } }
    }
}

@Composable
private fun BridgeHome() {
    var connected by remember { mutableStateOf(false) }
    var tab by remember { mutableStateOf(0) }
    Surface(Modifier.fillMaxSize(), color = Bg) {
        Column(Modifier.fillMaxSize().padding(22.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text("USB BRIDGE", color = Color.White, fontSize = 23.sp, fontWeight = FontWeight.Black, letterSpacing = 2.sp)
                    Text("GAMING INPUT SYSTEM", color = Muted, fontSize = 10.sp, letterSpacing = 2.sp)
                }
                Surface(shape = RoundedCornerShape(50), color = if (connected) Color(0xFF163C32) else Color(0xFF332B20)) {
                    Text(if (connected) "● CONNECTED" else "● NOT CONNECTED", Modifier.padding(horizontal = 12.dp, vertical = 8.dp), color = if (connected) Color(0xFF61E6B1) else Color(0xFFFFC078), fontSize = 10.sp, fontWeight = FontWeight.Bold)
                }
            }
            Surface(color = Panel, shape = RoundedCornerShape(22.dp)) {
                Column(Modifier.fillMaxWidth().padding(20.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("DEVICE", color = Muted, fontSize = 11.sp, letterSpacing = 2.sp)
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Icon(Icons.Default.Smartphone, null, tint = Accent, modifier = Modifier.size(38.dp))
                        Spacer(Modifier.width(12.dp))
                        Column(Modifier.weight(1f)) {
                            Text("Android device", color = Color.White, fontWeight = FontWeight.SemiBold)
                            Text("Connect your phone via USB", color = Muted, fontSize = 12.sp)
                        }
                    }
                    Button(onClick = { connected = !connected }, modifier = Modifier.fillMaxWidth(), shape = RoundedCornerShape(13.dp)) {
                        Icon(if (connected) Icons.Default.LinkOff else Icons.Default.Usb, null)
                        Spacer(Modifier.width(8.dp)); Text(if (connected) "DISCONNECT" else "START CONNECTION")
                    }
                    Text("Demo UI only — USB transport is not wired yet.", color = Muted, fontSize = 11.sp)
                }
            }
            Text("INPUT MODULES", color = Muted, fontSize = 11.sp, letterSpacing = 2.sp)
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                ModuleCard("MOUSE", "Relative motion · Buttons", Icons.Default.Mouse, Modifier.weight(1f))
                ModuleCard("KEYBOARD", "Key mapping · Shortcuts", Icons.Default.Keyboard, Modifier.weight(1f))
            }
            Surface(color = Panel, shape = RoundedCornerShape(18.dp)) {
                Column(Modifier.fillMaxWidth().padding(18.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("QUICK DIAGNOSTICS", color = Color.White, fontWeight = FontWeight.Bold)
                    Text("Input event monitor will appear here after transport is implemented.", color = Muted, fontSize = 12.sp)
                    LinearProgressIndicator(progress = { 0f }, modifier = Modifier.fillMaxWidth(), color = Accent, trackColor = Color(0xFF292E3A))
                }
            }
            Spacer(Modifier.weight(1f))
            NavigationBar(containerColor = Panel) {
                NavigationBarItem(selected = tab == 0, onClick = { tab = 0 }, icon = { Icon(Icons.Default.SportsEsports, null) }, label = { Text("Gaming") })
                NavigationBarItem(selected = tab == 1, onClick = { tab = 1 }, icon = { Icon(Icons.Default.Tune, null) }, label = { Text("Profiles") })
                NavigationBarItem(selected = tab == 2, onClick = { tab = 2 }, icon = { Icon(Icons.Default.Settings, null) }, label = { Text("Settings") })
            }
        }
    }
}

@Composable
private fun ModuleCard(title: String, subtitle: String, icon: androidx.compose.ui.graphics.vector.ImageVector, modifier: Modifier = Modifier) {
    Surface(modifier, color = Panel, shape = RoundedCornerShape(18.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Icon(icon, null, tint = Accent, modifier = Modifier.size(25.dp))
            Text(title, color = Color.White, fontWeight = FontWeight.Bold, fontSize = 13.sp)
            Text(subtitle, color = Muted, fontSize = 10.sp, lineHeight = 14.sp)
        }
    }
}
