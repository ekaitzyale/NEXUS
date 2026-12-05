# Audio de NEXUS — PROTOCOLO IRIS

Windows Forms usa `Windows.Media.Playback.MediaPlayer`. El destino es `net10.0-windows10.0.19041.0` y requiere los componentes multimedia de Windows. La compilación y la publicación conservan la estructura de `WindowsForms/Assets/Audio/` en la salida.

| Carpeta | Archivos y uso |
|---|---|
| `Music/` | `menu_theme.mp3`, `exploration_theme.mp3`, `combat_theme.mp3` y `guardian_theme.mp3` se reproducen en bucle. `ending_theme.mp3` suena una vez al entrar en el desenlace. |
| `SFX/` | `startup.mp3`, `button_click.mp3` y `footstep.mp3` comparten un canal. Los pasos solo se activan con movimientos válidos y tienen un intervalo mínimo. |
| `JARVIS/` | Cada nombre coincide con un ID de [jarvis_dialogos.json](../pacot_codex/02_Narrativa/jarvis_dialogos.json). Los 38 audios disponibles tienen `voz_pendiente: false`. `JARVIS_S18_FINAL_SENAL` y `JARVIS_S18_FINAL` siguen en texto. |

El cambio de contexto musical usa fundidos. Durante la lectura, el reproductor de combate queda pausado y silenciado, la exploración ocupa el canal audible y la voz y los efectos se detienen. Al cerrar el documento se reanuda la misma pista de combate desde su posición anterior. JARVIS usa una cola de una voz audible a la vez. Con la voz en cero se descartan la voz activa y la cola, y la música recupera su volumen.

Los volúmenes se guardan al pulsar **APLICAR** en `%LOCALAPPDATA%\NexusIris\audio.json`. Si el archivo falta, está incompleto o contiene niveles inválidos, se usan 70 para música, 90 para efectos y 100 para voz.

## Mantenimiento

- Comprueba el contenido de cada nueva voz contra su diálogo antes de nombrarla. Usa un único sufijo `.mp3` y conserva el ID oficial.
- Usa el inventario de recursos para comprobar que el archivo llega a la salida. Si un MP3 no abre o falla durante la reproducción, se descarta y queda en silencio durante esa ejecución. Tras corregir el archivo, reinicia el juego.
- Conserva las grabaciones originales. El catálogo identifica la disponibilidad de voz, y los documentos se muestran sin locución.

## Pruebas

La [suite normal](../README.md#verificación-de-la-campaña) comprueba el inventario de archivos, las preferencias y la política de audio con clips simulados. Estas pruebas no necesitan altavoces.

Para verificar la reproducción con MediaPlayer en un equipo Windows con audio, ejecuta:

```powershell
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj -- --audio-real
```

El modo opcional comprueba que el reloj de reproducción avance en cada pista, una voz y un efecto. La revisión auditiva se realiza en el juego. Comprueba que el volumen de la música se recupere al silenciar JARVIS, que el combate vuelva a la misma posición tras releer un documento y que los dos diálogos finales sin voz permitan avanzar.
