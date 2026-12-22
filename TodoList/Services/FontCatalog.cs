using System.Windows.Markup;
using System.Windows.Media;
using TodoList.ViewModels;

namespace TodoList.Services;

/// <summary>앱에 포함한 글꼴과 PC에 설치된 글꼴을 한 목록으로 만든다.</summary>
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

    // 글꼴마다 같은 크기에서도 커 보이는 정도가 달라 크기를 따로 맞췄다.
    private static readonly FontOption[] Bundled =
    [
        CreateBundled("Poor Story", "푸어스토리", 16, "앱 글꼴"),
        CreateBundled("Hi Melody", "하이멜로디", 18),
        CreateBundled("Gaegu", "개구 Light", 18),
    ];

    /// <summary>저장된 글꼴을 찾는다. 그 사이 PC에서 지워졌으면 맑은 고딕을 쓴다.</summary>
    public FontOption Find(string? key)
    {
        if (key is null)
            return Bundled[0];
        if (Bundled.FirstOrDefault(f => f.Key == key) is { } bundled)
            return bundled;

        var family = Fonts.SystemFontFamilies.FirstOrDefault(f => InstalledKey(f) == key);
        return CreateInstalled(family ?? new FontFamily(Fallback));
    }

    /// <summary>설치된 글꼴이 수백 개일 수 있으므로 목록을 처음 열 때만 부른다.</summary>
    public IReadOnlyList<FontOption> GetAll()
    {
        // 한글 이름이 있는 글꼴은 한글을 지원한다고 보고 앞에 둔다.
        var installed = Fonts.SystemFontFamilies
            .Where(f => !SymbolFonts.Contains(f.Source))
            .OrderByDescending(f => f.FamilyNames.ContainsKey(Korean))
            .ThenBy(DisplayName, StringComparer.CurrentCulture)
            .Select((f, i) => CreateInstalled(f, i == 0 ? "PC 글꼴" : null));
        return [.. Bundled, .. installed];
    }

    // 쉼표 뒤가 대체 글꼴이다. 파일이 없거나 글꼴에 없는 글자는 맑은 고딕으로 그려진다.
    private static FontOption CreateBundled(string family, string name, double size, string? header = null) =>
        new("app:" + family, name,
            new FontFamily(new Uri("pack://application:,,,/"), $"./Assets/Fonts/#{family}, {Fallback}"),
            size, header);

    private static FontOption CreateInstalled(FontFamily family, string? header = null) =>
        new(InstalledKey(family), DisplayName(family), new FontFamily($"{family.Source}, {Fallback}"), 14, header);

    private static string InstalledKey(FontFamily family) => "pc:" + family.Source;

    private static string DisplayName(FontFamily family) =>
        family.FamilyNames.TryGetValue(Korean, out var korean) ? korean
        : family.FamilyNames.TryGetValue(English, out var english) ? english
        : family.Source;
}
