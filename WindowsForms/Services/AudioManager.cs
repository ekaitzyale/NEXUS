using System.Diagnostics;
#if NEXUS_AUDIO
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
#endif

namespace WindowsForms;

internal enum MusicContext { None, Menu, Exploration, Combat, Guardian, Ending }

internal interface IAudioClip : IDisposable
{
    bool Finished { get; }
    bool Failed { get; }
    void SetVolume(double value);
    void Pause();
    void Resume();
}

internal sealed class AudioManager : IDisposable
{
    private readonly System.Windows.Forms.Timer? update;
    private MusicContext requested;
    private MusicContext current;
    private IAudioClip? musicClip;
    private IAudioClip? suspendedMusic;
    private IAudioClip? sound;
    private string? soundName;
    private IAudioClip? voice;
    private readonly Func<string, double, bool, IAudioClip?>? openClip;
    private readonly HashSet<string> unavailable = new(StringComparer.Ordinal);
    private MusicContext? readingReturn;
    private readonly Queue<string> queuedVoices = new();
    private string? speaking;
    private double gain;
    private int music = 70;
    private int effects = 90;
    private int voiceVolume = 100;
    private long lastFootstep;

#if NEXUS_AUDIO
    internal static bool PlaybackEnabled => true;
    public AudioManager() : this(Clip.Open) { }
#else
    internal static bool PlaybackEnabled => false;
    public AudioManager() { }
#endif

    internal AudioManager(Func<string, double, bool, IAudioClip?> openClip)
    {
        this.openClip = openClip;
        update = new System.Windows.Forms.Timer { Interval = 25 };
        update.Tick += (_, _) => Update();
    }

    public int Music { get => music; set { music = value; ApplyMusicVolume(); } }
    public int Effects { get => effects; set { effects = value; sound?.SetVolume(value / 100d); } }
    public int Voice
    {
        get => voiceVolume;
        set
        {
            voiceVolume = value;
            if (value == 0) StopVoice();
            else voice?.SetVolume(value / 100d);
            ApplyMusicVolume();
        }
    }

    public void Apply(AudioPreferences preferences)
    {
        Music = preferences.Music;
        Effects = preferences.Effects;
        Voice = preferences.Voice;
    }

    public void SetMusic(MusicContext context)
    {
        if (update is null || requested == context) return;
        requested = context;
        Wake();
        Update();
    }

    public void PlayEffect(string name)
    {
        if (update is null) return;
        ReleaseSound();
        sound = effects == 0 ? null : Open("SFX", name, effects / 100d);
        soundName = name;
        if (sound is not null) Wake();
    }

    public void PlayFootstep()
    {
        if (update is null) return;
        long now = Environment.TickCount64;
        if (now - lastFootstep < 120) return;
        lastFootstep = now;
        PlayEffect("footstep");
    }

    public void QueueVoice(string eventId, bool interrupt = true)
    {
        if (update is null) return;
        Trace.TraceInformation("JARVIS: {0}", eventId);
        if (voiceVolume == 0 || readingReturn is not null) return;
        if (interrupt) StopVoice();
        queuedVoices.Enqueue(eventId);
        PlayNextVoice();
    }

    public void SkipVoice(string eventId)
    {
        int count = queuedVoices.Count;
        for (int index = 0; index < count; index++)
        {
            string next = queuedVoices.Dequeue();
            if (next != eventId) queuedVoices.Enqueue(next);
        }
        if (speaking != eventId) return;
        EndVoice();
        PlayNextVoice();
    }

    public void StopVoice()
    {
        queuedVoices.Clear();
        EndVoice();
        ApplyMusicVolume();
    }

    private void EndVoice()
    {
        if (voice is not null && speaking is not null) ReleaseFailed(voice, "JARVIS", speaking);
        voice = null;
        speaking = null;
    }

    private void PlayNextVoice()
    {
        while (voice is null && queuedVoices.TryDequeue(out string? next))
        {
            voice = Open("JARVIS", next, voiceVolume / 100d);
            if (voice is not null) speaking = next;
        }
        ApplyMusicVolume();
        if (voice is not null) Wake();
    }

    public void SilenceDialogue()
    {
        StopVoice();
        ReleaseSound();
    }

    private void ReleaseSound()
    {
        if (sound is not null && soundName is not null) ReleaseFailed(sound, "SFX", soundName);
        sound = null;
        soundName = null;
    }

    public void BeginDocument()
    {
        if (update is null) return;
        SilenceDialogue();
        readingReturn = requested;
        if (current == MusicContext.Exploration && requested == current) return;
        if (current == requested && current is MusicContext.Combat or MusicContext.Guardian)
        {
            suspendedMusic = musicClip;
            suspendedMusic?.Pause();
        }
        else musicClip?.Dispose();

        current = requested = MusicContext.Exploration;
        gain = 1;
        musicClip = OpenMusic(current, music / 100d);
        Wake();
    }

    public void EndDocument()
    {
        if (readingReturn is not { } desired) return;
        readingReturn = null;
        if (desired == MusicContext.Exploration) return;
        musicClip?.Dispose();
        musicClip = suspendedMusic;
        suspendedMusic = null;
        current = musicClip is null ? MusicContext.None : desired;
        requested = desired;
        ApplyMusicVolume();
        if (musicClip is { Finished: false }) musicClip.Resume();
        Wake();
        Update();
    }

    private void Wake()
    {
        if (update is null) return;
        update.Interval = 25;
        update.Start();
    }

    internal void Update()
    {
        if (update is null) return;
        if (voice?.Finished == true)
        {
            EndVoice();
            PlayNextVoice();
        }
        if (sound?.Finished == true)
        {
            ReleaseSound();
        }
        if (musicClip?.Finished == true)
        {
            ReleaseFailed(musicClip, "Music", MusicName(current));
            musicClip = null;
        }

        if (current != requested && musicClip is not null)
            gain = Math.Max(0, gain - .125);
        if (current != requested && (musicClip is null || gain == 0))
        {
            musicClip?.Dispose();
            current = requested;
            gain = 0;
            musicClip = OpenMusic(current, 0);
        }
        if (current == requested && musicClip is not null)
            gain = Math.Min(1, gain + .125);

        ApplyMusicVolume();
        if (musicClip is null && sound is null && voice is null && current == requested) update.Stop();
        else if (gain == 1 && current == requested && sound is null && voice is null)
            update.Interval = 250;
    }

    private IAudioClip? OpenMusic(MusicContext context, double volume) =>
        context == MusicContext.None ? null : Open("Music", MusicName(context),
            volume, loop: context != MusicContext.Ending);

    private static string MusicName(MusicContext context) => context.ToString().ToLowerInvariant() + "_theme";

    private IAudioClip? Open(string folder, string name, double volume, bool loop = false)
    {
        string path = Path.Combine(folder, name + ".mp3");
        if (unavailable.Contains(path)) return null;
        var clip = openClip?.Invoke(path, volume, loop);
        if (clip is null) unavailable.Add(path);
        return clip;
    }

    private void ReleaseFailed(IAudioClip clip, string folder, string name)
    {
        if (clip.Failed) unavailable.Add(Path.Combine(folder, name + ".mp3"));
        clip.Dispose();
    }

    private void ApplyMusicVolume() => musicClip?.SetVolume(music / 100d * gain * (voice is null ? 1 : .35));

    public void Dispose()
    {
        update?.Dispose();
        musicClip?.Dispose();
        suspendedMusic?.Dispose();
        sound?.Dispose();
        voice?.Dispose();
    }

#if NEXUS_AUDIO
    private sealed class Clip(MediaPlayer player, MediaSource source) : IAudioClip
    {
        private volatile bool finished;
        public bool Finished => finished;
        private volatile bool failed;
        public bool Failed => failed;

        public static Clip? Open(string name, double volume, bool loop)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", name);
            if (!File.Exists(path)) return null;

            MediaPlayer? player = null;
            MediaSource? source = null;
            if (!TryAudio(() =>
            {
                player = new MediaPlayer();
                source = MediaSource.CreateFromUri(new Uri(path));
            }))
            {
                if (player is not null) TryAudio(player.Dispose);
                return null;
            }

            var clip = new Clip(player!, source!);
            if (TryAudio(() =>
            {
                player!.CommandManager.IsEnabled = false;
                player.IsLoopingEnabled = loop;
                player.Volume = volume;
                player.MediaEnded += (_, _) => clip.finished = true;
                player.MediaFailed += (_, error) =>
                {
                    Trace.TraceWarning("Audio {0}: {1}", name, error.ErrorMessage);
                    clip.failed = true;
                    clip.finished = true;
                };
                player.Source = source;
                player.Play();
            })) return clip;

            clip.Dispose();
            return null;
        }

        public void SetVolume(double value) => TryAudio(() => player.Volume = value);
        public void Pause() => TryAudio(() => { player.Volume = 0; player.Pause(); });
        public void Resume() => TryAudio(player.Play);

        public void Dispose()
        {
            TryAudio(player.Dispose);
            TryAudio(source.Dispose);
        }
    }

    private static bool TryAudio(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (error is COMException or IOException or UnauthorizedAccessException
            or InvalidOperationException or NotSupportedException or TypeLoadException or DllNotFoundException)
        {
            Trace.TraceWarning("Audio: {0}", error.Message);
            return false;
        }
    }
#endif
}
