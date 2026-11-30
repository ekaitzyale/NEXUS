# NEXUS — PROTOCOLO IRIS | Jornada 01 — Revisión de ingeniería

**Fecha** — 30/11/2026, hora de La Paz  
**Versión** — rama `refactor/organizacion-visualstudio`, commit [`59e5d22`](https://github.com/ekaitzyale/NEXUS/commit/59e5d22e563d863393918576c9088331e08e374f)

NEXUS es un juego de exploración y combate por turnos con cuatro fases y 18 salas. La solución incluye una aplicación de consola y un juego WinForms en .NET 10 con persistencia en SQL Server.

## MISIÓN 01 — Evaluación técnica

### 1. Lógica de programación — avanzar de sala

[`WindowsForms/GameLogic/GameSession.cs`, líneas 214–225](WindowsForms/GameLogic/GameSession.cs#L214-L225)

```csharp
public bool Advance()
{
    if (!CanExit || !InReach(Exit) || PhaseComplete) return false;
    if (Room == LastRoom) CompletedPhases.Add(Phase);
    else
    {
        Room++;
        X = Spawn.X;
        Y = Spawn.Y;
    }
    return true;
}
```

`Advance()` comprueba el objetivo, la proximidad a la salida y el estado de la fase. Si es la última sala, marca la fase como completada. En caso contrario, coloca al Cadete en la entrada de la sala siguiente. Así impide saltarse objetivos.

### 2. Arreglos y colecciones — energía en el circuito

[`WindowsForms/Forms/CircuitPuzzle.cs`, líneas 112–132](WindowsForms/Forms/CircuitPuzzle.cs#L112-L132)

```csharp
private bool[,] PoweredTiles()
{
    var seen = new bool[5, 5];
    if ((pieces[2, 0] & West) == 0) return seen;
    var queue = new Queue<(int r, int c)>();
    queue.Enqueue((2, 0)); seen[2, 0] = true;
    (int dr, int dc, int bit, int opposite)[] dirs =
    { (-1, 0, North, South), (0, 1, East, West), (1, 0, South, North), (0, -1, West, East) };
    while (queue.Count > 0)
    {
        var (r, c) = queue.Dequeue();
        foreach (var (dr, dc, bit, opposite) in dirs)
        {
            int nr = r + dr, nc = c + dc;
            if (nr < 0 || nr >= 5 || nc < 0 || nc >= 5 || seen[nr, nc]) continue;
            if ((pieces[r, c] & bit) == 0 || (pieces[nr, nc] & opposite) == 0) continue;
            seen[nr, nc] = true; queue.Enqueue((nr, nc));
        }
    }
    return seen;
}
```

`PoweredTiles()` recorre el circuito 5×5 mediante una matriz de casillas visitadas, un arreglo de direcciones y una cola. Solo sigue conexiones recíprocas. El resultado determina qué piezas se iluminan al girarlas.

### 3. Programación orientada a objetos — reglas del turno

[`WindowsForms/GameLogic/CombatTurn.cs`, líneas 30–54](WindowsForms/GameLogic/CombatTurn.cs#L30-L54)

```csharp
public bool CanUseKit
{
    get
    {
        int queuedKits = actions.Count(action => action == CombatAction.UseKit);
        return queuedKits < Kits && queuedKits * KitHealing < GameSession.MaxHp - Hp;
    }
}

public bool AllocateCharges(int count)
{
    if (count <= 0 || count > SelectableCharges) return false;
    Charges -= count;
    RemainingPa += count;
    UsedCharge = true;
    return true;
}

public bool Choose(CombatAction action)
{
    if (result is not null || RemainingPa <= 0 || (action == CombatAction.UseKit && !CanUseKit)) return false;
    actions.Add(action);
    RemainingPa--;
    return true;
}
```

`CombatTurn` encapsula la cola de acciones y los recursos. `Choose()` consume un PA al aceptar una acción. `CanUseKit` evita encolar botiquines que no aportarían curación y `AllocateCharges()` valida el límite antes de gastar cargas. La interfaz y las pruebas comparten estas reglas.

### 4. Windows Forms y eventos — acciones de los botones

[`WindowsForms/Forms/IrisGameForm.cs`, líneas 120–132](WindowsForms/Forms/IrisGameForm.cs#L120-L132)

```csharp
private static Button Button(string title, Action action, int width = 245, Color? accent = null)
{
    var button = new Button
    {
        Text = title, Width = width, Height = 44, Margin = new Padding(5), FlatStyle = FlatStyle.Flat,
        Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Surface, ForeColor = Color.White,
        Cursor = Cursors.Hand
    };
    button.FlatAppearance.BorderColor = accent ?? Cyan;
    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(19, 67, 87);
    button.Click += (_, _) => action();
    return button;
}
```

El método crea un botón WinForms con un estilo común y vincula su evento `Click` a un delegado `Action`. Así, cada control puede ejecutar una operación distinta sin repetir la configuración visual.

### 5. C# y SQL Server — cargar una partida

[`WindowsForms/Data/SaveRepository.cs`, líneas 65–80](WindowsForms/Data/SaveRepository.cs#L65-L80)

```csharp
public async Task<GameSession> LoadAsync(Guid id)
{
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT Cadete, Fase, Sala, FaseCompletada, Estado FROM dbo.Partida WHERE Id = @id;";
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync()) throw new InvalidDataException("La partida ya no existe.");
    var session = JsonSerializer.Deserialize<GameSession>(reader.GetString(4));
    if (session is null || session.Id != id || !session.IsValidSave()
        || session.Name != reader.GetString(0) || session.Phase != reader.GetByte(1)
        || session.Room != reader.GetByte(2) || session.PhaseComplete != reader.GetBoolean(3))
        throw new InvalidDataException("El estado guardado no es válido.");
    return session;
}
```

`LoadAsync(Guid id)` consulta `dbo.Partida` con un parámetro tipado, deserializa `Estado` y contrasta la sesión con los datos de la fila. Esto permite restaurar el progreso y rechazar guardados inválidos.

## MISIÓN 02 — Evaluación de la base de datos

El 30/11/2026, la instancia local `SQLEXPRESS` informó **SQL Server 2025 Express x64 (17.0.1000.7)**. El catálogo de `NexusIris` mostró una única tabla de usuario, **`dbo.Partida`**, con dos partidas y JSON válido en ambas. [Script de inicialización](sql/01-inicializar.sql)

| Columna | Tipo | Función |
|---|---|---|
| `Id` | `uniqueidentifier` | Clave primaria |
| `Cadete` | `nvarchar(60)` | Nombre en la lista de partidas |
| `FechaGuardado` | `datetime2(3)` | Fecha del último guardado en UTC |
| `Fase`, `Sala` | `tinyint` | Ubicación con restricción de pares válidos |
| `FaseCompletada` | `bit` | Indica si la fase terminó |
| `Estado` | `nvarchar(max)` | Sesión en JSON con posición, recursos, objetos y progreso |

### Matriz CRUD implementada

| Tabla | C — Crear | R — Leer | U — Actualizar | D — Eliminar |
|---|---|---|---|---|
| `dbo.Partida` | `SaveAsync(create: true)` ejecuta `INSERT` al confirmar una partida nueva. | `ListAsync()` lista partidas. `LoadAsync(id)` recupera y valida la sesión. | `SaveAsync()` ejecuta `UPDATE` por ID al guardar manualmente o al completar una fase o la misión. | `DeleteAsync(id)` ejecuta `DELETE` por ID tras la confirmación en la interfaz. |

### Verificación de guardado y carga

- **Hito 4, 23/11/2026.** La Actividad 4 documentó el listado de dos partidas, la recuperación de la Fase 1 completada y la actualización de una partida a la Fase 2, sala 08.
- **Jornada 01, 30/11/2026.** La prueba automatizada recorrió las salas 01–18 en WinForms sobre `NexusIris`. Verificó creación, listado, guardado manual y automático, retorno al menú, carga y recuperación del progreso. También pasaron las pruebas de combate y de 20 circuitos generados. [Ejecutor de pruebas](tests/Phase0/Program.cs)
- **Integridad.** Tras eliminar las partidas temporales de prueba quedaron las dos originales. El SHA-256 de los registros se mantuvo en `5158BBEF2991BB94D678EF58F40C4D93420DA53DB2CFB98B9E4854BF57080CA0`.

### Mejoras pendientes

| Prioridad | Tema | Propuesta |
|---|---|---|
| Alta | Conexión remota y seguridad | Habilitar TLS con validación del certificado, restringir el firewall a orígenes autorizados y limitar los permisos de la aplicación a `dbo.Partida`. Separar las credenciales de administración. |
| Alta | Operación y recuperación | Programar copias fuera de la VM, definir retención y probar una restauración. Registrar errores de conexión sin credenciales y mostrar mensajes útiles al jugador. |
| Media | Evolución técnica | Versionar el JSON de `Estado` y probar partidas antiguas. Evaluar la concurrencia si varios clientes pueden abrir la misma partida. |
| Media | Estética e interfaz | Unificar tipografía, contraste y paneles de menú, combate e inventario. Comprobar legibilidad y tamaños en distintas resoluciones y escalas de DPI. |
| Media | Experiencia del jugador | Revisar navegación por teclado, foco y confirmaciones de guardado y carga. Probar los flujos con jugadores antes de ampliar el rediseño. |

## MISIÓN 03 — Solicitud de infraestructura

Se solicita **una VM de homologación en Proxmox VE** para un grupo pequeño en la red del laboratorio. El dimensionamiento es preliminar y se validará con datos de uso, latencia y concurrencia.

| Componente | Solicitud | Justificación |
|---|---|---|
| Virtualización | 1 VM KVM con disco y red VirtIO y controladores para Windows | Aísla el banco y permite ajustar recursos. |
| Sistema operativo | Windows Server 2025 Standard x64, con licencia del laboratorio | Aloja SQL Server y su administración. |
| SQL Server | SQL Server 2025 Express x64 (17.x) con actualización acumulativa homologada | Conserva la generación y edición locales para validar el esquema actual. |
| CPU y RAM | 2 vCPU y 8 GiB | Capacidad inicial para Windows, SQL Server y copias de seguridad. |
| Almacenamiento | 80 GiB SSD virtual, 60 para sistema y 20 para datos y registros, con copias en un destino separado | Permite actualizaciones y crecimiento. El respaldo queda fuera de la VM. |
| Cliente y administración | WinForms en estaciones Windows con .NET 10 Desktop Runtime si la publicación lo requiere. SSMS en una estación autorizada. | La VM hospeda la base y las estaciones ejecutan el juego. |
| Red | IP reservada, DNS interno y red privada del laboratorio o VPN. Puerto fijo propuesto TCP 1433, restringido a clientes autorizados. | Ofrece una dirección estable y evita publicar SQL Server en internet. |

La conexión actual usa memoria compartida local en `lpc:.\SQLEXPRESS`. Para el piloto remoto, configurar `NEXUS_SQL_CONNECTION` con TCP. Ejemplo para estaciones autorizadas e incorporadas al dominio:

```text
Server=tcp:nexus-sql.lab.example,1433;Database=NexusIris;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;Connect Timeout=5
```

Usar un certificado confiable que coincida con el DNS del servidor. Si el laboratorio carece de dominio, acordar la autenticación con infraestructura y guardar los secretos fuera del repositorio. Validar la conexión y CRUD desde una estación autorizada, el bloqueo desde un origen no autorizado y la restauración en un entorno separado.

[Requisitos de SQL Server 2025](https://learn.microsoft.com/en-us/sql/sql-server/install/hardware-and-software-requirements-for-installing-sql-server-2025?view=sql-server-ver17) · [Firewall de SQL Server](https://learn.microsoft.com/en-us/sql/sql-server/install/configure-the-windows-firewall-to-allow-sql-server-access) · [Guía de Proxmox VE](https://pve.proxmox.com/pve-docs/pve-admin-guide.pdf)

## Evidencias técnicas

![Menú principal de NEXUS — PROTOCOLO IRIS en ejecución](docs/evidencias/engineering-review/01-menu-principal.png)

**Figura 1 — Menú principal de NEXUS — PROTOCOLO IRIS en ejecución, 30/11/2026.**

![Pantalla de combate en WinForms](docs/evidencias/engineering-review/02-combate.png)

*Figura 2 — Combate en la Fase 0, 23/11/2026 según el registro del ZIP. Origen: copia local `NEXUS-Backup-2026-11-24/evidencias-e-testes-locais.zip`, entrada `nexus-iris-phase0-captures/combate.png`.*

![Consulta a la tabla Partida en SQL Server Management Studio](docs/evidencias/engineering-review/03-nexusiris-partida.png)

*Figura 3 — Consulta de `NexusIris.dbo.Partida`, 23/11/2026. Origen: informe de la Actividad 4, p. 2, figura 2.*

![Confirmación de guardado en la pantalla de pausa](docs/evidencias/engineering-review/04-partida-guardada.png)

*Figura 4 — Confirmación «PARTIDA GUARDADA» en la Fase 2, sala 08, 23/11/2026. Origen: informe de la Actividad 4, p. 4, figura 5.*

![Progreso recuperado al cargar la partida](docs/evidencias/engineering-review/05-partida-carregada.png)

*Figura 5 — Fase 1 completada tras cargar la partida, 23/11/2026. Origen: informe de la Actividad 4, p. 3, figura 3.*
