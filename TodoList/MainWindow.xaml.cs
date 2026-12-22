using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TodoList.Services;
using TodoList.ViewModels;
using Screen = System.Windows.Forms.Screen;

namespace TodoList;

/// <summary>창의 동작만 다룬다. 끌기, 숨기기, 위치, 키보드 포커스, 한글 입력이 끝나는 시점.</summary>
public partial class MainWindow : Window
{
    private const double KeyboardMoveStep = 16;

    private readonly MainViewModel _viewModel;
    private readonly StateStore _store;
    private bool _isComposing;
    private bool _addAfterComposition;
    private bool _movedByKeyboard;

    public MainWindow(MainViewModel viewModel, StateStore store)
    {
        _viewModel = viewModel;
        _store = store;
        DataContext = viewModel;
        InitializeComponent();

        // TextBox가 이 이벤트들을 Handled로 만들기 때문에 handledEventsToo로 받아야 한다.
        InputBox.AddHandler(TextCompositionManager.PreviewTextInputStartEvent, new TextCompositionEventHandler(OnComposing), true);
        InputBox.AddHandler(TextCompositionManager.PreviewTextInputUpdateEvent, new TextCompositionEventHandler(OnComposing), true);
        InputBox.AddHandler(TextCompositionManager.TextInputEvent, new TextCompositionEventHandler(OnComposed), true);
    }

    /// <summary>true일 때만 창이 정말 닫힌다. 트레이의 "종료"와 Windows 종료에서 켠다.</summary>
    public bool AllowClose { get; set; }

    public static readonly DependencyProperty IsKeyboardModeProperty = DependencyProperty.Register(
        nameof(IsKeyboardMode), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>마지막 입력이 키보드였는지. 삭제 버튼을 언제 보여줄지 정하는 데 쓴다.</summary>
    public bool IsKeyboardMode
    {
        get => (bool)GetValue(IsKeyboardModeProperty);
        set => SetValue(IsKeyboardModeProperty, value);
    }

    // ───────── 보이기와 숨기기 ─────────

    public void ShowAndActivate()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        // 숨어 있는 동안 모니터가 빠졌을 수 있으므로 보일 때마다 확인한다.
        MoveIntoView();
        Activate();
        InputBox.Focus();
    }

    /// <summary>X 버튼, Alt+F4, 작업표시줄의 "창 닫기"가 모두 이곳을 지난다.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose)
            return;
        e.Cancel = true;
        FontPopup.IsOpen = false;
        Hide(); // 숨긴 창은 작업표시줄에서도 사라진다.
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Close();

    // ───────── 위치 ─────────
    // Window.Left/Top은 모니터 배율에 따라 뜻이 달라지는 논리 단위다.
    // 배율이 다른 모니터가 섞여도 같은 자리에 돌아오도록 실제 픽셀로 저장하고 옮긴다.

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_store.State is { WindowX: { } x, WindowY: { } y })
        {
            MoveTo(x, y);
        }
        else if (Screen.PrimaryScreen is { } screen)
        {
            var window = GetBounds();
            MoveTo(screen.WorkingArea.Right - window.Width, screen.WorkingArea.Top);
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        DragMove(); // 마우스를 놓을 때까지 돌아오지 않는다.
        SavePosition();
    }

    private void MoveIntoView()
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var margin = (int)Math.Round(Card.Margin.Left * scale);
        var title = (int)Math.Round(TitleBar.ActualHeight * scale);
        var window = GetBounds();
        var card = new PixelRect(window.X + margin, window.Y + margin, window.Width - 2 * margin, window.Height - 2 * margin);

        var areas = Screen.AllScreens
            .Select(s => new PixelRect(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height))
            .ToList();
        var visible = WindowPlacement.EnsureVisible(card, title, areas);
        if (visible == card)
            return;
        MoveTo(visible.X - margin, visible.Y - margin);
        SavePosition();
    }

    private void MoveBy(double dx, double dy)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var window = GetBounds();
        MoveTo(window.X + (int)(dx * scale), window.Y + (int)(dy * scale));
    }

    private void SavePosition()
    {
        if (WindowState != WindowState.Normal)
            return;
        var window = GetBounds();
        if (window.X == _store.State.WindowX && window.Y == _store.State.WindowY)
            return;
        _store.Update(s => (s.WindowX, s.WindowY) = (window.X, window.Y));
    }

    // ───────── 새 할 일 입력 ─────────

    /// <summary>
    /// 한글을 조합하는 중에 누른 Enter는 입력기가 먼저 받아 Key.ImeProcessed로 온다.
    /// 이때는 아직 마지막 글자가 확정되지 않았으므로 표시만 해 두고, 조합이 끝난 뒤 추가한다.
    /// 입력기에 따라 확정 뒤에 진짜 Enter가 한 번 더 올 수 있다. 추가하면서 입력칸을 비우기 때문에
    /// 두 번째는 빈 입력이 되어 무시된다.
    /// </summary>
    private void InputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed)
        {
            _addAfterComposition = e.ImeProcessedKey == Key.Enter;
            return;
        }

        _addAfterComposition = false;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (_isComposing)
            {
                _addAfterComposition = true;
                AddWhenIdle();
            }
            else
            {
                AddTodo();
            }
        }
        else if (e.Key == Key.Down)
        {
            e.Handled = true;
            FocusRow(0);
        }
    }

    private void OnComposing(object sender, TextCompositionEventArgs e)
    {
        _isComposing = e.TextComposition.CompositionText.Length > 0;
        UpdatePlaceholder();
    }

    private void OnComposed(object sender, TextCompositionEventArgs e)
    {
        _isComposing = false;
        if (_addAfterComposition)
            AddWhenIdle();
    }

    /// <summary>지금 처리 중인 입력이 TextBox에 모두 반영된 다음에 추가한다.</summary>
    private void AddWhenIdle() => Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
    {
        if (_addAfterComposition)
            AddTodo();
    });

    private void AddTodo()
    {
        _addAfterComposition = false;
        // 바인딩 대신 컨트롤의 값을 직접 읽는다. 조합 중인 글자는 바인딩에 늦게 전달될 수 있다.
        var text = InputBox.Text;
        if (string.IsNullOrWhiteSpace(text))
            return;
        InputBox.Clear();
        _viewModel.AddCommand.Execute(text);
        ListScroll.ScrollToTop();
    }

    private void InputBox_TextChanged(object sender, TextChangedEventArgs e) => UpdatePlaceholder();

    private void UpdatePlaceholder() =>
        Placeholder.Visibility = InputBox.Text.Length == 0 && !_isComposing ? Visibility.Visible : Visibility.Collapsed;

    // ───────── 키보드 ─────────

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        IsKeyboardMode = true;

        // Alt와 함께 누른 키는 Key.System으로 오고 실제 키는 SystemKey에 있다.
        if (e.Key == Key.System)
        {
            (double X, double Y) step = e.SystemKey switch
            {
                Key.Left => (-KeyboardMoveStep, 0),
                Key.Right => (KeyboardMoveStep, 0),
                Key.Up => (0, -KeyboardMoveStep),
                Key.Down => (0, KeyboardMoveStep),
                _ => default,
            };
            if (step != default)
            {
                MoveBy(step.X, step.Y);
                _movedByKeyboard = true;
                e.Handled = true;
            }
        }
        base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        // 누르고 있는 동안 계속 저장하지 않고 키를 뗐을 때 한 번만 저장한다.
        if (_movedByKeyboard)
        {
            _movedByKeyboard = false;
            MoveIntoView();
            SavePosition();
        }
        base.OnPreviewKeyUp(e);
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        IsKeyboardMode = false;
        base.OnPreviewMouseDown(e);
    }

    private void TodoItems_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var index = RowIndexOf(e.OriginalSource);
        if (index < 0)
            return;

        switch (e.Key)
        {
            case Key.Up:
                FocusRow(index - 1);
                break;
            case Key.Down:
                FocusRow(Math.Min(index + 1, _viewModel.Items.Count - 1));
                break;
            case Key.Delete:
                _viewModel.DeleteCommand.Execute(_viewModel.Items[index]);
                FocusRowAfterDelete(index);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void TodoItems_Click(object sender, RoutedEventArgs e)
    {
        // Click은 Command보다 먼저 온다. 아직 지워지기 전이라 몇 번째 줄인지 알 수 있다.
        if (e.OriginalSource is Button)
            FocusRowAfterDelete(RowIndexOf(e.OriginalSource));
    }

    /// <summary>지운 줄과 함께 포커스가 사라지지 않도록 그 자리에 온 줄로 옮긴다.</summary>
    private void FocusRowAfterDelete(int index) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        FocusRow(Math.Min(index, _viewModel.Items.Count - 1)));

    private int RowIndexOf(object source) =>
        source is DependencyObject element && TodoItems.ContainerFromElement(element) is { } row
            ? TodoItems.ItemContainerGenerator.IndexFromContainer(row)
            : -1;

    /// <summary>그 줄의 체크로 포커스를 옮긴다. 줄이 없으면 입력칸으로 간다.</summary>
    private void FocusRow(int index)
    {
        if (index >= 0
            && TodoItems.ItemContainerGenerator.ContainerFromIndex(index) is ContentPresenter row
            && TodoItems.ItemTemplate.FindName("Check", row) is CheckBox check)
        {
            check.Focus();
        }
        else
        {
            InputBox.Focus();
        }
    }

    // ───────── 글꼴 목록 ─────────

    private void FontPopup_Opened(object? sender, EventArgs e)
    {
        _viewModel.LoadFonts();
        if (FontListBox.SelectedItem is not { } selected)
        {
            FontListBox.Focus();
            return;
        }
        // 화면 밖의 줄은 아직 만들어지지 않았으므로 먼저 스크롤해서 만들게 한다.
        FontListBox.ScrollIntoView(selected);
        FontListBox.UpdateLayout();
        if (FontListBox.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem item)
            item.Focus();
    }

    private void FontPopup_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Escape or Key.Enter))
            return;
        FontPopup.IsOpen = false;
        FontButton.Focus();
        e.Handled = true;
    }

    // ───────── Win32 ─────────

    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    private PixelRect GetBounds()
    {
        GetWindowRect(Handle, out var r);
        return new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    private void MoveTo(int x, int y) =>
        SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, NoSize | NoZOrder | NoActivate);

    private const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivate = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
