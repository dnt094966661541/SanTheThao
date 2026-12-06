namespace SanTheThao.Services;

// Mỗi lần đăng xuất, số này tăng lên. Các màn hình đang chạy ngầm thấy số đổi thì tự dừng.
public static class Session
{
    public static int Version { get; private set; }
    public static void Next() => Version++;
}