using System.Diagnostics;
using System.Text.Json;

namespace WindowsForms;

internal sealed record AudioPreferences(int Music, int Effects, int Voice)
{
    public static AudioPreferences Defaults { get; } = new(70, 90, 100);
    public static string LocalPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexusIris", "audio.json");

    private static readonly JsonSerializerOptions ReadOptions = new() { RespectRequiredConstructorParameters = true };

    public static AudioPreferences Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var values = JsonSerializer.Deserialize<AudioPreferences>(stream, ReadOptions);
            return values is { Music: >= 0 and <= 100, Effects: >= 0 and <= 100, Voice: >= 0 and <= 100 }
                ? values : Defaults;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return Defaults;
        }
    }

    public void Save(string path)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Preferencias de audio: {0}", error.Message);
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
    }
}
