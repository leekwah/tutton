using Microsoft.Win32;

namespace Tutton.Services;

/// <summary>Windows 설정의 "개인 설정 > 색"에서 앱을 어둡게 보이게 했는지 읽는다.</summary>
public static class WindowsMode
{
    /// <summary>이 설정이 바뀌면 Windows가 모든 창에 WM_SETTINGCHANGE와 함께 보내는 이름.</summary>
    public const string ChangeName = "ImmersiveColorSet";

    /// <summary>값이 없으면 Windows의 처음 상태인 밝은 모드다.</summary>
    public static bool IsDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
}
