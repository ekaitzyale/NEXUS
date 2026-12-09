using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.Win32;

namespace Nexus.Setup;

internal static class Program
{
    private const string ProductName = "NEXUS : PROTOCOLO IRIS";
    private const string Title = "Instalador de " + ProductName;
    private const string LocalDb = @"(localdb)\MSSQLLocalDB";
    private const string MsiUrl = "https://download.microsoft.com/download/3/8/d/38de7036-2433-4207-8eae-06e247e17b25/SqlLocalDB.msi";
    private const string MsiSha256 = "224D483992EF60368DAC70CEA174DCFAF43A3CA06ADA331C67DC6119A26490F6";

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.SequenceEqual(["--verify-package"]))
            {
                using var payload = OpenPayload();
                using var archive = new ZipArchive(payload);
                VerifyPayload(archive);
                Console.WriteLine($"Paquete válido: {archive.Entries.Count} entradas.");
                return 0;
            }

            if (!Environment.Is64BitOperatingSystem || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                throw new PlatformNotSupportedException("Se requiere Windows x64 compatible con .NET 10.");

            using var mutex = new Mutex(true, "Local\\NexusIrisSetup", out bool first);
            if (!first) throw new InvalidOperationException("Ya hay una instalación de NEXUS en curso.");
            if (MessageBox.Show($"Se instalará {ProductName} para tu cuenta de Windows. Si hace falta SQL Server Express LocalDB, se descargará desde Microsoft y Windows pedirá permiso de administrador.",
                    Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return 0;

            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "NexusIris");
            string selection = Path.Combine(root, "sql-server.txt");
            string server = SelectServerAsync(selection).GetAwaiter().GetResult();
            Console.WriteLine("Preparando la base de partidas...");
            InitializeAsync(server, "NexusIris").GetAwaiter().GetResult();
            string game = InstallGame(root, server);
            CreateShortcut(game);
            File.WriteAllText(selection, server);
            if (MessageBox.Show($"{ProductName} está instalado. Puedes iniciarlo desde el acceso directo del escritorio. ¿Quieres jugar ahora?",
                    Title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(game) { WorkingDirectory = Path.GetDirectoryName(game)!, UseShellExecute = true });
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            if (args.Length == 0) MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static async Task<string> SelectServerAsync(string selection)
    {
        if (File.Exists(selection))
        {
            string previous = File.ReadAllText(selection).Trim();
            if (!await ProbeAsync(previous, "NexusIris"))
                throw new InvalidOperationException("No se puede abrir la base que ya usa NEXUS. Comprueba que la instancia esté iniciada y que esta cuenta de Windows conserve acceso. Se han conservado las partidas.");
            return previous;
        }

        string[] serverInstances = GetServerInstances().ToArray();
        string[] candidates = HasLocalDb() ? [.. serverInstances, LocalDb] : serverInstances;
        foreach (string candidate in candidates)
            if (await ProbeAsync(candidate, "NexusIris")) return candidate;

        foreach (string candidate in serverInstances)
            if (await CanCreateAsync(candidate)) return candidate;

        if (!HasLocalDb()) await InstallLocalDbAsync();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (await ProbeAsync(LocalDb, "master")) return LocalDb;
            await Task.Delay(1000);
        }
        throw new InvalidOperationException("SQL Server Express LocalDB no pudo iniciarse. Si Windows pidió reiniciar, reinicia el equipo y vuelve a abrir el instalador.");
    }

    private static IEnumerable<string> GetServerInstances()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL");
        foreach (string instance in (key?.GetValueNames() ?? []).OrderByDescending(name => name == "SQLEXPRESS"))
            yield return instance == "MSSQLSERVER" ? "lpc:." : @"lpc:.\" + instance;
    }

    private static bool HasLocalDb()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions");
        return key?.GetSubKeyNames().Any(name => Version.TryParse(name, out var v) && v.Major >= 13) == true;
    }

    private static SqlConnection Connect(string server, string database) => new(new SqlConnectionStringBuilder
    {
        DataSource = server, InitialCatalog = database, IntegratedSecurity = true,
        TrustServerCertificate = true, Encrypt = SqlConnectionEncryptOption.Optional, ConnectTimeout = 8,
        Pooling = false
    }.ConnectionString);

    private static async Task<bool> ProbeAsync(string server, string database)
    {
        try
        {
            await using var connection = Connect(server, database);
            await connection.OpenAsync();
            return Version.Parse(connection.ServerVersion).Major >= 13;
        }
        catch (SqlException) { return false; }
    }

    private static async Task<bool> CanCreateAsync(string server)
    {
        try
        {
            await using var connection = Connect(server, "master");
            await connection.OpenAsync();
            if (Version.Parse(connection.ServerVersion).Major < 13) return false;
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT HAS_PERMS_BY_NAME(NULL, NULL, 'CREATE ANY DATABASE');";
            return await command.ExecuteScalarAsync() is 1;
        }
        catch (SqlException) { return false; }
    }

    internal static async Task InitializeAsync(string server, string database)
    {
        if (database != "NexusIris" && !System.Text.RegularExpressions.Regex.IsMatch(database, @"\ANexusIrisTest_[a-zA-Z0-9]+\z"))
            throw new ArgumentException("Nombre de base no admitido.");
        await using var connection = Connect(server, "master");
        using var script = new StreamReader(OpenResource("Nexus.Setup.Schema.sql"));
        string schema = (await script.ReadToEndAsync()).Replace("NexusIris", database, StringComparison.Ordinal);

        // Existing saves only need access to their table. Avoid requiring access to master in that case.
        if (!await TableExistsAsync(server, database))
        {
            await connection.OpenAsync();
            foreach (string batch in System.Text.RegularExpressions.Regex.Split(schema, @"(?im)^\s*GO\s*$"))
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                using var command = connection.CreateCommand();
                command.CommandText = batch;
                await command.ExecuteNonQueryAsync();
            }
        }

        await using var game = Connect(server, database);
        await game.OpenAsync();
        using var check = game.CreateCommand();
        check.CommandText = """
            SELECT TOP (0) Id, Cadete, FechaGuardado, Fase, Sala, FaseCompletada, Estado FROM dbo.Partida;
            SELECT CASE WHEN HAS_PERMS_BY_NAME('dbo.Partida', 'OBJECT', 'INSERT') = 1
                AND HAS_PERMS_BY_NAME('dbo.Partida', 'OBJECT', 'UPDATE') = 1
                AND HAS_PERMS_BY_NAME('dbo.Partida', 'OBJECT', 'DELETE') = 1 THEN 1 ELSE 0 END;
            """;
        using var reader = await check.ExecuteReaderAsync();
        if (!await reader.NextResultAsync() || !await reader.ReadAsync() || reader.GetInt32(0) != 1)
            throw new InvalidOperationException("La cuenta de Windows no tiene permiso para guardar y eliminar partidas en la base existente.");
    }

    private static async Task<bool> TableExistsAsync(string server, string database)
    {
        if (!await ProbeAsync(server, database)) return false;
        await using var connection = Connect(server, database);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT OBJECT_ID(N'dbo.Partida', N'U');";
        return await command.ExecuteScalarAsync() is int;
    }

    private static async Task InstallLocalDbAsync()
    {
        if (MessageBox.Show("SQL Server Express LocalDB es un componente de Microsoft. Al continuar, aceptas sus términos de licencia y Windows solicitará permisos para instalarlo.",
                Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
            throw new OperationCanceledException("Instalación cancelada antes de instalar SQL Server Express LocalDB.");
        Console.WriteLine("Descargando SQL Server Express LocalDB desde Microsoft...");
        string msi = Path.Combine(Path.GetTempPath(), $"Nexus-LocalDB-{Guid.NewGuid():N}.msi");
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            byte[] data = await client.GetByteArrayAsync(MsiUrl);
            if (Convert.ToHexString(SHA256.HashData(data)) != MsiSha256)
                throw new InvalidDataException("El instalador descargado de Microsoft no coincide con la versión verificada.");
            await File.WriteAllBytesAsync(msi, data);
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"))
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
            };
            foreach (string argument in new[] { "/i", msi, "/qn", "/norestart", "IACCEPTSQLLOCALDBLICENSETERMS=YES" })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("No se pudo iniciar Windows Installer.");
            await process.WaitForExitAsync();
            if (process.ExitCode is 3010 or 1641)
                throw new InvalidOperationException("LocalDB requiere reiniciar Windows. Después del reinicio, ejecuta el instalador de NEXUS de nuevo.");
            if (process.ExitCode != 0) throw new InvalidOperationException($"Windows Installer no completó la instalación de LocalDB. Código: {process.ExitCode}.");
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("Se canceló el permiso de administrador. Ejecuta el instalador de nuevo y acepta la solicitud de Windows.", error);
        }
        finally
        {
            try { File.Delete(msi); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string InstallGame(string root, string server)
    {
        using var payload = OpenPayload();
        string version = Convert.ToHexString(SHA256.HashData(payload))[..16];
        payload.Position = 0;
        using var archive = new ZipArchive(payload);
        VerifyPayload(archive);
        string destination = Path.Combine(root, "app-" + version);
        string game = Path.Combine(destination, "WindowsForms.exe");
        if (!File.Exists(game)) archive.ExtractToDirectory(destination, overwriteFiles: true);
        File.WriteAllText(Path.Combine(destination, "nexus-sql-server.txt"), server);
        return game;
    }

    private static void VerifyPayload(ZipArchive archive)
    {
        if (archive.GetEntry("WindowsForms.exe") is null || archive.GetEntry("coreclr.dll") is null
            || archive.Entries.Any(entry => entry.Name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("El paquete de NEXUS está incompleto o contiene audio fuera del alcance de distribución.");
    }

    private static Stream OpenPayload() => OpenResource("Nexus.Setup.Game.zip");

    private static Stream OpenResource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        ?? throw new InvalidDataException("Falta un recurso del instalador. Vuelve a descargar el ejecutable.");

    private static void CreateShortcut(string game)
    {
        Type shellClass = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
        dynamic shell = Activator.CreateInstance(shellClass)!;
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        dynamic shortcut = shell.CreateShortcut(Path.Combine(desktop, "NEXUS - PROTOCOLO IRIS.lnk"));
        try
        {
            shortcut.TargetPath = game;
            shortcut.Description = ProductName;
            shortcut.WorkingDirectory = Path.GetDirectoryName(game);
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
