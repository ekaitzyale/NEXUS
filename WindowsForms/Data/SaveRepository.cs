using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WindowsForms;

internal sealed record SavedGame(Guid Id, string Name, DateTime SavedAt, int Phase, int Room, bool Completed)
{
    public override string ToString() =>
        $"{Name}  ·  FASE {Phase} / SALA {Room:00}{(Completed ? "  ·  FASE COMPLETADA" : "")}  ·  {SavedAt.ToLocalTime():dd/MM/yyyy HH:mm}";
}

internal sealed class SaveRepository(string connectionString)
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true
    };

    public const string LocalConnection =
        @"Server=lpc:.\SQLEXPRESS;Database=NexusIris;Integrated Security=True;Encrypt=Optional;TrustServerCertificate=True;Connect Timeout=5";

    public static string InstalledConnection()
    {
        if (Environment.GetEnvironmentVariable("NEXUS_SQL_CONNECTION") is { } configured) return configured;
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "nexus-sql-server.txt");
            if (!File.Exists(path)) return LocalConnection;
            string server = File.ReadAllText(path).Trim();
            if (server is not ("lpc:." or @"(localdb)\MSSQLLocalDB")
                && !System.Text.RegularExpressions.Regex.IsMatch(server, @"\Alpc:\.\\[a-zA-Z0-9_]+\z"))
                return LocalConnection;
            return new SqlConnectionStringBuilder(LocalConnection) { DataSource = server }.ConnectionString;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return LocalConnection;
        }
    }

    public async Task SaveAsync(GameSession session, bool create = false)
    {
        if (!session.IsValidSave()) throw new InvalidDataException("El estado de la partida no es válido.");
        var revision = session.SavedRevision;
        if (!create && revision is null) throw new InvalidDataException("Carga la partida antes de guardarla.");
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = create
            ? """
                INSERT INTO dbo.Partida (Id, Cadete, Fase, Sala, FaseCompletada, Estado)
                OUTPUT inserted.FechaGuardado
                VALUES (@id, @name, @phase, @room, @completed, @state);
                """
            : """
                DECLARE @now datetime2(3) = SYSUTCDATETIME();
                UPDATE dbo.Partida SET FechaGuardado = CASE WHEN @now > FechaGuardado THEN @now
                    ELSE DATEADD(millisecond, 1, FechaGuardado) END, Fase = @phase, Sala = @room,
                    FaseCompletada = @completed, Estado = @state
                OUTPUT inserted.FechaGuardado
                WHERE Id = @id AND FechaGuardado = @revision;
                """;
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = session.Id;
        if (create) command.Parameters.Add("@name", SqlDbType.NVarChar, 60).Value = session.Name;
        else command.Parameters.Add(new SqlParameter("@revision", SqlDbType.DateTime2) { Scale = 3, Value = revision!.Value });
        command.Parameters.Add("@phase", SqlDbType.TinyInt).Value = session.Phase;
        command.Parameters.Add("@room", SqlDbType.TinyInt).Value = session.Room;
        command.Parameters.Add("@completed", SqlDbType.Bit).Value = session.PhaseComplete;
        command.Parameters.Add("@state", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(session);
        if (await command.ExecuteScalarAsync() is not DateTime savedRevision)
            throw new InvalidDataException("La partida se modificó en otra sesión o fue eliminada. Vuelve a cargarla antes de guardar.");
        await transaction.CommitAsync();
        session.SavedRevision = savedRevision;
    }

    public async Task<IReadOnlyList<SavedGame>> ListAsync()
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Cadete, FechaGuardado, Fase, Sala, FaseCompletada
            FROM dbo.Partida ORDER BY FechaGuardado DESC, Id;
            """;
        await using var reader = await command.ExecuteReaderAsync();
        var saves = new List<SavedGame>();
        while (await reader.ReadAsync())
        {
            saves.Add(new SavedGame(reader.GetGuid(0), reader.GetString(1),
                DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc), reader.GetByte(3), reader.GetByte(4), reader.GetBoolean(5)));
        }
        return saves;
    }

    public async Task<GameSession> LoadAsync(Guid id)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Cadete, Fase, Sala, FaseCompletada, Estado, FechaGuardado FROM dbo.Partida WHERE Id = @id;";
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidDataException("La partida ya no existe.");
        var session = ReadSession(reader.GetString(4));
        if (session is null || session.Id != id || !session.IsValidSave()
            || session.Name != reader.GetString(0) || session.Phase != reader.GetByte(1)
            || session.Room != reader.GetByte(2) || session.PhaseComplete != reader.GetBoolean(3))
            throw new InvalidDataException("El estado guardado no es válido.");
        session.SavedRevision = reader.GetDateTime(5);
        return session;
    }

    internal static GameSession? ReadSession(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var state = document.RootElement;
            string[] required = ["Phase", "Room", "X", "Y", "Hp", "Kits", "Charges",
                "CompletedPhases", "Flags", "SeenEvents", "PendingEvents", "Rooms"];
            if (state.ValueKind != JsonValueKind.Object || required.Any(name => !state.TryGetProperty(name, out _)))
                throw new InvalidDataException("Faltan datos obligatorios en la partida guardada.");
            return state.Deserialize<GameSession>(ReadOptions);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("El formato de la partida guardada no es válido.", error);
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM dbo.Partida WHERE Id = @id;";
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        await command.ExecuteNonQueryAsync();
    }
}
