using System.Text.Json;
using Windows.Media.Core;
using Windows.Media.Playback;
using WindowsForms;

internal static class AudioChecks
{
    public static void Run(bool silent)
    {
        if (silent)
        {
            string audioDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
            if (Directory.Exists(audioDirectory) && Directory.EnumerateFiles(audioDirectory, "*.mp3", SearchOption.AllDirectories).Any())
                throw new InvalidOperationException("La ejecución silenciosa requiere una salida sin MP3.");
        }
        else CheckAssets();
        CheckPreferences();
        var clips = new List<(string Name, TestClip Clip, bool Loop)>();
        int missingAttempts = 0;
        using var audio = new AudioManager((path, volume, loop) =>
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (name == "missing")
            {
                missingAttempts++;
                return null;
            }
            var clip = new TestClip { Volume = volume };
            clips.Add((name, clip, loop));
            return clip;
        });
        audio.SetMusic(MusicContext.Combat);
        Tick();
        var combat = clips.Single().Clip;
        combat.Position = TimeSpan.FromSeconds(17);
        audio.QueueVoice("first");
        audio.QueueVoice("second", interrupt: false);
        Require(Math.Abs(combat.Volume - .245) < .001 && clips.Count == 2, "atenuación y una sola voz");
        var first = clips.Last().Clip;
        audio.Music = 80;
        Require(Math.Abs(combat.Volume - .28) < .001, "cambio de música durante una voz");
        audio.Voice = 40;
        Require(first.Volume == .4, "cambio de volumen de voz activa");
        audio.Voice = 0;
        audio.QueueVoice("muted");
        Require(first.Disposed && combat.Volume == .8 && clips.Count == 2, "voz muda sin atenuación ni cola");
        audio.Voice = 100;
        audio.QueueVoice("third");
        audio.QueueVoice("fourth", interrupt: false);
        audio.SkipVoice("third");
        Require(clips.Last().Name == "fourth", "saltar voz avanza la cola");
        clips.Last().Clip.Finished = true;
        Tick();
        Require(combat.Volume == .8, "restauración al terminar");
        audio.QueueVoice("document");
        var voice = clips.Last().Clip;
        audio.PlayEffect("button_click");
        var effect = clips.Last().Clip;
        audio.BeginDocument();
        Require(combat.Paused && voice.Disposed && effect.Disposed && clips.Last().Name == "exploration_theme",
            "solo exploración durante la lectura");
        var reading = clips.Last().Clip;
        audio.QueueVoice("ignored");
        Require(clips.Last().Clip == reading, "lectura sin voz");
        audio.EndDocument();
        Require(reading.Disposed && !combat.Paused && combat.Position == TimeSpan.FromSeconds(17)
            && clips.Count(entry => entry.Name == "combat_theme") == 1, "combate recupera la misma pista y posición");
        audio.QueueVoice("missing");
        audio.QueueVoice("missing");
        Require(missingAttempts == 1, "archivo ausente sin reintentos");
        audio.QueueVoice("corrupt");
        var failed = clips.Last().Clip;
        failed.Failed = failed.Finished = true;
        Tick();
        int total = clips.Count;
        audio.QueueVoice("corrupt");
        Require(failed.Disposed && clips.Count == total && combat.Volume == .8, "error asíncrono liberado y sin reintentos");
        combat.Failed = combat.Finished = true;
        Tick();
        Require(combat.Disposed, "fallo de música en un bucle estable");
        audio.SetMusic(MusicContext.Ending);
        Tick();
        Require(clips.Last().Name == "ending_theme" && !clips.Last().Loop, "desenlace sin bucle");
        clips.Last().Clip.Finished = true;
        Tick();
        total = clips.Count;
        audio.SetMusic(MusicContext.Ending);
        Tick();
        Require(total == clips.Count, "desenlace sin repetición en el mismo contexto");
        Console.WriteLine("OK: inventario y preferencias de audio, transiciones, voces, fundidos y errores simulados.");

        void Tick() { for (int i = 0; i < 18; i++) audio.Update(); }
    }

    private static void CheckAssets()
    {
        var catalog = new NarrativeCatalog();
        var root = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
        using var stream = typeof(NarrativeCatalog).Assembly.GetManifestResourceStream("Narrativa.jarvis_dialogos.json")!;
        using var json = JsonDocument.Parse(stream);
        var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in json.RootElement.EnumerateArray())
        {
            string id = line.GetProperty("id").GetString()!;
            Require(catalog.FindLine(id) is not null, $"ID oficial: {id}");
            Require((line.GetProperty("voz_pendiente").GetBoolean() ? pending : recorded).Add(id),
                $"ID único: {id}");
        }
        Require(pending.SetEquals(["JARVIS_S18_FINAL_SENAL", "JARVIS_S18_FINAL"]), "voces pendientes");
        Require(recorded.Count == 38 && recorded.SetEquals(Files("JARVIS")), "38 voces por ID");
        Require(Files("Music").ToHashSet().SetEquals(["menu_theme", "exploration_theme", "combat_theme", "guardian_theme", "ending_theme"]), "cinco pistas");
        Require(Files("SFX").ToHashSet().SetEquals(["startup", "button_click", "footstep"]), "tres efectos");

        IEnumerable<string> Files(string folder) => Directory.EnumerateFiles(Path.Combine(root, folder), "*.mp3")
            .Select(path =>
            {
                Require(new FileInfo(path).Length > 0, $"MP3 no vacío: {path}");
                return Path.GetFileNameWithoutExtension(path);
            });
    }

    private static void CheckPreferences()
    {
        string directory = Path.Combine(Path.GetTempPath(), "nexus-audio-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "audio.json");
        try
        {
            Require(AudioPreferences.Load(path) == AudioPreferences.Defaults, "preferencias ausentes");
            var preferences = new AudioPreferences(21, 0, 65);
            preferences.Save(path);
            Require(AudioPreferences.Load(path) == preferences, "preferencias guardadas y recargadas");
            foreach (string bad in new[] { "{", "{}", """{"Music":101,"Effects":0,"Voice":60}""" })
            {
                File.WriteAllText(path, bad);
                Require(AudioPreferences.Load(path) == AudioPreferences.Defaults, "preferencias dañadas");
            }
        }
        finally
        {
            File.Delete(path);
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    internal static void CheckPlayback()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "Music"), "*.mp3")
            .Concat(new[] { Path.Combine(root, "JARVIS", "JARVIS_APP_001.mp3"), Path.Combine(root, "SFX", "button_click.mp3") }))
        {
            using var player = new MediaPlayer { Volume = .15, CommandManager = { IsEnabled = false } };
            using var source = MediaSource.CreateFromUri(new Uri(file));
            player.Source = source;
            player.Play();
            bool advanced = SpinWait.SpinUntil(() => player.PlaybackSession.Position > TimeSpan.FromMilliseconds(20), 5000);
            Require(advanced, $"reproducción de {Path.GetFileName(file)}");
        }
        Console.WriteLine("OK: MediaPlayer avanzó al reproducir las cinco pistas, una voz y un efecto.");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException($"Audio: {description}");
    }

    private sealed class TestClip : IAudioClip
    {
        public bool Finished { get; set; }
        public bool Failed { get; set; }
        public bool Disposed { get; private set; }
        public bool Paused { get; private set; }
        public double Volume { get; set; }
        public TimeSpan Position { get; set; }
        public void SetVolume(double value) => Volume = value;
        public void Pause() { Paused = true; Volume = 0; }
        public void Resume() => Paused = false;
        public void Dispose() => Disposed = true;
    }
}
