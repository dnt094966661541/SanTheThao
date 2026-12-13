using Microsoft.AspNetCore.SignalR.Client;

namespace SanTheThao.Services;

// Kết nối SignalR cho một phòng chat. Chỉ nhận tín hiệu, nội dung tin vẫn lấy qua đường dẫn thường.
public sealed class ChatHubClient : IAsyncDisposable
{
    private readonly HubConnection _conn;
    private readonly Guid _matchId;

    public event Action? NewMessage;
    public event Action? Changed;        // có tin vừa bị thu hồi, ghim hoặc bỏ ghim

    public bool IsConnected => _conn.State == HubConnectionState.Connected;

    public ChatHubClient(string baseUrl, string token, Guid matchId)
    {
        _matchId = matchId;

        _conn = new HubConnectionBuilder()
            .WithUrl($"{baseUrl}/hubs/chat", options =>
            {
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .WithAutomaticReconnect()
            .Build();

        _conn.On<Guid>("NewMessage", id =>
        {
            if (id == _matchId) NewMessage?.Invoke();
        });

        _conn.On<Guid>("MessageChanged", id =>
        {
            if (id == _matchId) Changed?.Invoke();
        });

        _conn.Reconnected += async _ =>
        {
            try { await _conn.InvokeAsync("JoinMatch", _matchId); } catch { }
            Changed?.Invoke();
        };
    }

    public async Task<bool> StartAsync()
    {
        try
        {
            await _conn.StartAsync();
            await _conn.InvokeAsync("JoinMatch", _matchId);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try { await _conn.StopAsync(); } catch { }
        await _conn.DisposeAsync();
    }
}