using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace WindowsForms;

internal enum MusicContext { None, Menu, Exploration, Combat, Guardian, Ending }

internal sealed class AudioManager : IDisposable
{
    private readonly System.Windows.Forms.Timer update = new() { Interval = 25 };
    private MusicContext requested;
    private MusicContext current;
    private Clip? musicClip;
    private Clip? sound;
    private Clip? voice;
    private readonly Queue<string> queuedVoices = new();
    private string? speaking;
    private double gain;
    private int music = 70;
    private int effects = 90;
    private int voiceVolume = 100;
    private long lastFootstep;

    public AudioManager() => update.Tick += (_, _) => Update();

    public int Music { get => music; set { music = value; ApplyMusicVolume(); } }
    public int Effects { get => effects; set { effects = value; sound?.SetVolume(value / 100d); } }
    public int Voice { get => voiceVolume; set { voiceVolume = value; voice?.SetVolume(value / 100d); } }

    public void SetMusic(MusicContext context)
    {
        if (requested == context) return;
        requested = context;
        update.Start();
        Update();
    }

    public void PlayEffect(string name)
    {
        sound?.Dispose();
        sound = Clip.Open("SFX", name, effects / 100d);
        if (sound is not null) update.Start();
    }

    public void PlayFootstep()
    {
        long now = Environment.TickCount64;
        if (now - lastFootstep < 120) return;
        lastFootstep = now;
        PlayEffect("footstep");
    }

    public void QueueVoice(string eventId, bool interrupt = true)
    {
        Trace.TraceInformation("JARVIS: {0}", eventId);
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
        voice?.Dispose();
        voice = null;
        speaking = null;
    }

    private void PlayNextVoice()
    {
        while (voice is null && queuedVoices.TryDequeue(out string? next))
        {
            voice = Clip.Open("JARVIS", next, voiceVolume / 100d);
            if (voice is not null) speaking = next;
        }
        ApplyMusicVolume();
        if (voice is not null) update.Start();
    }

    public void SilenceDialogue()
    {
        StopVoice();
        sound?.Dispose();
        sound = null;
    }

    private void Update()
    {
        if (voice?.Finished == true)
        {
            EndVoice();
            PlayNextVoice();
        }
        if (sound?.Finished == true)
        {
            sound.Dispose();
            sound = null;
        }
        if (musicClip?.Finished == true)
        {
            musicClip.Dispose();
            musicClip = null;
        }

        if (current != requested && musicClip is not null)
            gain = Math.Max(0, gain - .125);
        if (current != requested && (musicClip is null || gain == 0))
        {
            musicClip?.Dispose();
            current = requested;
            gain = 0;
            musicClip = current == MusicContext.None ? null : Clip.Open("Music",
                current.ToString().ToLowerInvariant() + "_theme", 0, loop: current != MusicContext.Ending);
        }
        if (current == requested && musicClip is not null)
            gain = Math.Min(1, gain + .125);

        ApplyMusicVolume();
        if (musicClip is null && sound is null && voice is null && current == requested) update.Stop();
        else if (musicClip is { Loop: true } && gain == 1 && current == requested && sound is null && voice is null)
            update.Stop();
    }

    private void ApplyMusicVolume() => musicClip?.SetVolume(music / 100d * gain * (voice is null ? 1 : .35));

    public void Dispose()
    {
        update.Dispose();
        musicClip?.Dispose();
        sound?.Dispose();
        voice?.Dispose();
    }

    private sealed class Clip(MediaPlayer player, MediaSource source, bool loop) : IDisposable
    {
        private volatile bool finished;
        public bool Finished => finished;
        public bool Loop { get; } = loop;

        public static Clip? Open(string folder, string name, double volume, bool loop = false)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", folder, name + ".mp3");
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

            var clip = new Clip(player!, source!, loop);
            if (TryAudio(() =>
            {
                player!.CommandManager.IsEnabled = false;
                player.IsLoopingEnabled = loop;
                player.Volume = volume;
                player.MediaEnded += (_, _) => clip.finished = true;
                player.MediaFailed += (_, error) =>
                {
                    Trace.TraceWarning("Audio {0}: {1}", name, error.ErrorMessage);
                    clip.finished = true;
                };
                player.Source = source;
                player.Play();
            })) return clip;

            clip.Dispose();
            return null;
        }

        public void SetVolume(double value) => TryAudio(() => player.Volume = value);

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
}
