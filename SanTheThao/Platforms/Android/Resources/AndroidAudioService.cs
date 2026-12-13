using Android.Media;
using SanTheThao.Services;

namespace SanTheThao;

public class AndroidAudioService : IAudioService
{
    private MediaRecorder? _recorder;
    private string? _path;
    private DateTime _startedAt;
    private MediaPlayer? _player;

    public async Task<bool> StartRecordingAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.Microphone>();
        if (status != PermissionStatus.Granted) status = await Permissions.RequestAsync<Permissions.Microphone>();
        if (status != PermissionStatus.Granted) return false;

        StopPlayback();
        CancelRecording();

        _path = Path.Combine(FileSystem.CacheDirectory, $"voice-{Guid.NewGuid():N}.m4a");

#pragma warning disable CA1416, CS0618
        var rec = OperatingSystem.IsAndroidVersionAtLeast(31)
            ? new MediaRecorder(Android.App.Application.Context)
            : new MediaRecorder();
#pragma warning restore CA1416, CS0618

        try
        {
            rec.SetAudioSource(AudioSource.Mic);
            rec.SetOutputFormat(OutputFormat.Mpeg4);
            rec.SetAudioEncoder(AudioEncoder.Aac);
            rec.SetAudioEncodingBitRate(64000);
            rec.SetAudioSamplingRate(44100);
            rec.SetOutputFile(_path);
            rec.Prepare();
            rec.Start();
        }
        catch (Exception)
        {
            try { rec.Release(); } catch { }
            rec.Dispose();
            _path = null;
            return false;
        }

        _recorder = rec;
        _startedAt = DateTime.Now;
        return true;
    }

    public Task<(string? Path, int Seconds)> StopRecordingAsync()
    {
        var rec = _recorder;
        var path = _path;
        _recorder = null;
        _path = null;
        if (rec == null || path == null) return Task.FromResult<(string? Path, int Seconds)>((null, 0));

        var seconds = (int)Math.Round((DateTime.Now - _startedAt).TotalSeconds);
        try { rec.Stop(); }
        catch (Exception) { path = null; }   // thu quá ngắn thì Android báo lỗi khi dừng
        try { rec.Release(); } catch { }
        rec.Dispose();

        return Task.FromResult<(string? Path, int Seconds)>((path, seconds));
    }

    public void CancelRecording()
    {
        var rec = _recorder;
        var path = _path;
        _recorder = null;
        _path = null;
        if (rec == null) return;

        try { rec.Stop(); } catch { }
        try { rec.Release(); } catch { }
        rec.Dispose();
        try { if (path != null && File.Exists(path)) File.Delete(path); } catch { }
    }

    public Task PlayAsync(string url, Action onCompleted)
    {
        StopPlayback();

        var player = new MediaPlayer();
        player.Completion += (_, _) => { StopPlayback(); onCompleted(); };
        player.Error += (_, _) => { StopPlayback(); onCompleted(); };
        player.Prepared += (_, _) => player.Start();

        try
        {
            player.SetDataSource(url);
            player.PrepareAsync();
            _player = player;
        }
        catch (Exception)
        {
            player.Dispose();
            onCompleted();
        }
        return Task.CompletedTask;
    }

    public void StopPlayback()
    {
        var p = _player;
        _player = null;
        if (p == null) return;

        try { p.Stop(); } catch { }
        try { p.Release(); } catch { }
        p.Dispose();
    }
}