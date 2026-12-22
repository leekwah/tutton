using System.IO;
using System.Windows;

namespace Tutton.Services;

/// <summary>exe 안에 넣어 둔 라이선스 전문을 하나로 이어 읽는다.</summary>
public static class LicenseNotices
{
    private static readonly (string Title, string File)[] Notices =
    [
        ("푸어스토리 (Poor Story)", "Fonts/OFL-PoorStory.txt"),
        ("하이멜로디 (Hi Melody)", "Fonts/OFL-HiMelody.txt"),
        ("개구 (Gaegu)", "Fonts/OFL-Gaegu.txt"),
        ("할 일 색 조합", "Licenses/ColorSets.txt"),
        (".NET", "Licenses/DotNet-LICENSE.txt"),
        (".NET에 포함된 다른 소프트웨어", "Licenses/DotNet-ThirdPartyNotices.txt"),
    ];

    public static string Load() =>
        string.Join("\n\n\n", Notices.Select(n => $"■ {n.Title}\n\n{Read(n.File)}"));

    private static string Read(string file)
    {
        using var stream = Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/{file}")).Stream;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }
}
