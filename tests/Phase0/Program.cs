using System.Reflection;
using System.Diagnostics;
using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using WindowsForms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string? connection = Environment.GetEnvironmentVariable("NEXUS_TEST_SQL_CONNECTION");
        if (!string.IsNullOrWhiteSpace(connection) && !IsIsolatedTestConnection(connection))
        {
            Console.Error.WriteLine("Conexión rechazada antes de abrir SQL Server. Indica un catálogo exclusivo NexusIrisTest_<identificador>, sin adjuntar archivos.");
            return 2;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Trace.Listeners.Add(new TextWriterTraceListener(Console.Out));
        Trace.AutoFlush = true;
        bool silent = !AudioManager.PlaybackEnabled || args.Contains("--silent");
        AudioChecks.Run(silent);
        if (silent) Console.WriteLine("Entorno sin archivos MP3 comprobado.");
        if (args.Contains("--audio-real"))
        {
            Require(!silent, "La reproducción real requiere el perfil de audio y sus recursos.");
            AudioChecks.CheckPlayback();
        }
        CheckCombat();
        CheckExplorationKits();
        CheckPaLimit();
        CheckTutorialCharges();
        CheckRoomDistribution();
        CheckNarrative();
        CheckTestConnectionGuard();
        RequireInvalidSave(() => Task.FromResult(SaveRepository.ReadSession("{"))).GetAwaiter().GetResult();
        var layouts = new HashSet<string>();
        foreach (int room in new[] { 3, 6, 10, 14 })
        {
            using var puzzle = new CircuitPuzzle(room);
            using var reopened = new CircuitPuzzle(room);
            string signature = string.Concat(CircuitPuzzle.InitialLayout(room).Cast<int>().Select(mask => mask.ToString("X")));
            Require(layouts.Add(signature) && !puzzle.Solved && !reopened.Solved, "Tablero fijo, distinto e inicialmente abierto");
            Solve(puzzle);
            Solve(reopened);
        }

        Console.WriteLine("OK: combate, 10 PA, una carga en el tutorial, narrativa y cuatro circuitos fijos.");
        if (!string.IsNullOrWhiteSpace(connection))
        {
            Task.Run(() => CheckSave(connection)).GetAwaiter().GetResult();
            Task.Run(() => CheckSaveIntegrity(connection)).GetAwaiter().GetResult();
            Console.WriteLine("OK: formato histórico, JSON inválido e incompleto, combate coherente y conflicto de escritura.");
            Console.WriteLine("OK: crear, listar, guardar, cargar y eliminar en SQL Server.");
            CheckUi(connection);
            Console.WriteLine("OK: recorrido WinForms 01–18, generadores, GUARDIÁN-01, inventario, guardado y final.");
        }
        else Console.WriteLine("Pruebas SQL y WinForms omitidas. Configura NEXUS_TEST_SQL_CONNECTION.");
        return 0;
    }

    private static bool IsIsolatedTestConnection(string connection)
    {
        const string prefix = "NexusIrisTest_";
        try
        {
            var settings = new SqlConnectionStringBuilder(connection);
            var database = settings.InitialCatalog;
            return !string.IsNullOrWhiteSpace(settings.DataSource)
                && string.IsNullOrEmpty(settings.AttachDBFilename) && !settings.UserInstance
                && database.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && database.Length > prefix.Length
                && database[prefix.Length..].All(char.IsAsciiLetterOrDigit);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void CheckTestConnectionGuard()
    {
        const string server = @"Server=lpc:.\SQLEXPRESS;";
        Require(IsIsolatedTestConnection(server + "Database=NexusIrisTest_Checks42"), "Catálogo exclusivo de pruebas");
        Require(!IsIsolatedTestConnection(server + "Database=NexusIris"), "Bloqueo de la base real");
        Require(!IsIsolatedTestConnection(server + "Initial Catalog=nExUsIrIs"), "Bloqueo de alias y mayúsculas");
        Require(!IsIsolatedTestConnection(server), "Catálogo explícito obligatorio");
        Require(!IsIsolatedTestConnection(server + "Database=NexusIrisTest_"), "Identificador obligatorio");
        Require(!IsIsolatedTestConnection(server + @"Database=NexusIrisTest_Checks;AttachDbFilename=C:\NexusIris.mdf"),
            "Sin archivos adjuntos");
        Require(!IsIsolatedTestConnection("cadena inválida"), "Rechazo de configuración inválida");
    }

    private static void CheckExplorationKits()
    {
        var session = new GameSession(hp: 55, kits: 3) { Id = Guid.NewGuid(), Name = "Botiquines" };
        Require(session.UseExplorationKit() && session.Hp == 85 && session.Kits == 2, "Curación de 30 HP");
        Require(session.UseExplorationKit() && session.Hp == 100 && session.Kits == 1, "Curación limitada a 100 HP");
        Require(!session.UseExplorationKit() && session.Kits == 1, "Sin consumo con vida llena");
        var empty = new GameSession(hp: 55) { Id = Guid.NewGuid(), Name = "Sin botiquines" };
        Require(!empty.UseExplorationKit() && empty.Hp == 55, "Sin curación con inventario vacío");
    }

    private static void CheckCombat()
    {
        var encounter = new CombatTurn(83, 1, 6);
        Require(encounter.RemainingPa == 3, "PA básicos");
        Require(!encounter.AllocateCharges(0) && !encounter.AllocateCharges(7), "Validación de cargas");
        Require(encounter.AllocateCharges(1) && encounter.RemainingPa == 4 && encounter.Charges == 5, "Carga de JARVIS");
        Require(encounter.Choose(CombatAction.Defend) && encounter.Choose(CombatAction.Reserve)
            && encounter.Choose(CombatAction.UseKit) && encounter.Choose(CombatAction.Reserve), "Plan de turno");
        Require(encounter.Hp == 83 && encounter.Kits == 1, "Acciones aún en cola");
        var enemy = new RoomEnemy("test", Point.Empty);
        var plan = encounter.Capture(enemy.Id);
        encounter = CombatTurn.Restore(plan, enemy);
        Require(encounter.UsedCharge && encounter.Charges == 5 && encounter.RemainingPa == 0
            && encounter.Actions.SequenceEqual(plan.Actions), "Restauración del plan y de la carga de JARVIS");
        var result = encounter.Resolve(new FixedRoll(51));
        Require(result.PlayerBlocks == 1 && result.DamageTaken == 20 && result.Healing == 17, "Defensa y curación");
        Require(encounter.Hp == 80 && encounter.Kits == 0 && result.NextPlayerPa == 5, "Consumo y reserva");
        encounter.Next();
        Require(encounter.RemainingPa == 5 && encounter.Actions.Count == 0, "Inicio del siguiente turno");
        encounter = CombatTurn.Restore(encounter.Capture(enemy.Id), enemy);
        Require(encounter.Number == 2 && encounter.RemainingPa == 5 && encounter.Result is null,
            "Restauración del siguiente turno con PA reservados");

        var defeated = new CombatTurn(10, 0, 6);
        for (int i = 0; i < 3; i++) Require(defeated.Choose(CombatAction.Reserve), "Reserva");
        defeated.Resolve(new FixedRoll(51));
        Require(defeated.Hp == 0, "Derrota");
    }

    private static void CheckNarrative()
    {
        var catalog = new NarrativeCatalog();
        Require(Enumerable.Range(1, 18).Sum(room => catalog.Documents(room).Count()) == 18, "Documentos del paquete");
        Require(Enumerable.Range(1, 18).All(room => catalog.Room(room).Number == room), "Salas del paquete");
        Require(catalog.Line(-1, 0, "primer_inicio_tras_carga_100").Text == "Conexión establecida.", "Evento solo de voz");
        Require(catalog.Documents(1).Single().Id == "DOC_001" && !catalog.Documents(2).Any(), "Terminales locales");
    }

    private static void CheckPaLimit()
    {
        var encounter = new CombatTurn(100, 0, 6);
        var random = new FixedRoll(70);
        for (int turn = 0; turn < 2; turn++)
        {
            while (encounter.RemainingPa > 0) Require(encounter.Choose(CombatAction.Reserve), "Reservar PA");
            Require(encounter.Resolve(random).NextPlayerPa == 6 + turn * 3, "PA base más reserva");
            encounter.Next();
        }

        Require(encounter.RemainingPa == 9 && encounter.SelectableCharges == 1, "Espacio hasta el límite");
        encounter.Choose(CombatAction.Reserve);
        Require(!encounter.AllocateCharges(2) && encounter.Charges == 6, "Rechazo sin consumo por encima de 10");
        Require(encounter.AllocateCharges(1) && encounter.Charges == 5, "Consumo exacto hasta 10");
        encounter.Undo();
        Require(encounter.RemainingPa == CombatTurn.MaxPa && encounter.SelectableCharges == 0, "Deshacer respeta el límite");
        while (encounter.RemainingPa > 0) encounter.Choose(CombatAction.Reserve);
        Require(!encounter.AllocateCharges(1) && encounter.Charges == 5, "La cola no libera espacio para cargas");
        var result = encounter.Resolve(random);
        Require(result.NextPlayerPa == 10, "La reserva se limita a 10");
        encounter.Next();
        Require(encounter.RemainingPa == 10 && !encounter.AllocateCharges(1), "Nuevo turno al máximo");
    }

    private static void CheckRoomDistribution()
    {
        var rooms = Enumerable.Range(1, 18)
            .Select(number => new GameSession(room: number) { Id = Guid.NewGuid(), Name = "Cadete" }).ToArray();
        Require(rooms.Where(room => room.HasKit).Select(room => room.Room).SequenceEqual([1, 5, 9, 12, 14, 16]),
            "Dos botiquines en Fase 3 y distribución previa conservada");
        Require(rooms.Take(13).Select(room => room.ActiveEnemies().Count()).SequenceEqual([0, 1, 0, 1, 0, 1, 0, 2, 0, 0, 3, 0, 0]),
            "Enemigos de las fases 0–2 conservados");
        var finalEnemies = rooms.Skip(13)
            .SelectMany(room => room.ActiveEnemies().Select(enemy => (room.Room, Enemy: enemy))).ToArray();
        Require(finalEnemies.Length == 2 && finalEnemies[0] is (15, { Id: "security-15", MaxHp: 40, Damage: 10 })
            && finalEnemies[0].Enemy.Position.Y != GameSession.Exit.Y
            && finalEnemies[1] is (17, { Id: "guardian-01", MaxHp: 125, Damage: 20 }),
            "Un robot común fuera del paso principal y un GUARDIÁN-01 con atributos oficiales");
    }

    private static void CheckTutorialCharges()
    {
        var session = new GameSession { Id = Guid.NewGuid(), Name = "Entrenamiento" };
        var enemy = new RoomEnemy("security-02", GameSession.Device);
        var turn = new CombatTurn(session.Hp, session.Kits, session.Charges, tutorialChargeLimit: true);
        Require(turn.Charges == 6 && turn.SelectableCharges == 1 && !turn.AllocateCharges(2), "Solo una carga disponible en entrenamiento");
        turn.Choose(CombatAction.Defend);
        turn.Choose(CombatAction.Reserve);
        Require(turn.PlannedNextPa == 4, "Previsión al reservar");
        turn.Undo();
        Require(turn.PlannedNextPa == 3 && turn.TotalPa == 3, "Previsión después de deshacer");
        Require(turn.AllocateCharges(1) && turn.Charges == 5 && turn.TotalPa == 4 && !turn.AllocateCharges(1),
            "Una confirmación y protección contra doble consumo");
        turn = CombatTurn.Restore(turn.Capture(enemy.Id), enemy, tutorialChargeLimit: true);
        Require(turn.SelectableCharges == 0 && turn.TotalPa == 4 && !turn.NeedsTutorialCharge, "Restricción al restaurar el turno");
        while (turn.RemainingPa > 0) turn.Choose(CombatAction.Defend);
        turn.Resolve(new Random(0));
        turn.Next();
        Require(turn.SelectableCharges == 0 && !turn.NeedsTutorialCharge, "La carga se exige una vez por encuentro");
        var legacy = new CombatTurn(70, 1, 2, tutorialChargeLimit: true);
        Require(legacy.SelectableCharges == 0 && !legacy.NeedsTutorialCharge && legacy.Charges == 2, "Saldo histórico preservado");
        var campaign = new CombatTurn(70, 1, 5);
        Require(campaign.AllocateCharges(3) && campaign.Charges == 2 && campaign.TotalPa == 6, "Elección libre desde Fase 1");
    }

    private static void Solve(CircuitPuzzle puzzle)
    {
        if (puzzle.Visible)
        {
            var status = ControlsOf<Label>(puzzle).Single(label => label.Text == "ENERGÍA: DESCONECTADA");
            var bounds = puzzle.RectangleToClient(status.RectangleToScreen(status.ClientRectangle));
            Require(puzzle.ClientRectangle.Contains(bounds) && IsExposed(status),
                "El estado del circuito se ve completo en el diálogo");
        }
        var tiles = (Button[,])typeof(CircuitPuzzle).GetField("tiles", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(puzzle)!;
        (int Row, int Column, int Turns)[] route = puzzle.Room switch
        {
            3 => [(2, 0, 1), (2, 3, 1)],
            6 => [(2, 0, 1), (3, 1, 1), (3, 2, 1), (3, 3, 2)],
            10 => [(2, 0, 3), (1, 0, 1), (1, 1, 3), (2, 1, 1), (2, 4, 1)],
            14 => [(2, 0, 2), (1, 0, 1), (0, 0, 2), (0, 1, 3), (1, 3, 3), (2, 3, 2)],
            _ => throw new InvalidOperationException()
        };
        Require(!puzzle.Solved, $"Sala {puzzle.Room}: configuración inicial sin resolver");
        var onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var (row, column, turns) in route)
        {
            if (puzzle.Solved) break;
            var tile = tiles[row, column];
            for (int rotation = 0; rotation < turns && !puzzle.Solved; rotation++)
                onClick.Invoke(tile, [EventArgs.Empty]);
        }

        Require(puzzle.Solved, "Circuito 5×5 resoluble");
    }

    private static async Task CheckSaveIntegrity(string connection)
    {
        var repository = new SaveRepository(connection);
        var session = new GameSession(room: 2, x: 4, kits: 1) { Id = Guid.NewGuid(), Name = "Integridad" };
        session.Rooms[1] = new RoomProgress { Objectives = ["kit"] };
        await repository.SaveAsync(session, create: true);
        try
        {
            var legacy = JsonSerializer.Serialize(session);
            Require(!legacy.Contains("\"Combat\"") && !legacy.Contains("\"SavedRevision\"")
                && (await repository.LoadAsync(session.Id)).Combat is null, "JSON anterior sin estado de combate");
            var first = await repository.LoadAsync(session.Id);
            var second = await repository.LoadAsync(session.Id);
            first.SeenEvents.Add("JARVIS_F0_INICIO");
            second.SeenEvents.Add("JARVIS_S01_KIT");
            var winners = await Task.WhenAll(TrySave(first), TrySave(second));
            Require(winners.Count(saved => saved) == 1, "Exactamente un escritor concurrente tiene éxito");
            var stored = await repository.LoadAsync(session.Id);
            Require(stored.SeenEvents.SetEquals((winners[0] ? first : second).SeenEvents), "El escritor obsoleto no sobrescribe");
            await repository.SaveAsync(stored.RetryPhase());

            string[] invalidStates =
            [
                legacy.Replace("\"Hp\":100,", ""),
                legacy.Replace("\"Kits\":1", "\"Kits\":\"1\""),
                legacy.Replace("\"Hp\":100", "\"Hp\":100,\"Hp\":100"),
                legacy.Replace("\"PendingEvents\":[]", "\"PendingEvents\":[null]"),
                legacy.Replace("\"ReadDocuments\":[]", "\"ReadDocuments\":null")
            ];
            await ExecuteSql(connection, "UPDATE dbo.Partida SET Sala = 2 WHERE Id = @id;", session.Id);
            foreach (string state in invalidStates)
                await RejectState(state);

            var enemy = session.AdjacentEnemy()!;
            var turn = new CombatTurn(session.Hp, session.Kits, session.Charges);
            turn.AllocateCharges(1);
            for (int i = 0; i < 4; i++) turn.Choose(CombatAction.Attack);
            turn.Resolve(new FixedRoll(51));
            session.Combat = turn.Capture(enemy.Id);
            var checkpoint = session.Combat;
            Require(checkpoint.IsValid(enemy, session), "Checkpoint real válido");
            var valid = JsonSerializer.Serialize(session);
            await SetState(valid);
            Require((await repository.LoadAsync(session.Id)).Combat?.Result?.DamageDealt == 40,
                "Resultado de combate válido se restaura desde SQL");
            foreach (var corrupt in new[]
            {
                checkpoint with { EnemyId = "otro" },
                checkpoint with { Kits = 0 },
                checkpoint with { EnemyPa = 4 },
                checkpoint with { Result = checkpoint.Result! with { DamageDealt = 99 } },
                checkpoint with { Result = checkpoint.Result! with { NextPlayerPa = 10 } },
                checkpoint with { Actions = [], RemainingPa = 0, Result = null }
            })
            {
                session.Combat = corrupt;
                await RejectState(JsonSerializer.Serialize(session));
            }
            var incomplete = JsonNode.Parse(valid)!;
            incomplete["Combat"]!.AsObject().Remove("Charges");
            await RejectState(incomplete.ToJsonString());
        }
        finally { await repository.DeleteAsync(session.Id); }

        async Task<bool> TrySave(GameSession candidate)
        {
            try { await repository.SaveAsync(candidate); return true; }
            catch (InvalidDataException error) when (error.Message.Contains("otra sesión")) { return false; }
        }
        Task SetState(string state) => ExecuteSql(connection, "UPDATE dbo.Partida SET Estado = @state WHERE Id = @id;",
            session.Id, new SqlParameter("@state", SqlDbType.NVarChar, -1) { Value = state });
        async Task RejectState(string state)
        {
            await SetState(state);
            await RequireInvalidSave(() => repository.LoadAsync(session.Id));
        }
    }

    private static async Task RequireInvalidSave(Func<Task> load)
    {
        try { await load(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Se aceptó una partida inválida.");
    }

    private static async Task ExecuteSql(string connection, string sql, Guid id, params SqlParameter[] parameters)
    {
        using var database = new SqlConnection(connection);
        await database.OpenAsync();
        using var command = database.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        command.Parameters.AddRange(parameters);
        Require(await command.ExecuteNonQueryAsync() == 1, "Actualización de la partida de prueba");
    }

    private static async Task CheckSave(string connection)
    {
        var repository = new SaveRepository(connection);
        var session = new GameSession { Id = Guid.NewGuid(), Name = "Cadete Ñ ' Prueba" };
        await repository.SaveAsync(session, create: true);
        try
        {
            Require((await repository.ListAsync()).Any(save => save.Id == session.Id), "Partida en la lista");
            session.Move(-1, 0);
            session.Move(1, 1);
            Require(session.Position == GameSession.Spawn && !session.Advance(), "Muros, diagonales y salida bloqueada");
            for (int i = 0; i < 2; i++) session.Move(1, 0);
            session.CollectKit();
            session.CollectKit();
            Require(session.Kits == 1, "Botiquín único");
            session.ReadDocument("DOC_001");
            session.SeenEvents.Add("JARVIS_F0_INICIO");
            session.PendingEvents.Add("JARVIS_S01_KIT");
            for (int i = 0; i < 3; i++) session.Move(1, 0);
            Require(session.Advance() && session.Room == 2, "Salida de Mantenimiento");

            var combat = new CombatTurn(session.Hp, session.Kits, session.Charges);
            combat.AllocateCharges(1);
            for (int i = 0; i < 4; i++) combat.Choose(CombatAction.Attack);
            combat.Resolve(new FixedRoll(51));
            session.ApplyCombat(combat, session.AdjacentEnemy() ?? session.ActiveEnemies().Single());
            for (int i = 0; i < 5; i++) session.Move(1, 0);
            Require(session.Advance() && session.Room == 3, "Salida de Entrenamiento");
            for (int i = 0; i < 3; i++) session.Move(1, 0);
            session.RestoreCircuit();
            session.Move(0, -1);
            session.Move(1, 0);
            session.Move(1, 0);
            session.Move(0, 1);
            Require(session.Advance() && session.IsUnlocked(1) && !session.IsUnlocked(2), "Desbloqueo de la fase siguiente");
            await repository.SaveAsync(session);

            var resumed = await repository.LoadAsync(session.Id);
            Require(resumed.Name == session.Name && resumed.Position == session.Position && resumed.Room == 3, "Identidad y posición");
            Require(resumed.Hp == 70 && resumed.Kits == 1 && resumed.Charges == 5, "Recursos persistentes");
            Require(resumed.Rooms[2].DefeatedEnemies.Contains("security-02") && resumed.CircuitRestored
                && resumed.PhaseComplete && resumed.TutorialChargeUsed, "Objetivos y flags");
            Require(resumed.SeenEvents.Contains("JARVIS_F0_INICIO") && resumed.PendingEvents.Contains("JARVIS_S01_KIT")
                && resumed.Rooms[1].ReadDocuments.Contains("DOC_001"), "Eventos y documento persistentes");
            var retry = resumed.RetryPhase();
            Require(retry.Id == resumed.Id && retry.Room == 1 && retry.Hp == 100 && retry.Charges == 6
                && retry.Kits == 0 && !retry.PhaseComplete, "Punto de reinicio");
            Require(resumed.StartNextPhase(1) && resumed.Room == 4 && resumed.Hp == 70
                && resumed.Charges == 5 && !resumed.CanExit, "Transición desde un guardado de Tutorial");
            await repository.SaveAsync(resumed);
            var signal = await repository.LoadAsync(session.Id);
            Require(signal.Phase == 1 && signal.EntryResources == new PhaseResources(70, 1, 5), "Punto de reinicio persistente");
            var secondRetry = signal.RetryPhase();
            Require(secondRetry.Room == 4 && secondRetry.Hp == 70 && secondRetry.Charges == 5
                && secondRetry.CompletedPhases.SetEquals([0]) && secondRetry.Rooms[1].ReadDocuments.Contains("DOC_001"),
                "Reintento de Señal Perdida conserva el Tutorial");
        }
        finally
        {
            await repository.DeleteAsync(session.Id);
        }
        Require(!(await repository.ListAsync()).Any(save => save.Id == session.Id), "Eliminación");
    }

    private static void CheckUi(string connection)
    {
        Environment.SetEnvironmentVariable("NEXUS_SQL_CONNECTION", connection);
        var random = new FixedRoll(51);
        using var form = new IrisGameForm(random);
        Exception? failure = null;
        var startup = new Stopwatch();
        form.Shown += (_, _) =>
        {
            startup.Start();
            form.BeginInvoke(() =>
            {
                try
                {
                    var progress = ControlsOf<ProgressBar>(form).Single();
                    Require(HasText(form, "NEXUS : PROTOCOLO IRIS"), "Nombre oficial en la carga");
                    WaitFor(() => progress.Value > 0, "La carga inicial actualiza la interfaz");
                    WaitFor(() => FindButton(form, "NUEVA PARTIDA") != null, "Menú principal");
                    Require(startup.Elapsed >= TimeSpan.FromSeconds(5), "Carga inicial de al menos cinco segundos");
                    PlayCampaign(form, new SaveRepository(connection), random);
                }
                catch (Exception error) { failure = error; }
                finally { Application.ExitThread(); }
            });
        };
        Application.Run(form);
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
    }

    private static void PlayCampaign(Form form, SaveRepository repository, FixedRoll random)
    {
        string name = $"Prueba UI {Guid.NewGuid():N}";
        try
        {
            WaitFor(() => FindButton(form, "NUEVA PARTIDA") != null, "Menú principal");
            Require(form.Text == "NEXUS : PROTOCOLO IRIS" && HasText(form, "NEXUS : PROTOCOLO IRIS"),
                "Nombre oficial en la ventana y el menú");
            Click(form, "CONFIGURACIÓN");
            Require(ControlsOf<TrackBar>(form).Count() == (AudioManager.PlaybackEnabled ? 3 : 0),
                "Los controles de volumen corresponden a la edición");
            if (!AudioManager.PlaybackEnabled)
                Require(!HasText(form, "MÚSICA") && !HasText(form, "EFECTOS") && !HasText(form, "VOZ DE JARVIS")
                    && ControlsOf<CheckBox>(form).Any(button => button.Text == "PANTALLA COMPLETA"),
                    "La configuración oficial conserva pantalla completa sin opciones de audio");
            Click(form, "VOLVER");
            CheckCloseMessage("Se cerrará NEXUS : PROTOCOLO IRIS.", () => Click(form, "SALIR"));
            Click(form, "NUEVA PARTIDA");
            ControlsOf<TextBox>(form).Single().Text = name;
            Capture(form, "identificacion");
            Click(form, "CONFIRMAR");
            WaitFor(() => FindButton(form, "INICIAR") != null, "Selección de fase");
            Require(ControlsOf<Button>(form).Count(button => button.Text == "FASE BLOQUEADA" && !button.Enabled) == 3, "Fases bloqueadas");
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () => Click(form, "INICIAR"));
            Require(HasText(form, "Pendiente: botiquín") && HasText(form, "Salida bloqueada"), "Objetivo y puerta al iniciar");
            WithModal(form, "JARVIS · AYUDA TÁCTICA", dialog =>
            {
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("PUNTOS DE ACCIÓN"), "Ayuda consultable sin voz");
                Click(dialog, "CERRAR");
            }, () => Key(form, Keys.F1));
            WaitFor(() => FindButton(form, "PAUSA") != null, "Sala 01");
            WithModal(form, "INVENTARIO", dialog =>
            {
                Require(ControlsOf<ListBox>(dialog).Single().Items.Count == 1, "No se muestran documentos por descubrir");
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("CANTIDAD: 0"), "Inventario inicial");
                Require(FindButton(dialog, "USAR") is { Enabled: false }, "Usar deshabilitado sin botiquines");
                Key(dialog, Keys.I);
            }, () => Key(form, Keys.I));
            Key(form, Keys.Up, 2);
            Key(form, Keys.Right);
            WithModal(form, "ORDEN DE MANTENIMIENTO", dialog =>
            {
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("suministro médico"), "Texto definitivo del terminal");
                Click(dialog, "CERRAR");
            }, () => Key(form, Keys.E));
            Key(form, Keys.Down, 2);
            Key(form, Keys.Right);
            Key(form, Keys.E);
            Click(form, "PAUSA");
            Require(HasText(form, "NEXUS : PROTOCOLO IRIS"), "Nombre oficial en la pausa");
            Require(IsExposed(FindButton(form, "GUARDAR PARTIDA")!), "Guardado visible en pausa");
            Capture(form, "pausa");
            var saved = Task.Run(repository.ListAsync).GetAwaiter().GetResult().Single(save => save.Name == name);
            var original = Task.Run(() => repository.LoadAsync(saved.Id)).GetAwaiter().GetResult();
            Task.Run(() => repository.DeleteAsync(saved.Id)).GetAwaiter().GetResult();
            WithModal(form, "PARTIDA NO DISPONIBLE", dialog => Click(dialog, "CERRAR"),
                () => Click(form, "GUARDAR PARTIDA"));
            Require(!HasText(form, "PARTIDA GUARDADA"), "Un guardado fallido no se presenta como exitoso");
            CheckCloseMessage("Se perderá el progreso no guardado.", form.Close);
            WithModal(form, "¿SALIR AL MENÚ?", dialog => Click(dialog, "CANCELAR"), () => Click(form, "SALIR AL MENÚ"));
            Require(FindButton(form, "GUARDAR PARTIDA") != null, "Cancelar conserva la pausa y el progreso");
            Task.Run(async () =>
            {
                await repository.SaveAsync(original, create: true);
                await ExecuteSql(Environment.GetEnvironmentVariable("NEXUS_TEST_SQL_CONNECTION")!,
                    "UPDATE dbo.Partida SET FechaGuardado = @revision WHERE Id = @id;", saved.Id,
                    new SqlParameter("@revision", SqlDbType.DateTime2) { Scale = 3, Value = saved.SavedAt });
            }).GetAwaiter().GetResult();
            Click(form, "GUARDAR PARTIDA");
            WaitFor(() => HasText(form, "PARTIDA GUARDADA"), "Guardado manual");
            CheckCloseMessage("Se cerrará NEXUS : PROTOCOLO IRIS.", form.Close);
            ExitWithoutWarning(form);
            Click(form, "CONTINUAR");
            WaitFor(() => ControlsOf<ListBox>(form).Any(), "Listado de partidas");
            var list = ControlsOf<ListBox>(form).Single();
            list.SelectedItem = list.Items.Cast<SavedGame>().Single(save => save.Name == name);
            Click(form, "CARGAR");
            WaitFor(() => FindButton(form, "PAUSA") != null, "Retomar exploración");
            Require(HasText(form, "BOTIQUINES 1/5"), "Inventario cargado");
            WithModal(form, "INVENTARIO", dialog =>
            {
                var inventory = ControlsOf<ListBox>(dialog).Single();
                Require(inventory.Items[0].ToString()!.Contains("×1"), "Botiquín desde SQL");
                inventory.SelectedIndex = 1;
                WithModal(dialog, "ORDEN DE MANTENIMIENTO", doc =>
                {
                    Require(ControlsOf<TextBox>(doc).Single().Text.Contains("suministro médico"), "Relectura de texto oficial desde SQL");
                    Click(doc, "CERRAR");
                }, () => Click(dialog, "LEER DOCUMENTO"));
                Click(dialog, "CERRAR (I)");
            }, () => Click(form, "INVENTARIO"));
            Capture(form, "mantenimiento");
            Key(form, Keys.Right, 3);
            Key(form, Keys.E);

            Require(FindButton(form, "ENFRENTAR") == null, "No hay encuentro a distancia");
            Key(form, Keys.Right, 3);
            Key(form, Keys.E);
            Require(FindButton(form, "ENFRENTAR") != null, "E no inicia el combate");
            Click(form, "ENFRENTAR");
            Size standardSize = form.Size;
            foreach (var size in new[] { form.MinimumSize, new Size(1280, 720), new Size(1366, 768),
                new Size(1600, 900), new Size(1920, 1080) })
            {
                form.Size = size;
                Application.DoEvents();
                foreach (string button in new[] { "ATACAR", "USAR KIT", "FINALIZAR TURNO", "INVENTARIO", "PAUSA", "AYUDA (F1)" })
                    Require(IsExposed(FindButton(form, button)!), $"{button} visible a {form.Width}×{form.Height}");
                Console.WriteLine($"Combate restaurado: {form.Width}×{form.Height}, DPI {form.DeviceDpi}.");
                Capture(form, $"combate-inicio-{form.Width}x{form.Height}");
            }
            form.WindowState = FormWindowState.Maximized;
            Application.DoEvents();
            Require(IsExposed(FindButton(form, "FINALIZAR TURNO")!), "Finalizar visible con la ventana maximizada");
            Console.WriteLine($"Combate maximizado: {form.Width}×{form.Height}, DPI {form.DeviceDpi}.");
            Capture(form, "combate-maximizado");
            form.WindowState = FormWindowState.Normal;
            form.Size = standardSize;
            Click(form, "ATACAR");
            Capture(form, "combate-primera-accion");
            WithModal(form, "INVENTARIO", dialog =>
            {
                Require(ControlsOf<ListBox>(dialog).Single().Items.Count == 2 && FindButton(dialog, "USAR") == null,
                    "Inventario de combate solo para consulta");
                Key(dialog, Keys.I);
            }, () => Key(form, Keys.I));
            Require(HasText(form, "PA DISPONIBLES 2") && HasText(form, "MÁXIMO 10 POR TURNO") && HasText(form, "ATACAR"),
                "El inventario conserva PA y la cola, y el combate muestra el límite");
            for (int i = 0; i < 2; i++) Click(form, "ATACAR");
            Require(FindButton(form, "FINALIZAR TURNO")?.Enabled == false, "Carga obligatoria en tutorial");
            WithModal(form, "HABILIDAD JARVIS", dialog =>
            {
                Require(HasText(dialog, "MÁXIMO 10 PA POR TURNO"), "El selector muestra el límite");
                Require(FindButton(dialog, "CONFIRMAR")?.Enabled == false, "Selección inicial cero");
                Click(dialog, "+");
                Capture(dialog, "combate-jarvis-carga-provisional");
                Require(FindButton(dialog, "+")?.Enabled == false, "El tutorial impide seleccionar dos cargas");
                Click(dialog, "−");
                Require(FindButton(dialog, "CONFIRMAR")?.Enabled == false, "Volver a cero desactiva Confirmar");
                Click(dialog, "CANCELAR");
            }, () => Click(form, "HABILIDAD JARVIS (6)"));
            Require(FindButton(form, "HABILIDAD JARVIS (6)")?.Enabled == true
                && HasText(form, "PA TOTALES 3"), "Cancelar conserva el turno y las cargas");
            WithModal(form, "HABILIDAD JARVIS", dialog =>
            {
                Click(dialog, "+");
                Click(dialog, "CONFIRMAR");
            }, () => Click(form, "HABILIDAD JARVIS (6)"));
            Require(FindButton(form, "HABILIDAD JARVIS (5)")?.Enabled == false
                && HasText(form, "PA TOTALES 4"), "Confirmar añade un PA y bloquea una segunda carga");
            Capture(form, "combate-carga-confirmada");
            Click(form, "PAUSA");
            Click(form, "GUARDAR PARTIDA");
            WaitFor(() => HasText(form, "PARTIDA GUARDADA"), "Guardar tutorial después de consumir la carga");
            ExitWithoutWarning(form);
            Click(form, "CONTINUAR");
            WaitFor(() => ControlsOf<ListBox>(form).Any(), "Listado para restaurar el tutorial");
            var combatSaves = ControlsOf<ListBox>(form).Single();
            combatSaves.SelectedItem = combatSaves.Items.Cast<SavedGame>().Single(save => save.Name == name);
            Click(form, "CARGAR");
            WaitFor(() => HasText(form, "PA TOTALES 4"), "Continuar el turno del tutorial");
            Require(FindButton(form, "HABILIDAD JARVIS (5)")?.Enabled == false
                && HasText(form, "ASIGNADOS 3/4"), "SQL conserva la carga única y las acciones");
            Click(form, "ATACAR");
            Capture(form, "combate");
            Click(form, "FINALIZAR TURNO");
            Require(IsExposed(FindButton(form, "CONTINUAR")!), "Continuar visible en el resultado");
            Capture(form, "resultado");
            ClickLast(form, "CONTINUAR");
            for (int turn = 0; turn < 6 && FindButton(form, "ATACAR") != null; turn++)
            {
                if (FindButton(form, "REINTENTAR") != null)
                    throw new InvalidOperationException("El Cadete cayó en el recorrido de prueba.");
                while (FindButton(form, "ATACAR") is { Enabled: true }) Click(form, "ATACAR");
                Click(form, "FINALIZAR TURNO");
                ClickLast(form, "CONTINUAR");
            }

            Require(FindButton(form, "PAUSA") != null, "Victoria en Entrenamiento");
            Key(form, Keys.Right, 2);
            Key(form, Keys.E);
            Key(form, Keys.Right, 3);
            WithModal(form, "NEXUS · PANEL DE ENERGÍA", dialog => Solve((CircuitPuzzle)dialog), () => Key(form, Keys.E));
            Key(form, Keys.Up);
            Key(form, Keys.Right, 2);
            Key(form, Keys.Down);
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () => Key(form, Keys.E));
            WaitFor(() => ControlsOf<Button>(form).Any(button => button.Text == "CONTINUAR" && button.Enabled)
                && Task.Run(repository.ListAsync).GetAwaiter().GetResult().Any(save => save.Name == name && save.Completed),
                "Guardado automático de fase");
            Capture(form, "fase-completada");
            Click(form, "CONTINUAR");
            Require(ControlsOf<Button>(form).Count(button => button.Text == "FASE BLOQUEADA") == 2, "Fase 1 desbloqueada");
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () =>
                Press(ControlsOf<Button>(form).Single(button => button.Text == "INICIAR" && button.Enabled), "INICIAR FASE 1"));
            WaitFor(() => HasText(form, "Corredor Central"), "Sala 04");
            Require(HasText(form, "SALUD 70/100") && HasText(form, "JARVIS 5/6"), "Recursos conservados desde el Tutorial");
            ReadTerminal("REGISTRO DE TURNO 031");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            Fight();
            ExitRoom();

            Require(HasText(form, "Enfermería"), "Sala 05");
            ReadTerminal("INFORME MÉDICO 014", "NOTA DE SUMINISTROS");
            Key(form, Keys.Down);
            Key(form, Keys.E);
            Require(HasText(form, "BOTIQUINES 2/5"), "Botiquín de Enfermería");
            Key(form, Keys.Right);
            ExitRoom();

            Require(HasText(form, "Sala Eléctrica"), "Sala 06");
            ReadTerminal("AVISO DE RED ELÉCTRICA");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            Fight();
            Key(form, Keys.Up);
            WithModal(form, "NEXUS · PANEL DE ENERGÍA", dialog => Solve((CircuitPuzzle)dialog), () => Key(form, Keys.E));
            Key(form, Keys.Down);
            ExitRoom();

            Require(HasText(form, "Comunicaciones"), "Sala 07");
            ReadTerminal("ÚLTIMA COMUNICACIÓN PARCIAL");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            Key(form, Keys.E);
            Require(HasText(form, "CHIP DE INFORMACIÓN"), "Chip en inventario");
            WithModal(form, "INVENTARIO", dialog =>
            {
                var inventory = ControlsOf<ListBox>(dialog).Single();
                Require(inventory.Items.Count == 8, "Botiquines, chip y seis documentos de dos fases");
                inventory.SelectedIndex = 1;
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("código de acceso"), "Descripción del chip");
                Click(dialog, "CERRAR (I)");
            }, () => Click(form, "INVENTARIO"));
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), ExitRoom);
            WaitFor(() => FindButton(form, "CONTINUAR") is { Enabled: true }, "Guardado automático de Señal Perdida");
            var entry = Task.Run(repository.ListAsync).GetAwaiter().GetResult().Single(save => save.Name == name);
            Require(entry.Phase == 1 && entry.Completed, "La fase completada figura en SQL");
            var final = Task.Run(() => repository.LoadAsync(entry.Id)).GetAwaiter().GetResult();
            Require(final.ChipCollected && final.IsUnlocked(2) && final.Rooms.Values.Sum(room => room.ReadDocuments.Count) == 6
                && final.Charges == 5 && final.Rooms[6].Objectives.Contains("circuit"), "Estado final de la fase en SQL");
            final.Rooms[7].Objectives.Remove("chip");
            Require(!final.IsUnlocked(2) && !final.StartNextPhase(2) && final.Room == 7 && !final.IsValidSave(),
                "Seguridad bloqueada sin chip, incluso con fase 1 completada");
            Click(form, "CONTINUAR");
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () =>
                Press(ControlsOf<Button>(form).Single(button => button.Text == "INICIAR" && button.Enabled), "INICIAR FASE 2"));
            WaitFor(() => HasText(form, "Seguridad"), "Sala 08");
            Require(HasText(form, "CHIP DE INFORMACIÓN") && HasText(form, "SALUD 30/100")
                && HasText(form, "BOTIQUINES 2/5") && HasText(form, "JARVIS 5/6"), "Acceso y recursos persistentes");
            ReadTerminal("ORDEN DE SEGURIDAD 044");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            FightWithCharge(useKit: true);
            Click(form, "PAUSA");
            Click(form, "GUARDAR PARTIDA");
            WaitFor(() => HasText(form, "PARTIDA GUARDADA"), "Guardado parcial de Seguridad");
            var security = Task.Run(() => repository.LoadAsync(entry.Id)).GetAwaiter().GetResult();
            Require(security.Room == 8 && security.ActiveEnemies().Count() == 1 && !security.CanExit
                && security.Kits == 1 && security.Charges == 4 && security.Hp == 40, "Primer robot y recursos persistentes");
            var phaseRetry = security.RetryPhase();
            Require(phaseRetry.ActiveEnemies().Count() == 2 && phaseRetry.Hp == 30
                && phaseRetry.Kits == 2 && phaseRetry.Charges == 5 && phaseRetry.ChipCollected,
                "Reintento de Protocolo IRIS conserva recursos de entrada y chip");
            ExitWithoutWarning(form);
            Click(form, "CONTINUAR");
            WaitFor(() => ControlsOf<ListBox>(form).Any(), "Lista de partidas de Fase 2");
            var phaseSaves = ControlsOf<ListBox>(form).Single();
            phaseSaves.SelectedItem = phaseSaves.Items.Cast<SavedGame>().Single(save => save.Id == entry.Id);
            Click(form, "CARGAR");
            WaitFor(() => HasText(form, "Seguridad"), "Reanudar Seguridad");
            Require(FindButton(form, "ENFRENTAR") is null, "Primer robot no reaparece");
            WithModal(form, "INVENTARIO", dialog =>
            {
                var list = ControlsOf<ListBox>(dialog).Single();
                list.SelectedItem = list.Items.Cast<object>().Single(item => item.ToString() == "ORDEN DE SEGURIDAD 044");
                WithModal(dialog, "ORDEN DE SEGURIDAD 044", doc =>
                {
                    Require(ControlsOf<TextBox>(doc).Single().Text.Contains("personal acreditado"), "Documento original cargado desde SQL");
                    Click(doc, "CERRAR");
                }, () => Click(dialog, "LEER DOCUMENTO"));
                Key(dialog, Keys.I);
            }, () => Key(form, Keys.I));
            Key(form, Keys.Down, 2);
            FightWithCharge(useKit: false);
            Key(form, Keys.Up, 2);
            ExitRoom();

            Require(HasText(form, "Depósito"), "Sala 09");
            ReadTerminal("INVENTARIO DE CONTINGENCIA");
            Key(form, Keys.Down);
            Key(form, Keys.E);
            Require(HasText(form, "BOTIQUINES 2/5"), "Botiquín de Depósito");
            Key(form, Keys.Right);
            ExitRoom();

            Require(HasText(form, "Laboratorio A"), "Sala 10");
            ReadTerminal("BITÁCORA DE LABORATORIO A");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            WithModal(form, "NEXUS · PANEL DE ENERGÍA", dialog => Solve((CircuitPuzzle)dialog), () => Key(form, Keys.E));
            Key(form, Keys.Down);
            Key(form, Keys.Right, 2);
            Key(form, Keys.Up);
            Key(form, Keys.E);

            Require(HasText(form, "Laboratorio B"), "Sala 11");
            ReadTerminal("REPORTE DE INCIDENTE 019");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            FightWithCharge(useKit: true);
            Key(form, Keys.Down, 2);
            FightWithCharge(useKit: false);
            Key(form, Keys.Up, 4);
            FightWithCharge(useKit: true);
            Key(form, Keys.Down, 2);
            ExitRoom();

            Require(HasText(form, "Archivo Científico"), "Sala 12");
            ReadTerminal("ACTA CIENTÍFICA RESERVADA", "CORRESPONDENCIA INTERNA");
            Key(form, Keys.Down);
            Key(form, Keys.E);
            Require(HasText(form, "BOTIQUINES 1/5"), "Botiquín del Archivo Científico");
            Key(form, Keys.Right);
            ExitRoom();

            Require(HasText(form, "Investigación del NÚCLEO ZERO"), "Sala 13");
            ReadTerminal("PROTOCOLO IRIS — CONTENCIÓN");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () => Key(form, Keys.E));
            Key(form, Keys.Down);
            Key(form, Keys.Right, 2);
            Key(form, Keys.Up);
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () => Key(form, Keys.E));
            WaitFor(() => FindButton(form, "CONTINUAR") is { Enabled: true }, "Guardado automático de Protocolo IRIS");
            var iris = Task.Run(() => repository.LoadAsync(entry.Id)).GetAwaiter().GetResult();
            Require(iris.PhaseComplete && iris.IsUnlocked(3) && iris.InvestigationComplete,
                "Desbloqueo de fase 3");
            Require(iris.ChipCollected && iris.Kits == 1 && iris.Charges == 0 && iris.Rooms[8].DefeatedEnemies.Count == 2
                && iris.Rooms[11].DefeatedEnemies.Count == 3 && iris.Rooms[10].Objectives.Contains("circuit")
                && iris.Rooms.Values.Sum(room => room.ReadDocuments.Count) == 13, "Estado final de Protocolo IRIS en SQL");
            Require(new NarrativeCatalog().Documents(13).All(doc => iris.Rooms[13].ReadDocuments.Contains(doc.Id)),
                "Registro de contención conservado");
            Click(form, "CONTINUAR");
            WithModal(form, "JARVIS", dialog => Click(dialog, "CONTINUAR"), () =>
                Press(ControlsOf<Button>(form).Single(button => button.Text == "INICIAR" && button.Enabled), "INICIAR FASE 3"));
            WaitFor(() => HasText(form, "Centro de Control"), "Sala 14");
            Require(HasText(form, $"SALUD {iris.Hp}/100") && HasText(form, "BOTIQUINES 1/5")
                && HasText(form, "JARVIS 0/6") && HasText(form, "CHIP DE INFORMACIÓN"), "Recursos llegan a Última Transmisión");
            ReadTerminal("ORDEN DE CONTROL CENTRAL");
            Key(form, Keys.Down);
            Key(form, Keys.E);
            Require(HasText(form, "BOTIQUINES 2/5"), "Botiquín de Centro de Control");
            Key(form, Keys.Right);
            WithModal(form, "NEXUS · PANEL DE ENERGÍA", dialog => Solve((CircuitPuzzle)dialog), () => Key(form, Keys.E));
            WalkAroundDevice();
            Key(form, Keys.E);

            Require(HasText(form, "Generador A"), "Sala 15");
            ReadTerminal("REGISTRO GENERADOR A");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            WalkAroundDevice();
            Key(form, Keys.E);
            Require(HasText(form, "Salida bloqueada · Completa los requisitos")
                && HasText(form, "Pendiente: Generador A"), "La salida explica el requisito del Generador A");
            Key(form, Keys.Down);
            Key(form, Keys.Left, 2);
            Key(form, Keys.Down);
            Fight();
            Key(form, Keys.Up, 3);
            Key(form, Keys.E);
            Key(form, Keys.Down);
            WalkAroundDevice();
            Key(form, Keys.E);

            Require(HasText(form, "Generador B"), "Sala 16");
            ReadTerminal("REGISTRO GENERADOR B");
            Key(form, Keys.Down);
            Key(form, Keys.E);
            Require(HasText(form, "BOTIQUINES 3/5"), "Botiquín de Generador B");
            Key(form, Keys.Right);
            Key(form, Keys.Up);
            Key(form, Keys.E);
            Key(form, Keys.Down);
            WalkAroundDevice();
            Key(form, Keys.E);

            Require(HasText(form, "Cámara del GUARDIÁN-01"), "Sala 17");
            Capture(form, "guardian-mapa");
            ReadTerminal("DIRECTIVA GUARDIÁN-01");
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            SaveAndResume("Cámara del GUARDIÁN-01");
            var checkpoint = Task.Run(() => repository.LoadAsync(entry.Id)).GetAwaiter().GetResult();
            Require(checkpoint.Phase == 3 && checkpoint.Room == 17 && checkpoint.Kits == 3
                && checkpoint.Rooms[14].Objectives.SetEquals(["kit", "circuit"])
                && checkpoint.Rooms[15].Objectives.Contains("generator") && checkpoint.Rooms[15].DefeatedEnemies.Count == 1
                && checkpoint.Rooms[16].Objectives.SetEquals(["kit", "generator"]) && !checkpoint.CanExit,
                "Circuito, generadores, robot, botiquines y puerta persistidos");
            Require(checkpoint.Combat is null, "Una partida de exploración no contiene turno de combate");
            WithModal(form, "INVENTARIO", dialog =>
            {
                Click(dialog, "USAR");
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("CANTIDAD: 2"), "Inventario actualizado de inmediato");
                Require(HasText(form, "SALUD 50/100") && HasText(form, "BOTIQUINES 2/5"), "HUD actualizado durante la exploración");
                Key(dialog, Keys.I);
            }, () => Key(form, Keys.I));
            Key(form, Keys.E);
            Click(form, "ENFRENTAR");
            Require(HasText(form, "GUARDIÁN-01") && HasText(form, "125/125 HP") && HasText(form, "DAÑO 20"), "Atributos oficiales del guardián");
            Capture(form, "guardian-combate");
            Click(form, "DEFENDER");
            Click(form, "PAUSA");
            Click(form, "CONFIGURACIÓN");
            Click(form, "VOLVER");
            WithModal(form, "¿SALIR AL MENÚ?", dialog => Click(dialog, "CANCELAR"), () => Click(form, "SALIR AL MENÚ"));
            Click(form, "CONTINUAR");
            Require(HasText(form, "PA DISPONIBLES 2"), "Reanudar desde pausa conserva los PA");
            SaveAndResume("GUARDIÁN-01  /  TURNO 1");
            Require(HasText(form, "PA DISPONIBLES 2") && FindButton(form, "DESHACER ÚLTIMA ACCIÓN") is { Enabled: true },
                "Cargar conserva PA y defensa en cola");
            for (int action = 0; action < 2; action++) Click(form, "DEFENDER");
            Click(form, "FINALIZAR TURNO");
            Require(HasText(form, "Defensas efectivas: 3"), "Defensa contra ataques del guardián");
            SaveAndResume("Defensas efectivas: 3");
            Require(HasText(form, "Cadete 50/100 HP"), "Cargar conserva el resultado ya resuelto");
            Click(form, "CONTINUAR");
            random.Roll = 90;
            Capture(form, "combate-segundo-turno-con-kit");
            for (int turn = 0; turn < 3; turn++)
            {
                if (turn == 0) Click(form, "USAR KIT");
                else Click(form, "ATACAR");
                Click(form, "ATACAR");
                Click(form, "ATACAR");
                Click(form, "FINALIZAR TURNO");
                Click(form, "CONTINUAR");
            }
            Require(ControlsOf<TextBox>(form).Any(text => text.Text.Contains("GUARDIÁN-01 neutralizado")), "Confirmación de victoria");
            ExitRoom();

            Require(HasText(form, "Núcleo Central"), "Sala 18");
            Key(form, Keys.Right, 2);
            Key(form, Keys.Up);
            WithModal(form, "TRANSMISIÓN FINAL — IRIS", dialog =>
            {
                Require(ControlsOf<TextBox>(dialog).Single().Text.Contains("Los datos son compatibles con un traslado"),
                    "La transmisión conserva la incertidumbre sobre la tripulación");
                Capture(dialog, "final-transmision");
                Click(dialog, "CERRAR");
            }, () => Key(form, Keys.E));
            WithModal(form, "INVENTARIO", dialog =>
            {
                Require(ControlsOf<ListBox>(dialog).Single().Items.Count == 20, "18 documentos, chip y botiquines");
                Click(dialog, "CERRAR (I)");
            }, () => Key(form, Keys.I));
            Key(form, Keys.Down);
            Key(form, Keys.Right);
            string[] finalLines =
            [
                "Cadete, he recuperado los últimos registros del NÚCLEO ZERO.",
                "Los sensores confirman que la tripulación ya no se encuentra a bordo de la IRIS.",
                "Durante el último experimento se produjo una anomalía espacial. Las señales vitales desaparecieron simultáneamente.",
                "Todo indica que fueron trasladados a una ubicación desconocida. No puedo determinar su destino ni confirmar su estado actual.",
                "Sin embargo, la señal que provocó el incidente continúa activa.",
                "No estamos solos. Y nunca lo estuvimos."
            ];
            int finalLine = 0;
            WithModals(form, Enumerable.Repeat("JARVIS", finalLines.Length).ToArray(), dialog =>
            {
                Require(ControlsOf<TextBox>(dialog).Single().Text == finalLines[finalLine], "Orden y texto del desenlace");
                Require(!HasText(form, "MISIÓN COMPLETADA"), "La pantalla final espera el último diálogo");
                Capture(dialog, $"final-jarvis-{++finalLine:00}");
                Click(dialog, "CONTINUAR");
            }, () => Key(form, Keys.E));
            WaitFor(() => FindButton(form, "VOLVER AL MENÚ") is { Enabled: true }
                && Task.Run(repository.ListAsync).GetAwaiter().GetResult().Any(save => save.Id == entry.Id && save.Completed),
                "Misión completada y guardada automáticamente");
            Capture(form, "final-mision-completada");
            var ending = Task.Run(() => repository.LoadAsync(entry.Id)).GetAwaiter().GetResult();
            Require(ending.MissionComplete && ending.Room == 18 && ending.Kits == 1
                && ending.Rooms[17].DefeatedEnemies.SetEquals(["guardian-01"])
                && ending.Rooms.Values.Sum(room => room.ReadDocuments.Count) == 18
                && ending.SeenEvents.Count(id => id.StartsWith("JARVIS_S18_FINAL", StringComparison.Ordinal)) == finalLines.Length
                && ending.SeenEvents.Contains("JARVIS_S18_FINAL"), "Final, inventario y narración guardados en SQL");
            Click(form, "VOLVER AL MENÚ");
            Require(FindButton(form, "NUEVA PARTIDA") is not null, "Regreso al menú principal");
            LoadSavedGame("MISIÓN COMPLETADA");
            Require(HasText(form, "No estamos solos. Y nunca lo estuvimos."), "El guardado final restaura el desenlace");

            void WalkAroundDevice()
            {
                Key(form, Keys.Down);
                Key(form, Keys.Right, 2);
                Key(form, Keys.Up);
            }

            void CheckCloseMessage(string expected, Action close)
            {
                WithModal(form, "¿QUIERES SALIR?", dialog =>
                {
                    Require(ControlsOf<TextBox>(dialog).Single().Text == expected, "Mensaje de cierre según el guardado");
                    Click(dialog, "CANCELAR");
                }, close);
                Require(!form.IsDisposed, "Cancelar conserva la ventana");
            }

            void SaveAndResume(string title)
            {
                Click(form, "PAUSA");
                Click(form, "GUARDAR PARTIDA");
                WaitFor(() => HasText(form, "PARTIDA GUARDADA"), "Guardado manual de Última Transmisión");
                ExitWithoutWarning(form);
                LoadSavedGame(title);
            }

            void LoadSavedGame(string title)
            {
                Click(form, "CONTINUAR");
                WaitFor(() => ControlsOf<ListBox>(form).Any(), "Lista de partidas");
                var list = ControlsOf<ListBox>(form).Single();
                list.SelectedItem = list.Items.Cast<SavedGame>().Single(save => save.Id == entry.Id);
                Click(form, "CARGAR");
                WaitFor(() => HasText(form, title), title);
            }

            void ReadTerminal(params string[] titles)
            {
                Key(form, Keys.Right, 2);
                Key(form, Keys.Up);
                WithModals(form, titles, dialog => Click(dialog, "CERRAR"), () => Key(form, Keys.E));
            }

            void ExitRoom()
            {
                Key(form, Keys.Right, 2);
                Key(form, Keys.E);
            }

            void Fight()
            {
                Click(form, "ENFRENTAR");
                Click(form, "ATACAR");
                Click(form, "ATACAR");
                Click(form, "DEFENDER");
                Click(form, "FINALIZAR TURNO");
                Click(form, "CONTINUAR");
            }

            void FightWithCharge(bool useKit)
            {
                Click(form, "ENFRENTAR");
                var jarvis = ControlsOf<Button>(form).Single(button => button.Text.StartsWith("HABILIDAD JARVIS"));
                WithModal(form, "HABILIDAD JARVIS", dialog =>
                {
                    Click(dialog, "+");
                    Click(dialog, "CONFIRMAR");
                }, () => Press(jarvis, jarvis.Text));
                Click(form, "ATACAR");
                Click(form, "ATACAR");
                Click(form, "DEFENDER");
                Click(form, useKit ? "USAR KIT" : "DEFENDER");
                Click(form, "FINALIZAR TURNO");
                Click(form, "CONTINUAR");
            }
        }
        finally
        {
            foreach (var entry in Task.Run(repository.ListAsync).GetAwaiter().GetResult().Where(save => save.Name == name))
                Task.Run(() => repository.DeleteAsync(entry.Id)).GetAwaiter().GetResult();
        }
    }

    private static void Capture(Form form, string name)
    {
        var directory = Environment.GetEnvironmentVariable("NEXUS_TEST_CAPTURES");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, form.Bounds with { X = 0, Y = 0 });
        bitmap.Save(Path.Combine(directory, name + ".png"));
    }

    private static IEnumerable<T> ControlsOf<T>(Control root) where T : Control
    {
        foreach (Control control in root.Controls)
        {
            if (control is T match && match.Visible) yield return match;
            foreach (var descendant in ControlsOf<T>(control)) yield return descendant;
        }
    }

    private static Button? FindButton(Control page, string text) =>
        ControlsOf<Button>(page).FirstOrDefault(button => button.Text == text);

    private static bool HasText(Control page, string text) =>
        ControlsOf<Label>(page).Any(label => label.Text.Contains(text, StringComparison.Ordinal));

    private static bool IsExposed(Control control)
    {
        var middle = control.PointToScreen(new Point(control.Width / 2, control.Height / 2));
        for (var child = control; child.Parent is { } parent; child = parent)
        {
            var point = parent.PointToClient(middle);
            if (!parent.ClientRectangle.Contains(point) || parent.GetChildAtPoint(point, GetChildAtPointSkip.Invisible) != child)
                return false;
        }
        return true;
    }

    private static void Click(Control page, string text) => Press(FindButton(page, text), text);

    private static void ClickLast(Control page, string text) =>
        Press(ControlsOf<Button>(page).LastOrDefault(button => button.Text == text), text);

    private static void Press(Button? button, string name)
    {
        Require(button is { Enabled: true }, $"Botón activo: {name}");
        button!.PerformClick();
        Application.DoEvents();
    }

    private static void Key(Form form, Keys key, int count = 1)
    {
        var handler = form.GetType().GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (int i = 0; i < count; i++) handler.Invoke(form, [default(Message), key]);
        Application.DoEvents();
    }

    private static void ExitWithoutWarning(Form form)
    {
        bool warned = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 30 };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(open => open.Text == "¿SALIR AL MENÚ?");
            if (dialog is null) return;
            warned = true;
            Click(dialog, "CANCELAR");
        };
        timer.Start();
        Click(form, "SALIR AL MENÚ");
        Require(!warned && FindButton(form, "NUEVA PARTIDA") != null, "Salida directa sin aviso tras guardar");
    }

    private static void WithModal(Form owner, string title, Action<Form> handle, Action open) =>
        WithModals(owner, [title], handle, open);

    private static void WithModals(Form owner, string[] titles, Action<Form> handle, Action open)
    {
        Exception? failure = null;
        int handled = 0;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        using var timer = new System.Windows.Forms.Timer { Interval = 30 };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(form => form != owner && form.Text == titles[handled]);
            if (dialog?.Text != titles[handled] && DateTime.UtcNow < deadline) return;
            timer.Stop();
            try
            {
                Require(dialog?.Text == titles[handled], $"Ventana: {titles[handled]}");
                handle(dialog!);
                handled++;
                if (handled < titles.Length) timer.Start();
            }
            catch (Exception error)
            {
                failure = error;
                dialog?.Close();
            }
        };
        timer.Start();
        open();
        WaitFor(() => handled == titles.Length || failure != null, string.Join(", ", titles));
        if (failure != null) throw failure;
    }

    private static void WaitFor(Func<bool> ready, string description)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!ready() && DateTime.UtcNow < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
        Require(ready(), description);
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }

    private sealed class FixedRoll(int roll) : Random
    {
        public int Roll { get; set; } = roll;
        public override int Next(int maxValue) => Roll;
    }
}
