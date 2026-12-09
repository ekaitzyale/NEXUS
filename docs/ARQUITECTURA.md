# Arquitectura y estructura del repositorio

Documentación vigente de **NEXUS : PROTOCOLO IRIS**. La preparación de RC3 se revisa en `feature/final-gameplay`. La consolidación de `main` está pendiente de aprobación.

## Mapa
| Ruta | Responsabilidad |
| --- | --- |
| `Nexus.slnx` | Solución con consola, Windows Forms y el ejecutor de pruebas |
| `Nexus.csproj` | Proyecto original de consola |
| `src/` | Código del proyecto original |
| `WindowsForms/WindowsForms.csproj` | Juego gráfico en .NET 10 para Windows |
| `WindowsForms/GameLogic/GameSession.cs` | Estado de la partida, salas, enemigos, inventario y progresión |
| `WindowsForms/GameLogic/CombatTurn.cs` | Acciones, PA, daño, defensa y curación |
| `WindowsForms/Forms/IrisGameForm*.cs` | Interfaz del juego, exploración, arte e inventario |
| `WindowsForms/Forms/CircuitPuzzle.cs` | Rompecabezas de circuitos |
| `WindowsForms/Services/NarrativeCatalog.cs` | Acceso al contenido narrativo |
| `WindowsForms/Data/SaveRepository.cs` | Guardado, listado, carga y eliminación de partidas en SQL Server |
| `sql/01-inicializar.sql` | Creación de la base `NexusIris` y tabla `dbo.Partida` |
| `tests/Phase0/` | Proyecto de verificaciones automatizadas |
| `installer/` y `scripts/Build-Installer.ps1` | Instalación de escritorio autocontenida y preparación del paquete Windows x64 |
| `pacot_codex/01_Documentacao/` | Documentación y requisitos originales |
| `pacot_codex/02_Narrativa/` | JSON de diálogos, documentos, salas y textos |
| `pacot_codex/03_Visuais_Aprovados/` | Referencias visuales aprobadas |
| `pacot_codex/04_Referencias_Adicionais/` | Referencias adicionales |
| `pacot_codex/05_Integracao/` | Instrucciones y control de calidad de integración |
| `docs/` | Índice, arquitectura y material académico |

## Dependencias importantes
1. `Nexus.slnx` incluye el proyecto de consola, Windows Forms y el ejecutor de pruebas en la carpeta **Pruebas**.
2. `WindowsForms/WindowsForms.csproj` incorpora `../pacot_codex/02_Narrativa/*.json` como recursos embebidos bajo `Narrativa.*`. **No mover ni renombrar estos JSON sin actualizar el proyecto y verificar la carga.**
3. `tests/Phase0/Nexus.Phase0.Checks.csproj` referencia `../../WindowsForms/WindowsForms.csproj`.
4. `SaveRepository` usa `Microsoft.Data.SqlClient` y `dbo.Partida`. La conexión tiene este orden de prioridad: `NEXUS_SQL_CONNECTION`, la configuración local de la aplicación instalada y la instancia local `SQLEXPRESS`.
5. Los archivos de compilación `bin/` y `obj/`, además de `.vs/` y `*.user`, deben permanecer fuera del control de versiones.

## Operación
```powershell
dotnet build Nexus.slnx
dotnet run --project WindowsForms/WindowsForms.csproj
dotnet run --project tests/Phase0/Nexus.Phase0.Checks.csproj
```

Para ejecutar la suite completa con una base aislada `NexusIrisTest_<identificador>`, consultar el [README principal](../README.md#verificación-de-la-campaña).

## Estado, interfaz y distribución

- `GameSession` calcula los requisitos de cada sala. `CombatTurn` valida los PA, la carga única del tutorial y las acciones antes de resolver. Windows Forms presenta ese estado en el mapa, el panel de combate y la ayuda de F1.
- `CombatCheckpoint` conserva acciones, recursos y resultado del turno en el modelo JSON de la partida. La puerta del circuito usa el objetivo guardado de su sala. Las rotaciones intermedias se descartan al cerrar el tablero.
- Las cuatro configuraciones iniciales fijas de `CircuitPuzzle` se seleccionan por sala. Giro, símbolos y comprobación de conectividad se comparten entre las fases.
- El perfil oficial excluye la reproducción nativa y la preparación del instalador rechaza paquetes con MP3. La [edición oficial y su respaldo](AUDIO.md#edición-oficial-y-respaldo) comparten la misma jugabilidad.

## Reglas de mantenimiento
- Revisar los cambios de RC3 en `feature/final-gameplay` antes de consolidar `main`.
- Conservar el código de consola y Windows Forms como proyectos distintos.
- No renombrar clases, rutas, archivos JSON o proyectos por motivos estéticos sin ajustar todas las referencias.
- No eliminar referencias visuales ni documentación original sin una auditoría específica.
- Antes de integrar cambios funcionales, ejecutar compilación y pruebas y comprobar manualmente las pantallas y el guardado.
