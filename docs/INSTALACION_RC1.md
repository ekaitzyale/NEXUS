# NEXUS — PROTOCOLO IRIS v1.0.0-rc.1

NEXUS es un videojuego académico sin fines comerciales. Esta candidata portátil incluye las cuatro fases, las 18 salas y los diálogos en texto. El paquete funciona en silencio porque los permisos de redistribución de los MP3 siguen pendientes.

## Requisitos

- Windows 10 x64, versión 2004 (compilación 19041) o posterior, o Windows 11 x64.
- [.NET 10 Desktop Runtime para Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Para jugar no se necesita el SDK ni Visual Studio.
- [SQL Server Express](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) local, con la instancia con nombre `SQLEXPRESS` iniciada y autenticación de Windows.
- SQL Server Management Studio o [sqlcmd de ODBC](https://learn.microsoft.com/en-us/sql/tools/sqlcmd/sqlcmd-download-install) para inicializar la base.

## Instalación y primer inicio

1. Extrae todo el ZIP en una carpeta local. Mantén juntos el ejecutable y sus archivos auxiliares.
2. En SQL Server Management Studio, conéctate a `.\SQLEXPRESS` mediante autenticación de Windows y ejecuta el archivo `01-inicializar.sql` del paquete. Alternativamente, abre PowerShell en la carpeta extraída y ejecuta:

   ```powershell
   sqlcmd -S 'lpc:.\SQLEXPRESS' -E -C -b -i .\01-inicializar.sql
   ```

   La cuenta de inicialización debe poder crear la base `NexusIris` y su tabla. El script conserva las partidas existentes. La cuenta que ejecuta el juego necesita permisos de lectura, inserción, actualización y eliminación sobre `dbo.Partida`.
3. Ejecuta `WindowsForms.exe`. Tras la pantalla de carga, elige **NUEVA PARTIDA** e introduce un nombre. Para recuperar un guardado, abre **CONTINUAR**.

Si usas otra instancia, define `NEXUS_SQL_CONNECTION` antes de iniciar el juego. Usa autenticación de Windows y evita compartir cadenas que contengan credenciales. La configuración local predeterminada usa memoria compartida. Un servidor remoto necesita su propia configuración de red, permisos y TLS con certificado válido.

## Controles

| Acción | Control |
|---|---|
| Explorar | Flechas o WASD |
| Interactuar con terminales, objetos y puertas | E |
| Consultar el inventario | I o **INVENTARIO** |
| Combatir | Selecciona acciones hasta gastar los PA y pulsa **FINALIZAR TURNO** |
| Resolver circuitos | Haz clic para girar las piezas y conecta la entrada verde con la salida naranja |
| Guardar | **PAUSA** → **GUARDAR PARTIDA** |

## Limitaciones

- La candidata portátil se entrega sin audio. Las voces de JARVIS se generaron con ElevenLabs y la música con Eleven Music. Los recursos sonoros tienen condiciones propias y la licencia del código fuente no los cubre automáticamente. Los dos últimos diálogos de JARVIS permanecerán exclusivamente en texto. [ElevenLabs](https://elevenlabs.io/) · [Eleven Music](https://elevenlabs.io/music)
- Si aparece **PARTIDA NO DISPONIBLE**, comprueba el servicio de SQL Server, el nombre de la instancia y los permisos de `dbo.Partida`.
- El ejecutable está sin firmar. Si una política de Windows bloquea su ejecución, utiliza un equipo de evaluación autorizado o consulta con su administrador.
