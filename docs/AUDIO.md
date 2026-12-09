# Audio de NEXUS : PROTOCOLO IRIS

NEXUS es un proyecto académico sin fines comerciales.

El respaldo con audio usa `Windows.Media.Playback.MediaPlayer` y necesita los componentes multimedia de Windows. La edición oficial conserva la campaña y JARVIS en texto y se ejecuta en silencio.

## Créditos y condiciones de uso

Las voces de JARVIS se generaron con ElevenLabs y las pistas musicales con Eleven Music. [ElevenLabs](https://elevenlabs.io/) · [Eleven Music](https://elevenlabs.io/music)

Los recursos sonoros se rigen por sus propias condiciones de uso y no quedan cubiertos automáticamente por la licencia del código fuente. Los permisos para redistribuir los archivos MP3 siguen pendientes de confirmación.

## Edición oficial y respaldo

En `version-enhanced`, la compilación de desarrollo habilita el reproductor de música, efectos y voces de JARVIS. El árbol público carece de archivos MP3 y el juego funciona en silencio cuando faltan. La distribución con los recursos de ElevenLabs y Eleven Music sigue pendiente de confirmar los permisos de redistribución. El instalador continúa seleccionando el perfil silencioso.

La compilación oficial usa `NexusAudioEnabled=false` por defecto. Excluye el reproductor nativo y evita iniciar temporizadores de audio o leer y guardar preferencias de volumen. Configuración conserva la opción de pantalla completa. El instalador fuerza este perfil y comprueba que el paquete no contenga MP3.

La rama local `backup/audio-system` conserva el juego actualizado con los 46 MP3 y el reproductor habilitado. Usa una salida separada para evitar residuos entre ediciones. Con el árbol de trabajo limpio, puedes recuperar y probar la copia completa así:

```powershell
git switch backup/audio-system
dotnet build Nexus.slnx --artifacts-path artifacts/verificacion-audio
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj --artifacts-path artifacts/verificacion-audio -- --audio-real
```

Este respaldo es material de desarrollo. Una rama pública puede exponer los archivos a descargas directas, aunque los paquetes y los ZIP de código fuente los excluyan. Los MP3 retirados del árbol oficial siguen en commits públicos anteriores. Hasta confirmar los permisos, conserva la copia completa localmente o en almacenamiento privado con acceso restringido.

## Recursos

| Carpeta | Archivos y uso |
|---|---|
| `Music/` | `menu_theme.mp3`, `exploration_theme.mp3`, `combat_theme.mp3` y `guardian_theme.mp3` se reproducen en bucle. `ending_theme.mp3` suena una vez al entrar en el desenlace. |
| `SFX/` | `startup.mp3`, `button_click.mp3` y `footstep.mp3` comparten un canal. Los pasos solo se activan con movimientos válidos y tienen un intervalo mínimo. |
| `JARVIS/` | Cada nombre coincide con un ID de [jarvis_dialogos.json](../pacot_codex/02_Narrativa/jarvis_dialogos.json). Los 38 audios disponibles tienen `voz_pendiente: false`. `JARVIS_S18_FINAL_SENAL` y `JARVIS_S18_FINAL` permanecerán exclusivamente en texto por decisión definitiva del proyecto. |

El cambio de contexto musical usa fundidos. Durante la lectura, el reproductor de combate queda pausado y silenciado, la exploración ocupa el canal audible y la voz y los efectos se detienen. Al cerrar el documento se reanuda la misma pista de combate desde su posición anterior. JARVIS usa una cola de una voz audible a la vez. Con la voz en cero se descartan la voz activa y la cola, y la música recupera su volumen.

Los volúmenes se guardan al pulsar **APLICAR** en `%LOCALAPPDATA%\NexusIris\audio.json`. Si el archivo falta, está incompleto o contiene niveles inválidos, se usan 70 para música, 90 para efectos y 100 para voz.

## Mantenimiento

- Comprueba el contenido de cada nueva voz contra su diálogo antes de nombrarla. Usa un único sufijo `.mp3` y conserva el ID oficial.
- Usa el inventario de recursos para comprobar que el archivo llega a la salida. Si un MP3 no abre o falla durante la reproducción, se descarta y queda en silencio durante esa ejecución. Tras corregir el archivo, reinicia el juego.
- Conserva las grabaciones originales. El catálogo identifica la disponibilidad de voz, y los documentos se muestran sin locución.

## Pruebas

La [suite oficial](../README.md#verificación-de-la-campaña) verifica que la salida esté libre de MP3 y que la interfaz no muestre controles de volumen. También comprueba con clips simulados las preferencias y la política de audio. Estas pruebas no necesitan altavoces.

Para verificar la reproducción con MediaPlayer en un equipo Windows con audio, ejecuta desde la rama de respaldo:

```powershell
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj -- --audio-real
```

El modo opcional comprueba que el reloj de reproducción avance en cada pista, una voz y un efecto. La revisión auditiva se realiza en el juego. Comprueba que el volumen de la música se recupere al silenciar JARVIS, que el combate vuelva a la misma posición tras releer un documento y que los dos diálogos finales sin voz permitan avanzar.
