using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Tutton.Controls;
using Tutton.Services;
using Tutton.ViewModels;
using Screen = System.Windows.Forms.Screen;

namespace Tutton;

/// <summary>창의 동작만 다룬다. 끌기, 숨기기, 위치와 크기, 키보드 포커스, 제목 고치기, 색 고르는 창, 설정 화면.</summary>
public partial class MainWindow : Window
{
    private const double KeyboardStep = 16;

    private readonly MainViewModel _viewModel;
    private readonly StateStore _store;
    private readonly EnterInput _newTodoInput;
    private bool _placedByKeyboard;
    private Point _titlePressedAt;
    private TodoItemViewModel? _coloringItem;

    public MainWindow(MainViewModel viewModel, StateStore store)
    {
        _viewModel = viewModel;
        _store = store;
        DataContext = viewModel;
        InitializeComponent();
        if (store.State is { WindowWidth: { } width, WindowHeight: { } height })
            (Width, Height) = (Math.Max(MinWidth, width), Math.Max(MinHeight, height));

        _newTodoInput = new EnterInput(InputBox, AddTodo);
        _newTodoInput.CompositionChanged += UpdatePlaceholder;
        _ = new EnterInput(TitleBox, () => EndTitleEdit(save: true));
        _ = new EnterInput(InputHintBox, SaveHints);
        _ = new EnterInput(EmptyHintBox, SaveHints);
    }

    /// <summary>true면 설정과 상관없이 창이 정말 닫힌다. 트레이의 "종료"와 Windows 종료에서 켜고, 묻지 않는다.</summary>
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
        FocusPage();
    }

    /// <summary>X 버튼과 Alt+F4가 모두 이곳을 지난다.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        EndTitleEdit(save: true);
        SaveHints(); // Alt+F4나 종료는 포커스를 옮기지 않아 LostFocus 저장이 일어나지 않을 수 있다.
        if (AllowClose)
            return;
        FontPopup.IsOpen = false;
        ColorPopup.IsOpen = false;
        if (_viewModel.Settings.AsksOnClose)
        {
            e.Cancel = true;
            ShowClosePrompt();
            return;
        }
        if (!_viewModel.Settings.ClosesToTray)
            return; // 창이 닫히면 App이 앱을 끝낸다.
        e.Cancel = true;
        SettingsButton.IsChecked = false; // 다시 열었을 때는 할 일부터 보인다.
        Hide();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    // ───────── X를 처음 눌렀을 때 묻기 ─────────

    private void ShowClosePrompt()
    {
        ClosePrompt.Visibility = Visibility.Visible;
        Page.IsEnabled = false;
        TrayChoice.Focus();
    }

    private void HideClosePrompt()
    {
        ClosePrompt.Visibility = Visibility.Collapsed;
        Page.IsEnabled = true;
    }

    private void TrayChoice_Click(object sender, RoutedEventArgs e) => ChooseClose(toTray: true);

    private void ExitChoice_Click(object sender, RoutedEventArgs e) => ChooseClose(toTray: false);

    /// <summary>고른 것을 저장하고 다시 닫는다. 이제는 묻지 않고 고른 대로 된다.</summary>
    private void ChooseClose(bool toTray)
    {
        HideClosePrompt();
        _viewModel.Settings.ClosesToTray = toTray;
        Close();
    }

    // ───────── 위치와 크기 ─────────
    // Window.Left/Top은 모니터 배율에 따라 뜻이 달라지는 논리 단위다.
    // 배율이 다른 모니터가 섞여도 같은 자리에 돌아오도록 실제 픽셀로 저장하고 옮긴다.

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(Handle).AddHook(WndProc);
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

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragWindow();

    private void DragWindow()
    {
        DragMove(); // 마우스를 놓을 때까지 돌아오지 않는다.
        SavePlacement();
    }

    /// <summary>
    /// 마우스가 카드의 가장자리에 있으면 Windows에 "여기는 창의 테두리"라고 답한다.
    /// NoResize 창이라 커서를 바꾸고 크기 조절을 시작하는 것은 직접 하고, 끄는 동안의 처리는 Windows에 맡긴다.
    /// </summary>
    private IntPtr WndProc(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int setCursor = 0x0020, hitTest = 0x0084, borderPressed = 0x00A1, sysCommand = 0x0112, sizeCommand = 0xF000, exitSizeMove = 0x0232;
        switch (message)
        {
            case hitTest:
                // 화면 좌표가 16비트씩 들어 있다. 왼쪽 모니터에서는 음수이므로 부호를 살려 꺼낸다.
                var screen = new Point((short)(lParam.ToInt64() & 0xFFFF), (short)((lParam.ToInt64() >> 16) & 0xFFFF));
                var radius = ((CornerRadius)FindResource("WindowRadius")).TopLeft;
                var edge = ResizeBorder.HitTest(Card.PointFromScreen(screen), Card.RenderSize, radius);
                if (edge == ResizeEdge.None)
                    break;
                handled = true;
                return (IntPtr)(int)edge;
            case setCursor when CursorOf((ResizeEdge)(lParam.ToInt64() & 0xFFFF)) is var cursor and not 0:
                SetCursor(LoadCursor(IntPtr.Zero, cursor));
                handled = true;
                return 1;
            case borderPressed when wParam is >= (int)ResizeEdge.Left and <= (int)ResizeEdge.BottomRight:
                // 명령에 더하는 방향 번호는 왼쪽이 1이고 순서가 ResizeEdge와 같다.
                handled = true;
                SendMessage(window, sysCommand, sizeCommand + wParam - (int)ResizeEdge.Left + 1, lParam);
                break;
            case exitSizeMove: // 끄는 동안 계속 저장하지 않고 마우스를 놓았을 때 한 번만 저장한다.
                SavePlacement();
                break;
        }
        return IntPtr.Zero;
    }

    /// <summary>가장자리의 방향에 맞는 화살표. Win32가 IDC_SIZE*로 정해 둔 번호이고, 가장자리가 아니면 0이다.</summary>
    private static int CursorOf(ResizeEdge edge) => edge switch
    {
        ResizeEdge.TopLeft or ResizeEdge.BottomRight => 32642,
        ResizeEdge.TopRight or ResizeEdge.BottomLeft => 32643,
        ResizeEdge.Left or ResizeEdge.Right => 32644,
        ResizeEdge.Top or ResizeEdge.Bottom => 32645,
        _ => 0,
    };

    private void MoveIntoView()
    {
        // 배율이 다른 모니터로 옮겨지면 창의 픽셀 크기가 바뀌므로 한 번 더 확인한다.
        for (var pass = 0; pass < 2; pass++)
        {
            var title = (int)Math.Round(TitleBar.ActualHeight * VisualTreeHelper.GetDpi(this).DpiScaleX);
            var card = GetCardBounds();
            var visible = WindowPlacement.EnsureVisible(card, title, [.. Screen.AllScreens.Select(WorkAreaOf)]);
            if (visible == card)
                return;
            SetCardBounds(visible);
            SavePlacement();
        }
    }

    private void MoveBy(double dx, double dy)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var window = GetBounds();
        MoveTo(window.X + (int)(dx * scale), window.Y + (int)(dy * scale));
    }

    private void ResizeBy(double dx, double dy)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var margin = 2 * Card.Margin.Left;
        SetCardBounds(WindowPlacement.Resize(GetCardBounds(), (int)(dx * scale), (int)(dy * scale),
            (int)Math.Ceiling((MinWidth - margin) * scale), (int)Math.Ceiling((MinHeight - margin) * scale),
            WorkAreaOf(Screen.FromHandle(Handle))));
    }

    private void SavePlacement()
    {
        if (WindowState != WindowState.Normal)
            return;
        var window = GetBounds();
        var size = (Width: Math.Round(ActualWidth, 2), Height: Math.Round(ActualHeight, 2));
        var saved = _store.State;
        if ((window.X, window.Y) == (saved.WindowX, saved.WindowY) && size == (saved.WindowWidth, saved.WindowHeight))
            return;
        _store.Update(s => (s.WindowX, s.WindowY, s.WindowWidth, s.WindowHeight) = (window.X, window.Y, size.Width, size.Height));
    }

    // ───────── 제목 고치기 ─────────

    // 제목 위에서는 클릭과 끌기를 구별해야 한다. 바로 DragMove를 부르지 않고,
    // 누른 채 조금 움직이면 창을 끌고 그 전에 놓으면 고치기를 시작한다.

    private void TitleText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _titlePressedAt = e.GetPosition(this);
        TitleText.CaptureMouse();
        e.Handled = true; // TitleBar가 바로 끌기를 시작하지 않게 한다.
    }

    private void TitleText_MouseMove(object sender, MouseEventArgs e)
    {
        if (!TitleText.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed)
            return;
        var moved = e.GetPosition(this) - _titlePressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        TitleText.ReleaseMouseCapture();
        DragWindow();
    }

    private void TitleText_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!TitleText.IsMouseCaptured)
            return;
        TitleText.ReleaseMouseCapture();
        BeginTitleEdit();
    }

    private void BeginTitleEdit()
    {
        if (TitleBox.IsVisible)
            return;
        TitleBox.Text = _viewModel.Title;
        TitleText.Visibility = Visibility.Hidden; // Collapsed로 하면 제목 줄의 높이가 변할 수 있다.
        TitleBox.Visibility = Visibility.Visible;
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    /// <summary>여러 곳에서 겹쳐 불려도 처음 한 번만 처리한다.</summary>
    private void EndTitleEdit(bool save)
    {
        if (TitleBox.Visibility != Visibility.Visible)
            return;
        var text = TitleBox.Text;
        var hadFocus = TitleBox.IsKeyboardFocused;
        // 숨기면 LostFocus가 이 메서드를 다시 부르지만 위의 검사에서 끝난다.
        TitleBox.Visibility = Visibility.Collapsed;
        TitleText.Visibility = Visibility.Visible;
        if (save)
            _viewModel.Title = text;
        if (hadFocus)
            FocusPage();
    }

    private void TitleBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        e.Handled = true;
        EndTitleEdit(save: false);
    }

    private void TitleBox_LostFocus(object sender, RoutedEventArgs e) => EndTitleEdit(save: true);

    // ───────── 설정 화면 ─────────

    /// <summary>지금 보이는 화면으로 포커스를 옮긴다. 설정 화면이면 입력칸이 숨어 있어 포커스를 받지 못한다.</summary>
    private void FocusPage()
    {
        if (ClosePrompt.IsVisible)
            TrayChoice.Focus();
        else if (SettingsButton.IsChecked == true)
            SettingsButton.Focus();
        else
            InputBox.Focus();
    }

    private void SettingsButton_Unchecked(object sender, RoutedEventArgs e) =>
        ColorsButton.IsChecked = HintsButton.IsChecked = LicenseButton.IsChecked = false;

    /// <summary>글꼴이 크면 펼친 칸이 창 아래로 넘칠 수 있으므로 보이는 곳까지 스크롤한다.</summary>
    private void ColorsButton_Checked(object sender, RoutedEventArgs e)
    {
        ColorsPanel.UpdateLayout();
        ColorsPanel.BringIntoView();
    }

    private void HintsButton_Checked(object sender, RoutedEventArgs e)
    {
        HintsPanel.UpdateLayout();
        HintsPanel.BringIntoView();
    }

    private void LicenseButton_Checked(object sender, RoutedEventArgs e)
    {
        LicenseBox.UpdateLayout();
        LicenseBox.BringIntoView();
    }

    private void SaveHints()
    {
        InputHintBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        EmptyHintBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    // Preview가 아닌 KeyDown이라서, 제목 고치기나 글꼴 목록이 먼저 쓴 Esc는 여기까지 오지 않는다.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && ClosePrompt.IsVisible)
        {
            HideClosePrompt(); // 고르지 않았으므로 다음에 X를 누르면 다시 묻는다.
            FocusPage();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SettingsButton.IsChecked == true)
        {
            SettingsButton.IsChecked = false;
            SettingsButton.Focus();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    // ───────── 새 할 일 입력 ─────────

    private void InputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down)
            return;
        e.Handled = true;
        FocusRow(0);
    }

    private void AddTodo()
    {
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
        Placeholder.Visibility = InputBox.Text.Length == 0 && !_newTodoInput.IsComposing ? Visibility.Visible : Visibility.Collapsed;

    // ───────── 키보드 ─────────

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        IsKeyboardMode = true;

        if (e.Key == Key.F2 && !ClosePrompt.IsVisible)
        {
            BeginTitleEdit();
            e.Handled = true;
        }

        // Alt와 함께 누른 키는 Key.System으로 오고 실제 키는 SystemKey에 있다.
        if (e.Key == Key.System)
        {
            (double X, double Y) step = e.SystemKey switch
            {
                Key.Left => (-KeyboardStep, 0),
                Key.Right => (KeyboardStep, 0),
                Key.Up => (0, -KeyboardStep),
                Key.Down => (0, KeyboardStep),
                _ => default,
            };
            if (step != default)
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    ResizeBy(step.X, step.Y);
                else
                    MoveBy(step.X, step.Y);
                _placedByKeyboard = true;
                e.Handled = true;
            }
        }
        base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        // 누르고 있는 동안 계속 저장하지 않고 키를 뗐을 때 한 번만 저장한다.
        if (_placedByKeyboard)
        {
            _placedByKeyboard = false;
            MoveIntoView();
            SavePlacement();
        }
        base.OnPreviewKeyUp(e);
    }

    /// <summary>
    /// 키보드로 입력칸에 들어오면 이어서 쓸 수 있게 커서를 글자 맨 뒤에 둔다.
    /// 마우스로 누르면 누른 자리에, 다른 앱에 갔다 오면(OldFocus가 null) 원래 자리에 그대로 둔다.
    /// </summary>
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (IsKeyboardMode && e.OldFocus is not null && e.NewFocus is TextBox box)
            box.CaretIndex = box.Text.Length;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        IsKeyboardMode = false;
        // 창의 빈 곳은 눌러도 포커스가 옮겨 가지 않으므로 직접 끝낸다.
        if (!TitleBox.IsMouseOver)
            EndTitleEdit(save: true);
        base.OnPreviewMouseDown(e);
    }

    private void TodoItems_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var index = RowIndexOf(e.OriginalSource);
        if (index < 0)
            return;

        // 키보드에서 우클릭에 해당하는 키. F10은 Alt처럼 Key.System으로 온다.
        if (e.Key == Key.Apps
            || (e.Key == Key.System && e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))
        {
            OpenColorPopup(index);
            e.Handled = true;
            return;
        }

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

    // ───────── 할 일 색 고르기 ─────────

    private void TodoItems_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var index = RowIndexOf(e.OriginalSource);
        if (index < 0)
            return;
        OpenColorPopup(index);
        e.Handled = true;
    }

    private void OpenColorPopup(int index)
    {
        if (TodoItems.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement row)
            return;
        FillColorPopup(_viewModel.Items[index]);
        ColorPopup.PlacementTarget = row;
        ColorPopup.HorizontalOffset = (row.ActualWidth - ColorPanel.Width) / 2;
        ColorPopup.IsOpen = true;
        ColorPanel.UpdateLayout(); // 버튼이 만들어져야 포커스를 줄 수 있다.
        var current = ColorChoices.Items.Cast<ColorChoice>().FirstOrDefault(c => c.IsCurrent) ?? ColorChoices.Items[0];
        if (ColorChoices.ItemContainerGenerator.ContainerFromItem(current) is ContentPresenter { } choice
            && VisualTreeHelper.GetChildrenCount(choice) > 0
            && VisualTreeHelper.GetChild(choice, 0) is Button button)
            button.Focus();
    }

    private void FillColorPopup(TodoItemViewModel item)
    {
        _coloringItem = item;
        TodoColor?[] colors = [null, .. _viewModel.Settings.ColorSet.Colors];
        ColorChoices.ItemsSource = colors.Select(c => new ColorChoice(c, c == item.Color)).ToList();
        ColorName.Text = item.Color?.Name ?? "";
    }

    private void ColorPanel_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is Button { DataContext: ColorChoice choice })
            ColorName.Text = choice.Name;
    }

    /// <summary>MouseEnter가 아니라 MouseMove라서, 창이 커서 밑에 떴다는 이유만으로 고르던 색이 바뀌지 않는다.</summary>
    private void ColorPanel_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { TemplatedParent: Button { IsKeyboardFocused: false } button })
            button.Focus();
    }

    private void ColorPanel_Click(object sender, RoutedEventArgs e)
    {
        if (_coloringItem is { } item && e.OriginalSource is Button { DataContext: ColorChoice choice })
            item.ColorKey = choice.Color?.Key;
        CloseColorPopup();
    }

    private void ColorPanel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        CloseColorPopup();
        e.Handled = true;
    }

    private void CloseColorPopup()
    {
        ColorPopup.IsOpen = false;
        if (_coloringItem is { } item)
            FocusRow(_viewModel.Items.IndexOf(item));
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

    /// <summary>그림자 여백의 실제 픽셀 폭. 화면에 맞추는 계산은 눈에 보이는 카드로 하고, 창에는 이만큼을 더한다.</summary>
    private int ShadowMargin => (int)Math.Round(Card.Margin.Left * VisualTreeHelper.GetDpi(this).DpiScaleX);

    private PixelRect GetCardBounds()
    {
        var (window, margin) = (GetBounds(), ShadowMargin);
        return new PixelRect(window.X + margin, window.Y + margin, window.Width - 2 * margin, window.Height - 2 * margin);
    }

    private void SetCardBounds(PixelRect card)
    {
        var margin = ShadowMargin;
        SetWindowPos(Handle, IntPtr.Zero, card.X - margin, card.Y - margin,
            card.Width + 2 * margin, card.Height + 2 * margin, NoZOrder | NoActivate);
    }

    private static PixelRect WorkAreaOf(Screen screen) =>
        new(screen.WorkingArea.X, screen.WorkingArea.Y, screen.WorkingArea.Width, screen.WorkingArea.Height);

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
    private static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
