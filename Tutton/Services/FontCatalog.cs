using System.Windows.Markup;
using System.Windows.Media;
using Tutton.ViewModels;

namespace Tutton.Services;

/// <summary>PC에 설치된 글꼴의 목록을 만든다.</summary>
public sealed class FontCatalog
{
    private const string Fallback = "Malgun Gothic";

    private static readonly XmlLanguage Korean = XmlLanguage.GetLanguage("ko-kr");
    private static readonly XmlLanguage English = XmlLanguage.GetLanguage("en-us");

    // 글자 대신 기호가 나와서 할 일을 읽을 수 없게 되는 글꼴
    private static readonly HashSet<string> SymbolFonts = new(StringComparer.OrdinalIgnoreCase)
    {
        "Webdings", "Wingdings", "Wingdings 2", "Wingdings 3", "Symbol", "Marlett", "MT Extra",
        "Segoe MDL2 Assets", "Segoe Fluent Icons", "HoloLens MDL2 Assets", "Bookshelf Symbol 7",
        "MS Reference Specialty",
    };

    /// <summary>저장된 글꼴을 찾는다. 고른 적이 없거나 그 사이 PC에서 지워졌으면 맑은 고딕을 쓴다.</summary>
    public FontOption Find(string? key)
    {
        // 앱에 글꼴을 넣어 두던 때의 "app:Poor Story"는 같은 글꼴이 PC에 있으면 그것으로 잇는다.
        if (key?.StartsWith("app:") == true)
            key = "pc:" + key["app:".Length..];
        var family = Fonts.SystemFontFamilies.FirstOrDefault(f => KeyOf(f) == (key ?? "pc:" + Fallback));
        return Create(family ?? new FontFamily(Fallback));
    }

    /// <summary>설치된 글꼴이 수백 개일 수 있으므로 목록을 처음 열 때만 부른다.</summary>
    public IReadOnlyList<FontOption> GetAll() =>
    [
        // 한글 이름이 있는 글꼴은 한글을 지원한다고 보고 앞에 둔다.
        .. Fonts.SystemFontFamilies
            .Where(f => !SymbolFonts.Contains(f.Source))
            .OrderByDescending(f => f.FamilyNames.ContainsKey(Korean))
            .ThenBy(DisplayName, StringComparer.CurrentCulture)
            .Select(Create),
    ];

    // 쉼표 뒤가 대체 글꼴이다. 글꼴에 없는 글자는 맑은 고딕으로 그려진다.
    private static FontOption Create(FontFamily family) =>
        new(KeyOf(family), DisplayName(family), new FontFamily($"{family.Source}, {Fallback}"), 14);

    private static string KeyOf(FontFamily family) => "pc:" + family.Source;

    private static string DisplayName(FontFamily family) =>
        family.FamilyNames.TryGetValue(Korean, out var korean) ? korean
        : family.FamilyNames.TryGetValue(English, out var english) ? english
        : family.Source;
}
