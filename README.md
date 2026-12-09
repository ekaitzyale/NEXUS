# NEXUS : PROTOCOLO IRIS

Videojuego táctico de ciencia ficción para Windows y proyecto académico sin fines comerciales. En 2187, el Cadete sube a la nave IRIS tras treinta días sin comunicación. Con la asistencia de JARVIS, explora 18 salas, recupera los sistemas de la nave e investiga la desaparición de su tripulación.

## RC3 recomendada

`version-enhanced` conserva el sistema de música, efectos y voces de JARVIS del respaldo actualizado. Esta rama se distribuye sin MP3. La distribución con audio está pendiente de confirmar los permisos de redistribución de ElevenLabs y Eleven Music. La edición oficial silenciosa se distribuye desde `main`. [Detalles del audio](docs/AUDIO.md)

La [pre-release RC3](https://github.com/ekaitzyale/NEXUS/releases/tag/v1.0.0-rc.3) es la edición oficial silenciosa. Incluye el tutorial interactivo, los objetivos dinámicos, la interfaz de combate revisada y cuatro circuitos de dificultad progresiva.

## Instalación en Windows x64

1. Descarga [NEXUS-Setup-v1.0.0-rc.3-win-x64.exe](https://github.com/ekaitzyale/NEXUS/releases/download/v1.0.0-rc.3/NEXUS-Setup-v1.0.0-rc.3-win-x64.exe) y ejecútalo con la cuenta que usará el juego.
2. Confirma la instalación. El instalador incluye .NET 10, busca una instancia SQL local y prepara `NexusIris` y la conexión. Si debe instalar SQL Server Express LocalDB, puede necesitar Internet, autorización de administrador y un reinicio.
3. Abre **NEXUS - PROTOCOLO IRIS** desde el escritorio. Usa **CONTINUAR** para acceder a las partidas de la instancia seleccionada.

Se requiere Windows x64 compatible con .NET 10. El instalador está sin firmar y algunas políticas de Windows pueden bloquearlo. Consulta la [guía de instalación](docs/INSTALADOR.md) para conocer la selección de instancia y cómo conservar el acceso a tus partidas.

## Campaña y controles

| Control | Función |
| --- | --- |
| **WASD / flechas** | Mover al Cadete |
| **E** | Interactuar con un objeto, terminal, panel o puerta al alcance |
| **I / INVENTARIO** | Consultar botiquines, objetos y documentos |
| **F1 / AYUDA** | Consultar las instrucciones tácticas |
| **ENFRENTAR** | Iniciar un combate cuando el Cadete está junto al enemigo |
| **Clic en una pieza** | Girar una pieza del circuito |
| **PAUSA → GUARDAR PARTIDA** | Guardar en exploración o combate |

El tutorial enseña a recoger suministros en Mantenimiento, preparar un turno en Entrenamiento y conectar un circuito en Acceso Principal. Las fases **Señal Perdida**, **Protocolo IRIS** y **Última Transmisión** continúan la investigación. El mapa destaca el siguiente objetivo y distingue los requisitos de salida de las interacciones opcionales.

### Combate y JARVIS

- Cada turno empieza con **3 PA básicos**. Atacar, defender, reservar y usar un botiquín cuestan **1 PA**. Asigna todos los puntos antes de finalizar. El máximo es **10 PA**, incluidas las acciones ya programadas.
- **ATACAR** inflige 20 HP si el rival no bloquea. **DEFENDER** puede bloquear un ataque. **RESERVAR** añade 1 PA al próximo turno. **DESHACER** retira la última acción y devuelve su PA.
- Cada carga de **JARVIS** añade 1 PA al turno actual. La selección se puede cancelar antes de confirmar. Una partida nueva empieza con **6 cargas**, consume exactamente **1** en el tutorial y entra en Fase 1 con **5**. A partir de ahí, el uso es opcional.

### Inventario, circuitos y partidas

- Puedes llevar **5 botiquines**. En exploración, **USAR** recupera hasta **30 HP** sin gastar PA. En combate, **USAR KIT** cuesta 1 PA y cura al resolver, antes del daño rival. Los documentos descubiertos se pueden releer desde el inventario.
- Las salas **03, 06, 10 y 14** tienen circuitos 5×5 distintos y fijos. Gira las piezas hasta unir la entrada y la salida. La dificultad aumenta a lo largo de la campaña.
- El juego guarda en SQL Server. **CONTINUAR** recupera la sala, el inventario y, cuando corresponde, el turno de combate. También hay guardado automático al completar una fase o la misión.

## Capturas de referencia

Las capturas siguientes proceden del Engineering Review. Documentan una versión anterior a la revisión visual de RC3.

| Menú principal | Combate |
| --- | --- |
| ![Menú del Engineering Review](docs/evidencias/engineering-review/01-menu-principal.png) | ![Combate del Engineering Review](docs/evidencias/engineering-review/02-combate.png) |

## Desarrollo y pruebas

La solución reúne el juego en **C# / .NET 10 / Windows Forms**, el proyecto histórico de consola y la suite de pruebas. Los diálogos, salas y documentos se incorporan como recursos JSON. La persistencia usa **SQL Server** y `Microsoft.Data.SqlClient`.

Para editar y compilar, instala el SDK de .NET 10 y abre `Nexus.slnx`. El proyecto de inicio es **WindowsForms**. La [arquitectura](docs/ARQUITECTURA.md) describe las conexiones de desarrollo y el [índice de documentación](docs/README.md) conserva el material técnico y académico.


## Verificación de la campaña

```powershell
dotnet build Nexus.slnx
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj
```

La solución incluye el ejecutor de pruebas. Sin `NEXUS_TEST_SQL_CONNECTION`, se verifican las reglas de combate, los recursos narrativos, el audio simulado y los cuatro circuitos fijos y la carga única del tutorial. Para ejecutar también las pruebas SQL y el recorrido WinForms de las salas 01–18, usa una base exclusiva recién creada. El nombre debe empezar por `NexusIrisTest_` y terminar en un identificador alfanumérico. El ejecutor rechaza `NexusIris` y otras conexiones no autorizadas antes de conectarse.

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

La suite crea y elimina sus propias partidas. Puedes eliminar la base temporal que acabas de crear al terminar. El argumento `--silent` verifica que la salida de pruebas esté libre de MP3 y ejecuta el juego en ese entorno. Para guardar capturas del recorrido, configura `NEXUS_TEST_CAPTURES` con una carpeta de salida.


## Edición silenciosa y créditos

La edición oficial conserva la campaña y los diálogos escritos, funciona sin MP3 y muestra únicamente los ajustes disponibles. La rama local de respaldo conserva **5 pistas, 3 efectos y 38 voces**. Los dos últimos diálogos de JARVIS se mantienen exclusivamente en texto por decisión del proyecto.

Los recursos sonoros tienen sus propias condiciones y la licencia del código fuente no los cubre automáticamente. La redistribución de los MP3 sigue pendiente de confirmación. Las voces se crearon con [ElevenLabs](https://elevenlabs.io/) y la música con [Eleven Music](https://elevenlabs.io/music). Consulta la [documentación de audio](docs/AUDIO.md) para conocer la separación prevista.

## Versiones anteriores

- [RC2](https://github.com/ekaitzyale/NEXUS/releases/tag/v1.0.0-rc.2): candidata disponible con instalador automatizado y distribución sin MP3.
- [RC1](docs/RELEASE_RC1.md): candidata portátil de la entrega académica. Su Release fue retirada y su etiqueta se conserva.
- [v1.0.0](https://github.com/ekaitzyale/NEXUS/releases/tag/v1.0.0): publicación histórica.
