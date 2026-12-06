# Preparación de v1.0.0-rc.1

Rama de preparación `feature/audio-system`. La candidata está destinada al Software Engineering Bootcamp 2026 y al Quality Assurance Day.

## Compilación y empaquetado

Desde PowerShell, en la raíz del repositorio:

```powershell
dotnet build Nexus.slnx -c Release
./scripts/Prepare-RC1.ps1
```

El script usa `dotnet publish` para Windows x64, con dependencia de .NET 10 Desktop Runtime. Genera en `artifacts/` un ZIP portátil con el ejecutable, sus dependencias, el script SQL y la guía de instalación. La salida se crea una sola vez por destino para evitar mezclar archivos de compilaciones anteriores. Antes de comprimir, el script rechaza cualquier MP3 presente en la salida y comprueba que exista el ejecutable. También genera el SHA-256 del ZIP.

## Evidencias y verificación

- [Engineering Review](../ENGINEERING_REVIEW.md) registra la evaluación técnica original, la matriz CRUD y la propuesta preliminar para Proxmox.
- [README](../README.md#verificación-de-la-campaña) describe las pruebas generales y la base aislada. La campaña automatizada crea sus propios datos de prueba.
- [Guía de audio](AUDIO.md#pruebas) distingue las pruebas simuladas, la comprobación de MediaPlayer y la escucha manual.
- [Guía de instalación](INSTALACION_RC1.md) es el documento que acompaña al ZIP para usuarios sin Visual Studio.

Antes de publicar, instala la candidata desde el ZIP en otro Windows x64 con una instancia limpia de SQL Server Express. Verifica el primer arranque, crea una partida, sal, vuelve a abrir el juego, carga y elimina exclusivamente la partida de prueba. Comprueba que el texto de JARVIS y el final funcionen en silencio. Revisa la política de ejecución de binarios sin firmar en ese equipo.

## Propuestas de commits

- `docs: acreditar los recursos de audio y aclarar su redistribución`
- `build: preparar el paquete portátil sin MP3 de NEXUS RC1`
- `docs: documentar la instalación y validación de NEXUS RC1`

## Propuestas de GitHub Issues

| Título | Criterio de cierre |
|---|---|
| Confirmar permiso de redistribución de los MP3 | Documentar por recurso, proveedor y plan las condiciones aplicables al repositorio y al paquete. Revisar el alcance de los MP3 que ya figuran en el historial remoto. |
| Validar la instalación de RC1 en un segundo equipo | Extraer el ZIP, inicializar SQL Server Express y registrar una prueba de inicio, guardado, carga y eliminación de una partida ficticia. |
| Evaluar instalador y firma para distribución | Confirmar un flujo de instalación conectado a GitHub y su comportamiento bajo las políticas de Windows del equipo de evaluación. |
| Completar la revisión auditiva y de infraestructura | Registrar una escucha de los fundidos y mezcla en la edición de desarrollo. Probar la configuración remota únicamente en la VM prevista y con TLS validado. |

## Borrador de notas de publicación

**NEXUS — PROTOCOLO IRIS v1.0.0-rc.1** es la candidata de evaluación del proyecto académico. Incluye la campaña de cuatro fases, combate por turnos, inventario, circuitos, desenlace y persistencia en SQL Server. El paquete portátil es para Windows x64 y requiere .NET 10 Desktop Runtime y una instancia de SQL Server configurada según la guía incluida.

La candidata externa funciona en silencio y conserva los diálogos en pantalla. Los MP3 quedan fuera mientras se confirma su redistribución. Los dos últimos diálogos de JARVIS permanecerán exclusivamente en texto.

Adjuntos propuestos para revisión y autorización de la Release:

- `NEXUS-v1.0.0-rc.1-win-x64.zip` con el ejecutable, dependencias, guía y script SQL.
- `NEXUS-v1.0.0-rc.1-win-x64.zip.sha256` para verificar la descarga.

No se propone publicar la Release desde un commit que todavía contenga MP3 sin permiso confirmado. GitHub genera archivos de código fuente desde el commit etiquetado, aunque el ZIP portátil adjunto esté libre de audio. La revisión de licencias debe cubrir ambas vías de distribución. El instalador conectado a GitHub se deja como mejora opcional. El ZIP y la guía permiten evaluar primero el producto sin agregar un instalador sin firmar.
