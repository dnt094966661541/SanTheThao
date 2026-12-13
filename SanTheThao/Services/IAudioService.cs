namespace SanTheThao.Services;

public interface IAudioService
{
    Task<bool> StartRecordingAsync();                         // false nếu chưa có quyền micro
    Task<(string? Path, int Seconds)> StopRecordingAsync();   // tệp ghi âm (null nếu lỗi hoặc quá ngắn)
    void CancelRecording();
    Task PlayAsync(string url, Action onCompleted);
    void StopPlayback();
}