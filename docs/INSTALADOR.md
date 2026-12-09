# Instalador de NEXUS : PROTOCOLO IRIS

Descarga [NEXUS-Setup-v1.0.0-rc.3-win-x64.exe](https://github.com/ekaitzyale/NEXUS/releases/download/v1.0.0-rc.3/NEXUS-Setup-v1.0.0-rc.3-win-x64.exe). Requiere Windows x64 compatible con .NET 10 y se ejecuta con la cuenta que jugará. El juego y el instalador incluyen sus entornos .NET. Solo la descarga de SQL Server Express LocalDB en una primera instalación puede requerir Internet y permiso de administrador.

## Instalar y jugar

1. Abre el instalador y confirma la instalación. Si se necesita LocalDB, acepta las condiciones del componente y la solicitud de Windows. Si Windows Installer pide reiniciar, reinicia y vuelve a abrir el instalador.
2. Abre **NEXUS - PROTOCOLO IRIS** desde el acceso directo del escritorio. El archivo del acceso directo usa un guion por compatibilidad con Windows. La aplicación y la descripción del acceso directo nuevo usan el nombre oficial **NEXUS : PROTOCOLO IRIS**. Aparecerán las partidas de la instancia local elegida por el instalador.

El instalador busca las instancias locales registradas, incluida `SQLEXPRESS`, y prefiere una que ya tenga una base `NexusIris` accesible. Si no encuentra una base accesible, prueba las instancias locales que permiten crearla. En equipos sin una instancia utilizable, usa SQL Server Express LocalDB y descarga el MSI de Microsoft si falta. La descarga se valida contra el SHA-256 del MSI oficial verificado. La instalación de LocalDB se eleva por separado y la base se inicializa con la cuenta que jugará. [SQL Server Express LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb)

La aplicación se instala bajo `%LOCALAPPDATA%\Programs\NexusIris`. El instalador configura el servidor local para esa copia y usa autenticación integrada. Las instancias clásicas se prueban con memoria compartida y LocalDB se conecta mediante su instancia automática. Ninguna de estas rutas depende de resolver el nombre de instancia mediante SQL Server Browser.

La inicialización crea la base y la tabla si faltan. Conserva las existentes y comprueba el acceso de la cuenta. Las partidas siguen en su instancia original. Si una instancia no está accesible en la primera instalación, podría seleccionarse otra con una base independiente. Cuando ya se registró una instancia para el juego, el instalador exige que pueda volver a abrirla antes de reinstalar.

## Compilar

Desde la raíz del repositorio, con el SDK de .NET 10:

```powershell
./scripts/Build-Installer.ps1
```

El resultado queda en `artifacts/NEXUS-Setup-win-x64.exe`. El comando `NEXUS-Setup-win-x64.exe --verify-package` valida la carga integrada sin instalar el juego o contactar con SQL Server.

La candidata recomendada es [RC3](https://github.com/ekaitzyale/NEXUS/releases/tag/v1.0.0-rc.3). [RC2](https://github.com/ekaitzyale/NEXUS/releases/tag/v1.0.0-rc.2) sigue disponible. El paquete omite los MP3 mientras estén pendientes los permisos de redistribución. El ejecutable está sin firmar y las políticas de Windows de un equipo administrado pueden bloquearlo. Queda pendiente certificar la instalación en un equipo sin .NET 10, SQL Server ni LocalDB, incluyendo el permiso de administrador, el acceso directo y el guardado y carga de una partida de prueba.
