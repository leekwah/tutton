using Microsoft.Win32;

namespace Tutton.Services;

/// <summary>
/// Windows에 로그인할 때 앱을 자동으로 실행할지. 현재 사용자의 Run 레지스트리 키에 실행 파일 경로를 적어 둔다.
/// 켜졌는지는 data.json에 따로 저장하지 않는다. 레지스트리와 서로 다른 값을 갖게 될 수 있기 때문이다.
/// </summary>
public sealed class StartupRegistration(string keyPath = StartupRegistration.RunKeyPath)
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Tutton";

    // 받은 파일 이름이 "Tutton (1).exe"처럼 바뀌어도 맞도록 실제로 실행 중인 파일의 경로를 쓴다.
    // 경로에 빈칸이 있어도 하나로 읽히도록 따옴표로 감싼다.
    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>실행 파일을 옮겨 예전 경로가 남아 있으면 실행되지 않으므로 꺼진 것으로 본다.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);
        if (enabled)
            key.SetValue(ValueName, Command);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}