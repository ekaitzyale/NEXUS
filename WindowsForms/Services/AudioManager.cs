using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace WindowsForms;

internal sealed class AudioManager : IDisposable
{
    private MediaPlayer? player;
    private MediaSource? menuSource;
    private int music = 70;

    public int Music
    {
        get => music;
        set
        {
            music = value;
            if (player is not null) TryAudio(() => player.Volume = music / 100d);
        }
    }

    public int Effects { get; set; } = 90;
    public int Voice { get; set; } = 100;

    public void QueueVoice(string eventId) => Trace.TraceInformation("JARVIS: {0}", eventId);

    public void PlayMenuMusic()
    {
        if (menuSource is not null) return;
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", "Music", "menu_theme.mp3");
        if (!File.Exists(path)) return;

        if (!TryAudio(() =>
        {
            if (player is null)
            {
                player = new MediaPlayer();
                player.CommandManager.IsEnabled = false;
                player.IsLoopingEnabled = true;
                player.MediaFailed += (_, error) => Trace.TraceWarning("Música del menú: {0}", error.ErrorMessage);
            }

            player.Volume = music / 100d;
            menuSource = MediaSource.CreateFromUri(new Uri(path));
            player.Source = menuSource;
            player.Play();
        })) StopMenuMusic();
    }

    public void StopMenuMusic()
    {
        if (menuSource is null) return;
        if (player is not null)
        {
            TryAudio(player.Pause);
            TryAudio(() => player.Source = null);
        }
        TryAudio(menuSource.Dispose);
        menuSource = null;
    }

    public void Dispose()
    {
        StopMenuMusic();
        if (player is not null) TryAudio(player.Dispose);
        player = null;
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
            Trace.TraceWarning("Música del menú: {0}", error.Message);
            return false;
        }
    }
}
