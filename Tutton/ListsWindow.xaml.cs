using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Tutton.Controls;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>모든 창의 목록. 눌러서 열고, 숨긴 창도 다시 열지 않고 지울 수 있다. 여는 동안에만 있고 자리와 크기는 저장하지 않는다.</summary>
public partial class ListsWindow : Window
{
    private readonly ListWindows _windows;
    private readonly LookViewModel _look;
    private readonly ThemeResources _theme;
    private MainViewModel? _asked;

    /// <param name="look">따라 할 창의 테마.</param>
    public ListsWindow(ListWindows windows, LookViewModel look)
    {
        _windows = windows;
        _look = look;
        DataContext = windows;
        InitializeComponent();
        _theme = new ThemeResources(Resources);
        ApplyLook();
        look.Changed += ApplyLook;
    }

    private void ApplyLook() => _theme.Apply(_look.ThemeFiles);

    /// <param name="window">가운데를 맞출 창. 없으면 화면 가운데에 뜬다.</param>
    public void ShowOver(Window? window)
    {
        WindowStartupLocation = window is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        Owner = window;
        Show();
        Owner = null; // 자리를 잡는 데만 쓴다. 그대로 두면 그 창을 숨기거나 지울 때 함께 사라진다.
        Activate();
        FocusFirst();
    }

    protected override void OnClosed(EventArgs e)
    {
        _look.Changed -= ApplyLook;
        base.OnClosed(e);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var list = ListOf(sender);
        Close(); // 고르면 할 일이 끝난 창이다. 먼저 닫아야 연 창이 포커스를 받는다.
        _windows.Show(list);
    }

    /// <summary>할 일이 남아 있을 때만 묻는다.</summary>
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var list = ListOf(sender);
        if (list.Items.Count == 0)
        {
            Delete(list);
            return;
        }
        _asked = list;
        Question.Ask(list);
        Prompt.Visibility = Visibility.Visible;
        Prompt.IsHitTestVisible = true;
        Motion.Appear(Prompt);
        Motion.Appear(PromptCard, new Vector(0, Motion.Far), Motion.Small);
        Page.IsEnabled = false;
        Question.First.Focus();
    }

    private void Question_Confirmed()
    {
        var list = _asked!;
        HidePrompt();
        Delete(list);
    }

    /// <summary>묻는 창을 닫고 물어보게 한 "지우기"로 돌아간다.</summary>
    private void HidePrompt()
    {
        Page.IsEnabled = true;
        Prompt.IsHitTestVisible = false;
        Motion.Disappear(Prompt, () => Prompt.Visibility = Visibility.Collapsed);
        if (Rows.ItemContainerGenerator.ContainerFromItem(_asked) is ContentPresenter row)
            ((Button)row.ContentTemplate.FindName("DeleteButton", row)).Focus();
        _asked = null;
    }

    /// <summary>화면에 남은 창이 없어도 숨긴 창을 열지 않는다. 숨긴 채로 지우려고 연 창이다.</summary>
    private void Delete(MainViewModel list)
    {
        _windows.Delete(list, opensNext: false);
        FocusFirst();
    }

    private void FocusFirst() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
    {
        if (Rows.ItemContainerGenerator.ContainerFromIndex(0) is ContentPresenter row)
            ((Button?)row.ContentTemplate.FindName("OpenButton", row))?.Focus();
    });

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!Page.IsEnabled)
                HidePrompt();
            else
                Close();
            e.Handled = true;
        }
        else if (e.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Control && !e.IsRepeat && Page.IsEnabled)
        {
            Close();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private static MainViewModel ListOf(object sender) => (MainViewModel)((FrameworkElement)sender).DataContext;
}
