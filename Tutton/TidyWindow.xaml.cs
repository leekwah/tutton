using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>모든 창의 목록. 숨긴 창도 다시 열지 않고 지울 수 있다. 여는 동안에만 있고 자리와 크기는 저장하지 않는다.</summary>
public partial class TidyWindow : Window
{
    private readonly ListWindows _windows;
    private readonly LookViewModel _look;
    private readonly ThemeResources _theme;
    private FrameworkElement? _question;

    /// <param name="look">따라 할 창의 테마.</param>
    public TidyWindow(ListWindows windows, LookViewModel look)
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

    private void Open_Click(object sender, RoutedEventArgs e) => _windows.Show(ListOf(sender));

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var list = ListOf(sender);
        HideQuestion();
        if (list.Items.Count == 0)
        {
            Delete(list);
            return;
        }
        var row = (ContentPresenter)Rows.ItemContainerGenerator.ContainerFromItem(list);
        _question = (FrameworkElement)row.ContentTemplate.FindName("Question", row);
        _question.Visibility = Visibility.Visible;
        _question.UpdateLayout();
        _question.BringIntoView();
        ((Button)row.ContentTemplate.FindName("KeepButton", row)).Focus();
    }

    private void Keep_Click(object sender, RoutedEventArgs e)
    {
        HideQuestion();
        FocusFirst();
    }

    private void ConfirmDelete_Click(object sender, RoutedEventArgs e) => Delete(ListOf(sender));

    /// <summary>화면에 남은 창이 없어도 숨긴 창을 열지 않는다. 숨긴 채로 정리하려고 연 창이다.</summary>
    private void Delete(MainViewModel list)
    {
        HideQuestion();
        _windows.Delete(list, opensNext: false);
        FocusFirst();
    }

    private void HideQuestion()
    {
        if (_question is not null)
            _question.Visibility = Visibility.Collapsed;
        _question = null;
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
            if (_question is null)
                Close();
            else
                Keep_Click(this, e);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private static MainViewModel ListOf(object sender) => (MainViewModel)((FrameworkElement)sender).DataContext;
}
