using System.Windows.Media;

namespace TodoList.ViewModels;

/// <summary>글꼴 목록의 한 줄. 목록을 다시 만들어도 선택이 유지되도록 Key로 비교한다.</summary>
public sealed class FontOption(string key, string name, FontFamily family, double size, string? groupHeader = null)
    : IEquatable<FontOption>
{
    public string Key { get; } = key;
    public string Name { get; } = name;
    public FontFamily Family { get; } = family;
    public double Size { get; } = size;

    /// <summary>묶음의 첫 줄에만 있는 제목.</summary>
    public string? GroupHeader { get; } = groupHeader;

    public bool Equals(FontOption? other) => other?.Key == Key;
    public override bool Equals(object? obj) => Equals(obj as FontOption);
    public override int GetHashCode() => Key.GetHashCode();
    public override string ToString() => Name;
}
