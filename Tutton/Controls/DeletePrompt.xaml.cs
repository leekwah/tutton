using System.Windows;
using System.Windows.Controls;
using Tutton.ViewModels;

namespace Tutton.Controls;

public partial class DeletePrompt : StackPanel
{
    private long _askedAt;

    public DeletePrompt() => InitializeComponent();

    public event Action? Kept;
    public event Action? Confirmed;

    /// <summary>먼저 포커스를 받을 버튼. Enter를 잘못 눌러도 지워지지 않게 "취소"다.</summary>
    public Button First => KeepChoice;

    public void Ask(MainViewModel list)
    {
        Question.Text = $"'{list.Title}' 창을 지울까요?";
        Warning.Text = $"할 일 {list.Items.Count}개도 함께 지워지고\n되돌릴 수 없어요.";
        _askedAt = Environment.TickCount64;
    }

    private void KeepChoice_Click(object sender, RoutedEventArgs e) => Kept?.Invoke();

    /// <summary>묻게 한 버튼을 두 번 누르면 두 번째가 이 버튼에 떨어질 수 있다. 묻자마자 지워지지 않게 잠깐은 무시한다.</summary>
    private void DeleteChoice_Click(object sender, RoutedEventArgs e)
    {
        if (Environment.TickCount64 - _askedAt >= System.Windows.Forms.SystemInformation.DoubleClickTime)
            Confirmed?.Invoke();
    }
}
