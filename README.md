# NEXUS — PROTOCOLO IRIS

Juego de escritorio en C# con .NET 10, Windows Forms y SQL Server. La campaña consta de cuatro fases y 18 salas.

NEXUS es un proyecto académico sin fines comerciales.

## Instalar NEXUS en Windows x64

1. Descarga y abre `NEXUS-Setup-win-x64.exe` desde la [página de publicaciones](https://github.com/ekaitzyale/NEXUS/releases).
2. Confirma la instalación. El instalador incluye .NET y prepara automáticamente la conexión y la base de datos `NexusIris`. Si necesita instalar SQL Server Express LocalDB, necesitarás Internet y autorización de administrador.
3. Abre **NEXUS - PROTOCOLO IRIS** con el acceso directo del escritorio. Usa **CONTINUAR** para abrir las partidas disponibles en la instancia seleccionada.

El instalador conserva las bases y partidas existentes. La distribución funciona en silencio mientras se confirman los permisos de los MP3. El ejecutable está sin firmar y puede estar bloqueado por las políticas de algunos equipos. Consulta la [guía del instalador](docs/INSTALADOR.md) para conocer los requisitos y las limitaciones.

## Candidata RC1 para evaluación

La [guía de instalación de la RC1](docs/INSTALACION_RC1.md) explica cómo ejecutar el paquete portátil de Windows x64 con .NET 10 Desktop Runtime y SQL Server Express. El paquete candidato conserva los diálogos en pantalla y se distribuye sin MP3 mientras se confirman sus permisos. Para compilar el paquete desde el código y revisar las pruebas y las notas de publicación, consulta la [preparación de RC1](docs/RELEASE_RC1.md).

## Compilar y ejecutar desde el código fuente

1. Instala el SDK de .NET 10 y SQL Server. Para trabajar en Visual Studio, habilita la carga de trabajo **Desarrollo de escritorio de .NET** en una versión compatible con .NET 10.
2. Ejecuta [el script de inicialización](sql/01-inicializar.sql) con una cuenta que pueda crear la base de datos. En SSMS se puede abrir y ejecutar como script. Con SQL Server Express local y autenticación de Windows también puedes usar:

   ```powershell
   sqlcmd -S 'lpc:.\SQLEXPRESS' -E -C -b -i sql/01-inicializar.sql
   ```

3. Abre `Nexus.slnx` y selecciona **WindowsForms** como proyecto de inicio, o ejecuta:

   ```powershell
   dotnet run --project WindowsForms/WindowsForms.csproj
   ```

La conexión predeterminada utiliza la instancia local `SQLEXPRESS` por memoria compartida y la autenticación de Windows. Para otra instancia, configura la variable de entorno `NEXUS_SQL_CONNECTION` antes de iniciar el juego. La cuenta del juego necesita permisos de lectura, inserción, actualización y eliminación sobre `dbo.Partida`. Mantén las credenciales fuera del repositorio.

El proyecto original de consola sigue disponible en `Nexus.csproj` y mantiene su sesión solo en memoria. Los cuatro JSON del paquete se incorporan al ejecutable de Windows Forms durante la compilación.

## Fase 0

- Muévete con WASD o las flechas e interactúa con E. Para leer la orden de mantenimiento, acércate al terminal de la Sala 01.
- En Entrenamiento, acércate al robot y pulsa **ENFRENTAR**. Confirma al menos una carga de JARVIS antes de finalizar un turno. Revisa el resultado y pulsa **CONTINUAR**.
- Restablece el circuito de la Sala 03 y sal por la puerta para completar la fase.
- Usa **GUARDAR PARTIDA** en la pausa. **CONTINUAR** en el menú abre los guardados. También se guarda al completar la fase.

## Inventario y puntos de acción

- Durante la exploración y el combate, pulsa **I** o **INVENTARIO** para consultar botiquines, objetos de misión y documentos encontrados. Pulsa **I** de nuevo o selecciona **CERRAR** para regresar.
- La primera lectura de cada documento ocurre en su terminal. Después puedes volver a leerlo desde el inventario, sin narración.
- Puedes llevar hasta cinco botiquines. En exploración, selecciónalos en el inventario y pulsa **USAR** para recuperar hasta 30 HP sin gastar PA. En combate el inventario es de consulta y la acción **USAR KIT** cuesta 1 PA.
- **PAUSA** permite guardar también durante el combate. Al cargar, se restaura el turno guardado. Si cierras el juego, la confirmación advierte de la pérdida de progreso solo cuando hay cambios pendientes.
- El Cadete comienza cada turno con 3 PA básicos. Cada acción **RESERVAR** aporta +1 PA al siguiente turno y cada carga de JARVIS aporta +1 PA al actual. El total del turno está limitado a 10 PA. Los PA asignados a acciones todavía cuentan para el límite hasta que se resuelva el turno.

## Fase 1 — Señal Perdida

- Desde la pantalla de fase completada del Tutorial, selecciona **CONTINUAR** e inicia **SEÑAL PERDIDA**. Se conservan la salud, los botiquines y las cargas de JARVIS.
- Recorre Corredor Central, Enfermería, Sala Eléctrica y Comunicaciones. Derriba las unidades de las salas 04 y 06, recoge el botiquín de la sala 05 y restablece el circuito de la sala 06.
- Lee los documentos opcionales en los terminales de sus salas. En Comunicaciones, recoge el chip de información antes de salir. La fase se guarda al terminar y desbloquea la Fase 2.
- **REINTENTAR** restaura los recursos con los que el Cadete entró en Señal Perdida y conserva el Tutorial completado.

## Fase 2 — Protocolo IRIS

- Completa Señal Perdida y selecciona **CONTINUAR**. La entrada en Seguridad exige el chip de Comunicaciones. Se conserva el inventario y el estado del Cadete.
- Recorre Seguridad, Depósito, Laboratorio A, Laboratorio B, Archivo Científico e Investigación del NÚCLEO ZERO. Pulsa **ENFRENTAR** junto a cada robot. En Laboratorio A, restablece el circuito con **E**.
- Consulta los documentos en sus terminales y vuelve a leerlos desde **INVENTARIO**. En la sala 13, usa **E** junto al equipo de investigación antes de salir.
- El juego guarda al completar Protocolo IRIS y desbloquea Última Transmisión en la selección.

## Fase 3 — Última Transmisión

- En Centro de Control, restablece el circuito con **E**. Desactiva el Generador A y después el Generador B antes de entrar en la cámara de seguridad.
- Hay un botiquín en Centro de Control y otro en Generador B. El robot común de Generador A está fuera del paso principal. En la sala 17, vence a **GUARDIÁN-01** para acceder al Núcleo Central.
- Interactúa con el equipo del Núcleo Central para completar la misión. El juego guarda el desenlace y lo vuelve a mostrar al cargar esa partida.

## Audio

La edición Windows Forms incluye cinco pistas musicales, tres efectos y 38 voces de JARVIS. Por decisión definitiva del proyecto, los dos últimos diálogos de JARVIS permanecerán exclusivamente en texto. Los documentos se leen con música de exploración. Los niveles de **MÚSICA**, **EFECTOS** y **VOZ DE JARVIS** se conservan al seleccionar **APLICAR** en configuración.

Las voces de JARVIS se generaron con ElevenLabs y las pistas musicales con Eleven Music. [ElevenLabs](https://elevenlabs.io/) · [Eleven Music](https://elevenlabs.io/music)

Los recursos sonoros se rigen por sus propias condiciones de uso y no quedan cubiertos automáticamente por la licencia del código fuente. Los permisos para redistribuir los archivos MP3 siguen pendientes de confirmación.

Consulta la [guía de audio](docs/AUDIO.md) para conocer la estructura, el manejo de errores y las comprobaciones de reproducción.

## Verificación de la campaña

```powershell
dotnet build Nexus.slnx
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj
```

La solución incluye el ejecutor de pruebas. Sin `NEXUS_TEST_SQL_CONNECTION`, se verifican las reglas de combate, los recursos narrativos, el audio simulado y 20 circuitos generados. Para ejecutar también las pruebas SQL y el recorrido WinForms de las salas 01–18, usa una base exclusiva recién creada. El nombre debe empezar por `NexusIrisTest_` y terminar en un identificador alfanumérico. El ejecutor rechaza `NexusIris` y otras conexiones no autorizadas antes de conectarse.

Ejemplo en PowerShell con SQL Server Express local, autenticación integrada y `sqlcmd`:

```powershell
$server = 'lpc:.\SQLEXPRESS'
$testDb = 'NexusIrisTest_' + [guid]::NewGuid().ToString('N')
(Get-Content -Raw sql/01-inicializar.sql).Replace('NexusIris', $testDb) |
    sqlcmd -S $server -E -C -b
if ($LASTEXITCODE -ne 0) { throw 'No se pudo inicializar la base de pruebas.' }
$env:NEXUS_TEST_SQL_CONNECTION = "Server=$server;Database=$testDb;Integrated Security=True;Encrypt=Optional;TrustServerCertificate=True"
try {
    dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Falló la suite de pruebas.' }
} finally {
    Remove-Item Env:NEXUS_TEST_SQL_CONNECTION
}
```

La suite crea y elimina sus propias partidas. Puedes eliminar la base temporal que acabas de crear al terminar. Para guardar capturas del recorrido, configura `NEXUS_TEST_CAPTURES` con una carpeta de salida.

## Organización y material académico

- [Índice de documentación](docs/README.md)
- [Arquitectura y estructura del repositorio](docs/ARQUITECTURA.md)
- [Guía de estudio para el examen de Programación](docs/examen/GUIA_ESTUDIO.md)

La rama `feature/audio-system` contiene la implementación de audio. La solución reúne el proyecto original de consola, el juego Windows Forms y las pruebas.
