using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Tutton.Controls;
using Tutton.Services;
using Tutton.ViewModels;
using Screen = System.Windows.Forms.Screen;

namespace Tutton;

/// <summary>할 일 목록 하나를 보여 주는 창의 동작만 다룬다. 다른 창과 얽힌 일은 <see cref="ListWindows"/>에 맡긴다. 끌기, 숨기기, 위치와 크기, 키보드 포커스, 제목과 할 일 고치기, 색 고르는 창, 모아 보는 줄, 설정 화면.</summary>
public partial class MainWindow : Window
{
    private const double KeyboardStep = 16;

    /// <summary>새 창과 옆 창의 간격. 옆에 자리가 없으면 Step만큼 비껴 겹친다.</summary>
    private const double NewWindowGap = 16, NewWindowStep = 28;

    /// <summary>지운 뒤에 "삭제 취소"를 보여 주는 시간.</summary>
    private static readonly TimeSpan UndoOfferTime = TimeSpan.FromSeconds(8);

    private readonly MainViewModel _viewModel;
    private readonly StateStore _store;
    private readonly ListWindows _windows;
    private readonly ThemeResources _theme;
    private readonly EnterInput _newTodoInput;
    private readonly DispatcherTimer _undoOfferTimer = new() { Interval = UndoOfferTime };
    private readonly DispatcherTimer _transparencySaveTimer = new() { Interval = TimeSpan.FromSeconds(0.4) };
    private bool _placedByKeyboard;
    private long _bottomRowClickedAt;
    private Point _titlePressedAt;
    private TodoItemViewModel? _coloringItem;
    private TodoColor? _editingColor;
    private ColorFilter _shownFilter;
    private readonly TextBox _editBox;
    private TodoItemViewModel? _editingItem;

    public MainWindow(MainViewModel viewModel, StateStore store, ListWindows windows)
    {
        _viewModel = viewModel;
        _store = store;
        _windows = windows;
        DataContext = viewModel;
        InitializeComponent();
        _theme = new ThemeResources(Resources);
        ApplyLook();
        viewModel.Look.Changed += ApplyLook;
        _shownFilter = viewModel.SelectedFilter;
        FilterList.SelectionChanged += FilterList_SelectionChanged;
        if (viewModel.State is { WindowWidth: { } width, WindowHeight: { } height })
            (Width, Height) = (Math.Max(MinWidth, width), Math.Max(MinHeight, height));

        _newTodoInput = new EnterInput(InputBox, AddTodo);
        _newTodoInput.CompositionChanged += UpdatePlaceholder;
        _ = new EnterInput(TitleBox, () => EndTitleEdit(save: true));
        _editBox = new TextBox { Style = (Style)FindResource("TodoEditBox") };
        _editBox.PreviewKeyDown += EditBox_PreviewKeyDown;
        _editBox.LostFocus += (_, _) => EndTodoEdit(save: true);
        _ = new EnterInput(_editBox, () => EndTodoEdit(save: true));
        _viewModel.Items.CollectionChanged += (_, _) => ForgetTyping(InputBox);
        _ = new EnterInput(InputHintBox, SaveHints);
        _ = new EnterInput(EmptyHintBox, SaveHints);
        viewModel.Settings.Update.PropertyChanged += Update_PropertyChanged;
        viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _undoOfferTimer.Tick += UndoOfferTimer_Tick;
        _transparencySaveTimer.Tick += (_, _) => SaveTransparency();
        // Slider가 누른 자리로 손잡이를 옮기면서 이벤트를 끝내므로, 끝난 이벤트도 받겠다고 해야(true) 온다.
        TransparencySlider.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(TransparencySlider_Pressed), true);
        if (viewModel.State.Draft is { } draft)
        {
            InputBox.Text = draft;
            ForgetDraft();
        }
    }

    /// <summary>테마를 이 창에만 덧입히고, 할 일의 글자색을 새 바탕에 맞춘다.</summary>
    private void ApplyLook()
    {
        _theme.Apply(_viewModel.Look.ThemeFiles);
        _viewModel.Palette.UseSurface((Color)FindResource("ItemBackColor"));
    }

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
        FinishEdits();
        if (_windows.AllowsClose(_viewModel))
            return;
        ClosePopups();
        var asked = _choseTray;
        _choseTray = false;
        // 다른 창이 남아 있으면 이 창만 숨긴다. 묻거나 종료하는 것은 마지막 창에서만 한다.
        if (!_windows.HasOtherOpen(_viewModel))
        {
            if (_viewModel.Settings.AsksOnClose)
            {
                e.Cancel = true;
                ShowPrompt(ClosePanel, TrayChoice);
                return;
            }
            if (!_viewModel.Settings.ClosesToTray)
            {
                _windows.IsExiting = true; // 창이 닫히면 ListWindows가 앱을 끝낸다.
                return;
            }
        }
        if (DiscardsIfUnused())
            return;
        e.Cancel = true;
        HideCore(asked);
    }

    /// <summary>묻지 않고 숨긴다. 모두 숨길 때 쓴다.</summary>
    public void HideToTray()
    {
        FinishEdits();
        ClosePopups();
        if (DiscardsIfUnused())
            Close();
        else
            HideCore(wasAsked: false);
    }

    private void HideCore(bool wasAsked)
    {
        HidePrompt();
        SettingsButton.IsChecked = false; // 다시 열었을 때는 할 일부터 보인다.
        Hide();
        _windows.OnHidden(_viewModel, wasAsked);
    }

    /// <summary>새로 열고 아무것도 적지 않은 창은 트레이 메뉴에 쌓이지 않게 목록에서 없앤다. 없앴으면 창도 닫아야 한다.</summary>
    private bool DiscardsIfUnused() =>
        _viewModel.State.IsNew && InputBox.Text.Length == 0 && _viewModel.Lists.Remove(_viewModel);

    private void FinishEdits()
    {
        EndTitleEdit(save: true);
        EndTodoEdit(save: true);
        SaveTransparency();
        SaveHints(); // Alt+F4나 종료는 포커스를 옮기지 않아 LostFocus 저장이 일어나지 않을 수 있다.
    }

    private void ClosePopups()
    {
        FontPopup.IsOpen = false;
        ColorPopup.IsOpen = false;
        WindowsMenu.IsOpen = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        _undoOfferTimer.Stop();
        _transparencySaveTimer.Stop();
        _viewModel.Look.Changed -= ApplyLook;
        _viewModel.Settings.Update.PropertyChanged -= Update_PropertyChanged;
        base.OnClosed(e);
    }

    /// <summary>Shift를 누르고 있으면 모든 창을 숨긴다. 되돌릴 수 있는 일이라 묻지 않는다.</summary>
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            _windows.HideAll();
        else
            Close();
    }

    /// <summary>X가 지금 하는 일을 적는다. 마지막 창에서는 설정에 따라 다르다.</summary>
    private void CloseButton_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        var action = _windows.HasOtherOpen(_viewModel) || _viewModel.Settings.ClosesToTray ? "이 창 숨기기"
            : _viewModel.Settings.AsksOnClose ? "닫기" : "종료";
        ((Button)sender).ToolTip = $"{action}\nShift+클릭: 모두 숨기기";
    }

    // ───────── 창 메뉴 ─────────

    private void WindowsMenu_Opened(object? sender, EventArgs e)
    {
        // Popup은 왼쪽 끝을 맞추므로 너비의 차이만큼 옮긴다.
        WindowsMenu.HorizontalOffset = TitleButtons.ActualWidth - WindowsPanel.Width;
        NewWindowItem.Focus();
    }

    private void WindowsMenu_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        WindowsMenu.IsOpen = false;
        WindowsButton.Focus();
        e.Handled = true;
    }

    private void NewWindowItem_Click(object sender, RoutedEventArgs e) => OpenNew();

    private void OpenNew()
    {
        ClosePopups();
        _windows.OpenNew(_viewModel);
    }

    private void HideAllItem_Click(object sender, RoutedEventArgs e) => _windows.HideAll();

    private void TidyItem_Click(object sender, RoutedEventArgs e)
    {
        ClosePopups();
        _windows.Tidy(_viewModel);
    }

    /// <summary>할 일이 남아 있을 때만 묻는다.</summary>
    private void DeleteWindowItem_Click(object sender, RoutedEventArgs e)
    {
        ClosePopups();
        var count = _viewModel.Items.Count;
        if (count == 0)
        {
            _windows.Delete(_viewModel, opensNext: true);
            return;
        }
        DeleteQuestion.Text = $"'{_viewModel.Title}' 창을 지울까요?";
        DeleteWarning.Text = $"할 일 {count}개도 함께 지워지고\n되돌릴 수 없어요.";
        ShowPrompt(DeletePanel, KeepListButton);
    }

    // ───────── 묻는 창 ─────────

    private Button? _promptButton;
    private bool _choseTray;

    /// <param name="panel">보여 줄 물음. ClosePanel이나 DeletePanel.</param>
    /// <param name="first">먼저 포커스를 받을 버튼.</param>
    private void ShowPrompt(UIElement panel, Button first)
    {
        foreach (UIElement other in PromptPanels.Children)
            other.Visibility = other == panel ? Visibility.Visible : Visibility.Collapsed;
        Prompt.Visibility = Visibility.Visible;
        Page.IsEnabled = false;
        _promptButton = first;
        first.Focus();
    }

    private void HidePrompt()
    {
        Prompt.Visibility = Visibility.Collapsed;
        Page.IsEnabled = true;
    }

    /// <summary>고른 것을 저장하고 다시 닫는다. 이제는 묻지 않고 고른 대로 된다.</summary>
    private void TrayChoice_Click(object sender, RoutedEventArgs e)
    {
        HidePrompt();
        _viewModel.Settings.ClosesToTray = true;
        _choseTray = true;
        Close();
    }

    /// <summary>묻는 동안 트레이에서 다른 창을 열었더라도 고른 대로 앱을 끝낸다.</summary>
    private void ExitChoice_Click(object sender, RoutedEventArgs e)
    {
        HidePrompt();
        _viewModel.Settings.ClosesToTray = false;
        _windows.Exit();
    }

    private void KeepListButton_Click(object sender, RoutedEventArgs e)
    {
        HidePrompt();
        FocusPage();
    }

    private void DeleteListChoice_Click(object sender, RoutedEventArgs e)
    {
        HidePrompt(); // 그사이 다른 목록이 모두 지워졌으면 마지막 하나라서 지워지지 않는다.
        _windows.Delete(_viewModel, opensNext: true);
    }

    // ───────── 위치와 크기 ─────────
    // Window.Left/Top은 모니터 배율에 따라 뜻이 달라지는 논리 단위다.
    // 배율이 다른 모니터가 섞여도 같은 자리에 돌아오도록 실제 픽셀로 저장하고 옮긴다.

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(Handle).AddHook(WndProc);
        if (_viewModel.State is { WindowX: { } x, WindowY: { } y })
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
        const int setCursor = 0x0020, hitTest = 0x0084, borderPressed = 0x00A1, settingChange = 0x001A, sysCommand = 0x0112, sizeCommand = 0xF000, exitSizeMove = 0x0232;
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
            case settingChange when Marshal.PtrToStringUni(lParam) == WindowsMode.ChangeName: // 숨어 있는 창에도 온다.
                _viewModel.Settings.WindowsIsDark = WindowsMode.IsDark();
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

    /// <summary>이 창의 "+"를 눌렀을 때 새 창을 놓을 자리. 저장하는 값과 같이 그림자 여백까지 포함한 왼쪽 위다.</summary>
    /// <param name="others">화면에 있는 나머지 창들의 카드.</param>
    public (int X, int Y) PlaceBeside(IReadOnlyList<PixelRect> others)
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var card = WindowPlacement.Beside(GetCardBounds(), others, (int)(NewWindowGap * scale), (int)(NewWindowStep * scale),
            WorkAreaOf(Screen.FromHandle(Handle)));
        return (card.X - ShadowMargin, card.Y - ShadowMargin);
    }

    private void SavePlacement()
    {
        if (WindowState != WindowState.Normal)
            return;
        var window = GetBounds();
        var size = (Width: Math.Round(ActualWidth, 2), Height: Math.Round(ActualHeight, 2));
        var saved = _viewModel.State;
        if ((window.X, window.Y) == (saved.WindowX, saved.WindowY) && size == (saved.WindowWidth, saved.WindowHeight))
            return;
        _store.Update(_ => (saved.WindowX, saved.WindowY, saved.WindowWidth, saved.WindowHeight) = (window.X, window.Y, size.Width, size.Height));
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

    // ───────── 할 일 고치기 ─────────

    // 한 번에 하나만 고치므로 입력칸도 하나만 만들어 두고, 고칠 줄의 EditSlot에 끼웠다가 뺀다.

    private void TodoItems_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 체크, 삭제 버튼, 입력칸은 이 이벤트를 먼저 처리해서 여기까지 오지 않는다.
        if (e.ClickCount != 2 || RowIndexOf(e.OriginalSource) is not (>= 0 and var index))
            return;
        e.Handled = true;
        BeginTodoEdit(index);
        _editBox.CaretIndex = CaretIndexAt(e.GetPosition(_editBox));
    }

    private void BeginTodoEdit(int index)
    {
        var item = ItemAt(index);
        if (item == _editingItem || TodoPart<Decorator>(index, "EditSlot") is not { } slot)
            return;
        EndTodoEdit(save: true);
        _editingItem = item;
        item.IsEditing = true;
        _editBox.Text = item.Text;
        ForgetTyping(_editBox); // 앞서 고친 다른 할 일의 글자가 Ctrl+Z로 나오지 않게 한다.
        slot.Child = _editBox;
        _editBox.UpdateLayout();
        _editBox.Focus();
        _editBox.CaretIndex = _editBox.Text.Length;
    }

    /// <summary>제목과 마찬가지로 여러 곳에서 겹쳐 불려도 처음 한 번만 처리한다.</summary>
    private void EndTodoEdit(bool save)
    {
        if (_editingItem is not { } item)
            return;
        _editingItem = null;
        // 조합 중인 한글은 포커스가 떠날 때 확정되므로, 포커스를 먼저 옮기고 나서 읽는다.
        if (_editBox.IsKeyboardFocused)
            FocusRow(TodoItems.Items.IndexOf(item));
        if (save)
            item.Text = _editBox.Text;
        item.IsEditing = false;
        ((Decorator)_editBox.Parent).Child = null;
    }

    private void EditBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        e.Handled = true;
        EndTodoEdit(save: false);
    }

    /// <summary>두 번 누른 자리에서 가장 가까운 글자 사이.</summary>
    private int CaretIndexAt(Point point)
    {
        var index = _editBox.GetCharacterIndexFromPoint(point, snapToText: true);
        if (index < 0)
            return _editBox.Text.Length;
        var left = _editBox.GetRectFromCharacterIndex(index).X;
        var right = _editBox.GetRectFromCharacterIndex(index, trailingEdge: true).X;
        return point.X > (left + right) / 2 ? index + 1 : index;
    }

    // ───────── 지우기와 되돌리기 ─────────

    private void DeleteDoneButton_Click(object sender, RoutedEventArgs e)
    {
        _bottomRowClickedAt = Environment.TickCount64;
        _viewModel.DeleteDone();
        FocusRowLater(0); // 버튼이 사라지므로 포커스를 옮겨 둔다.
    }

    private void BottomRow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Up:
                FocusRow(TodoItems.Items.Count - 1);
                break;
            case Key.Left:
                DeleteDoneButton.Focus(); // 숨어 있으면 포커스가 그대로 남는다.
                break;
            case Key.Right:
                UndoButton.Focus();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>목록 아래의 버튼 중 보이는 첫 번째로 간다. 둘 다 숨어 있으면 포커스가 그대로 남는다.</summary>
    private void FocusBottomRow()
    {
        if (!DeleteDoneButton.Focus())
            UndoButton.Focus();
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        _bottomRowClickedAt = Environment.TickCount64;
        UndoDelete();
    }

    /// <summary>
    /// 버튼을 누르면 옆 버튼이 나오거나 사라지면서 자리가 바뀐다.
    /// 두 번 눌렀을 때 두 번째가 그 자리에 온 다른 버튼을 누르지 않도록 잠깐은 무시한다.
    /// </summary>
    private void BottomRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
        e.Handled = Environment.TickCount64 - _bottomRowClickedAt < System.Windows.Forms.SystemInformation.DoubleClickTime;

    /// <summary>
    /// Ctrl+Z가 할 일을 되살릴 차례인지. 글자를 고치는 중이면 글자 되돌리기에 양보한다.
    /// 새 할 일 입력칸은 할 일을 지운 뒤로 글자를 쓰지 않았을 때만(되돌릴 글자가 없을 때만) 할 일을 되살린다.
    /// </summary>
    private bool UndoesDelete => TodoPage.IsVisible && Page.IsEnabled && !ColorPopup.IsOpen
        && (Keyboard.FocusedElement is not TextBox box
            || (box == InputBox && !InputBox.CanUndo && !_newTodoInput.IsComposing));

    private void UndoDelete()
    {
        if (_viewModel.UndoDelete() is { } index)
            FocusRowLater(index);
        else if (UndoButton.IsKeyboardFocused)
            InputBox.Focus(); // 버튼이 곧 사라진다.
    }

    /// <summary>지우거나 되돌릴 때마다 시간을 처음부터 다시 잰다.</summary>
    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.UndoOffers))
            return;
        _undoOfferTimer.Stop();
        if (_viewModel.UndoOffers > 0)
            _undoOfferTimer.Start();
    }

    /// <summary>누르려는 참이거나 색 고르는 창에 가려져 있으면 없애지 않고 한 번 더 기다린다.</summary>
    private void UndoOfferTimer_Tick(object? sender, EventArgs e)
    {
        if (!UndoButton.IsMouseOver && !UndoButton.IsKeyboardFocused && !ColorPopup.IsOpen)
            _viewModel.WithdrawUndoOffers();
    }

    /// <summary>입력칸이 기억하는 글자 되돌리기 기록을 비운다.</summary>
    private static void ForgetTyping(TextBox box)
    {
        box.IsUndoEnabled = false;
        box.IsUndoEnabled = true;
    }

    // ───────── 색깔별로 모아 보기 ─────────

    /// <summary>다른 색을 고르면 목록의 맨 위부터 보여 준다. 색 목록만 새로 만들어졌을 때는 같은 색이 다시 선택되므로 그대로 둔다.</summary>
    private void FilterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FilterList.SelectedItem is not ColorFilter filter)
            return;
        var isSame = filter.Color?.Key == _shownFilter.Color?.Key;
        _shownFilter = filter;
        if (isSame)
            return;
        ListScroll.ScrollToTop();
    }

    private void FilterList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
                SelectFilter(FilterList.SelectedIndex - 1);
                break;
            case Key.Right:
                SelectFilter(FilterList.SelectedIndex + 1);
                break;
            case Key.Up:
                InputBox.Focus();
                break;
            case Key.Down:
                FocusRow(0);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>끝에서 더 가면 반대쪽 끝으로 돌아간다.</summary>
    private void SelectFilter(int index)
    {
        FilterList.SelectedIndex = (index + FilterList.Items.Count) % FilterList.Items.Count;
        (FilterList.ItemContainerGenerator.ContainerFromIndex(FilterList.SelectedIndex) as UIElement)?.Focus();
    }

    /// <summary>색 줄을 접고 전체 보기로 돌아간다. 목록의 줄이 새로 만들어지므로 포커스를 있던 할 일로 되돌린다.</summary>
    private void CloseFilter()
    {
        var focused = RowIndexOf(Keyboard.FocusedElement) is >= 0 and var index ? ItemAt(index) : null;
        if (FilterList.IsKeyboardFocusWithin)
            FilterButton.Focus();
        _viewModel.IsFilterOpen = false;
        if (focused is not null)
            FocusRowLater(TodoItems.Items.IndexOf(focused));
    }

    // ───────── 설정 화면 ─────────

    /// <summary>지금 보이는 화면으로 포커스를 옮긴다. 설정 화면이면 입력칸이 숨어 있어 포커스를 받지 못한다.</summary>
    private void FocusPage()
    {
        if (Prompt.IsVisible)
            _promptButton?.Focus();
        else if (SettingsButton.IsChecked == true)
            SettingsButton.Focus();
        else
            InputBox.Focus();
    }

    private void SettingsButton_Unchecked(object sender, RoutedEventArgs e) =>
        GeneralButton.IsChecked = LookButton.IsChecked = HintsButton.IsChecked = false;

    /// <summary>글꼴이 크면 펼친 칸이 창 아래로 넘칠 수 있으므로 보이는 곳까지 스크롤한다.</summary>
    private void GeneralButton_Checked(object sender, RoutedEventArgs e)
    {
        GeneralPanel.UpdateLayout();
        GeneralPanel.BringIntoView();
    }

    // ───────── 업데이트 ─────────

    /// <summary>트레이 메뉴의 "업데이트 확인". 결과와 업데이트 버튼이 있는 설정 화면을 열고 바로 확인한다.</summary>
    public void CheckUpdate()
    {
        HidePrompt();
        SettingsButton.IsChecked = true;
        GeneralButton.IsChecked = true;
        ShowAndActivate();
        UpdateButton.Focus();
        ShowUpdatePanel();
        _ = _viewModel.Settings.Update.CheckAsync();
    }

    /// <summary>고치던 것을 모두 저장하고, 아직 추가하지 않은 할 일은 다시 켜졌을 때 이어 쓰게 적어 둔다.</summary>
    public void SaveForRestart()
    {
        EndTitleEdit(save: true);
        EndTodoEdit(save: true);
        SaveHints();
        _store.Update(_ => _viewModel.State.Draft = InputBox.Text.Length > 0 ? InputBox.Text : null);
    }

    public void ForgetDraft() => _store.Update(_ => _viewModel.State.Draft = null);

    private void UpdateButton_Click(object sender, RoutedEventArgs e) => _ = _viewModel.Settings.Update.RunAsync();

    /// <summary>Enter를 누르고 있으면 Click이 되풀이되어, 확인에 이어 업데이트까지 눌릴 수 있다.</summary>
    private void UpdateButton_PreviewKeyDown(object sender, KeyEventArgs e) => e.Handled = e.IsRepeat && e.Key == Key.Enter;

    private void CancelUpdateButton_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.Focus(); // 취소 버튼은 곧 사라진다.
        _viewModel.Settings.Update.Cancel();
    }

    /// <summary>안내와 취소 버튼이 새로 나오면 창 아래로 넘칠 수 있으므로 보이는 곳까지 스크롤한다.</summary>
    private void Update_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpdateViewModel.Step))
            ShowUpdatePanel();
    }

    private void ShowUpdatePanel()
    {
        UpdatePanel.UpdateLayout();
        UpdatePanel.BringIntoView();
    }

    private void LookButton_Checked(object sender, RoutedEventArgs e)
    {
        LookPanel.UpdateLayout();
        LookPanel.BringIntoView();
    }

    /// <summary>끄는 동안 창은 바로 바뀌지만, 파일에는 멈추고 나서 한 번만 쓴다.</summary>
    private void TransparencySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _transparencySaveTimer.Stop();
        _transparencySaveTimer.Start();
    }

    private void SaveTransparency()
    {
        if (!_transparencySaveTimer.IsEnabled)
            return;
        _transparencySaveTimer.Stop();
        _viewModel.Settings.SaveTransparency();
    }

    /// <summary>
    /// 손잡이가 아닌 곳을 누르면 Slider가 손잡이를 그 자리로 옮기고 끝낸다.
    /// 이어서 손잡이도 눌린 것으로 해 주어, 놓지 않고 그대로 끌 수 있게 한다.
    /// </summary>
    private void TransparencySlider_Pressed(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled || TransparencySlider.Template.FindName("PART_Track", TransparencySlider) is not Track { Thumb: { } thumb })
            return;
        TransparencySlider.UpdateLayout(); // 손잡이가 옮겨진 자리에서 끌기를 시작해야 한다.
        thumb.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, e.ChangedButton) { RoutedEvent = MouseLeftButtonDownEvent });
    }

    private void RestoreColorsButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Palette.RestoreDefaults();
        LookButton.Focus(); // 버튼이 사라지므로 포커스를 옮겨 둔다.
    }

    private void HintsButton_Checked(object sender, RoutedEventArgs e)
    {
        HintsPanel.UpdateLayout();
        HintsPanel.BringIntoView();
    }

    private void SaveHints()
    {
        InputHintBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        EmptyHintBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    // Preview가 아닌 KeyDown이라서, 제목 고치기나 글꼴 목록이 먼저 쓴 Esc는 여기까지 오지 않는다.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Prompt.IsVisible)
        {
            HidePrompt(); // 고르지 않았으므로 다음에 다시 묻는다.
            FocusPage();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SettingsButton.IsChecked == true)
        {
            SettingsButton.IsChecked = false;
            SettingsButton.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _viewModel.IsFilterOpen)
        {
            CloseFilter();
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
        if (TodoItems.Items.IsEmpty)
            FocusBottomRow(); // 다 지운 뒤에도 "삭제 취소"로 갈 수 있게 한다.
        else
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

        if (e.Key == Key.F2 && !Prompt.IsVisible && !ColorPopup.IsOpen)
        {
            // 할 일에 포커스가 있으면 그 할 일을, 아니면 제목을 고친다.
            if (RowIndexOf(Keyboard.FocusedElement) is >= 0 and var index)
                BeginTodoEdit(index);
            else
                BeginTitleEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && UndoesDelete)
        {
            UndoDelete();
            e.Handled = true;
        }
        else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && !Prompt.IsVisible)
        {
            OpenNew();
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
        if (!_editBox.IsMouseOver)
            EndTodoEdit(save: true);
        base.OnPreviewMouseDown(e);
    }

    private void TodoItems_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var index = RowIndexOf(e.OriginalSource);
        if (index < 0 || e.OriginalSource == _editBox) // 고치는 중의 방향키와 Delete는 글자에 쓴다.
            return;

        if (IsMenuKey(e))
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
                if (index + 1 < TodoItems.Items.Count)
                    FocusRow(index + 1);
                else
                    FocusBottomRow();
                break;
            case Key.Delete:
                _viewModel.DeleteCommand.Execute(ItemAt(index));
                FocusRowLater(index);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>키보드에서 우클릭에 해당하는 메뉴 키나 Shift+F10인지. F10은 Alt처럼 Key.System으로 온다.</summary>
    private static bool IsMenuKey(KeyEventArgs e) => e.Key == Key.Apps
        || (e.Key == Key.System && e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift);

    private void TodoItems_Click(object sender, RoutedEventArgs e)
    {
        // Click은 Command보다 먼저 온다. 아직 지워지기 전이라 몇 번째 줄인지 알 수 있다.
        if (e.OriginalSource is Button)
            FocusRowLater(RowIndexOf(e.OriginalSource));
    }

    /// <summary>지우거나 되살린 뒤에 포커스를 옮긴다. 마지막 줄을 지웠으면 그 앞줄로 간다. 목록이 바뀐 직후에는 줄이 아직 만들어지지 않았으므로 화면에 반영된 다음에 옮긴다.</summary>
    private void FocusRowLater(int index) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        FocusRow(Math.Min(index, TodoItems.Items.Count - 1)));

    // 줄 번호는 모두 화면에 보이는 순서다. 모아 보는 중이면 _viewModel.Items의 번호와 다르다.

    private TodoItemViewModel ItemAt(int index) => (TodoItemViewModel)TodoItems.Items[index];

    private int RowIndexOf(object? source) =>
        source is DependencyObject element && TodoItems.ContainerFromElement(element) is { } row
            ? TodoItems.ItemContainerGenerator.IndexFromContainer(row)
            : -1;

    /// <summary>그 줄의 체크로 포커스를 옮긴다. 줄이 없으면 입력칸으로 간다.</summary>
    private void FocusRow(int index)
    {
        if (TodoPart<CheckBox>(index, "Check") is { } check)
            check.Focus();
        else
            InputBox.Focus();
    }

    /// <summary>TodoItemTemplate 안에서 이름으로 찾은 요소. 그 줄이 없으면 null.</summary>
    private T? TodoPart<T>(int index, string name) where T : class =>
        index >= 0 && TodoItems.ItemContainerGenerator.ContainerFromIndex(index) is ContentPresenter row
            ? TodoItems.ItemTemplate.FindName(name, row) as T
            : null;

    // ───────── 할 일 색 고르기 ─────────

    private void TodoItems_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var index = RowIndexOf(e.OriginalSource);
        if (index < 0 || _editBox.IsMouseOver) // 고치는 칸에서는 붙여넣기 등이 있는 기본 메뉴가 뜬다.
            return;
        OpenColorPopup(index);
        e.Handled = true;
    }

    private void OpenColorPopup(int index)
    {
        if (TodoItems.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement row)
            return;
        FillColorPopup(ItemAt(index));
        ColorPopup.PlacementTarget = row;
        ColorPopup.HorizontalOffset = (row.ActualWidth - ColorPanel.Width) / 2;
        ColorPopup.IsOpen = true;
        FocusChoice(Math.Max(0, ColorChoices.Items.Cast<ColorChoice>().ToList().FindIndex(c => c.IsCurrent)));
    }

    private void FocusChoice(int index)
    {
        ColorPanel.UpdateLayout(); // 버튼이 만들어져야 포커스를 줄 수 있다.
        if (ColorChoices.ItemContainerGenerator.ContainerFromIndex(index) is ContentPresenter { } choice
            && VisualTreeHelper.GetChildrenCount(choice) > 0
            && VisualTreeHelper.GetChild(choice, 0) is Button button)
            button.Focus();
    }

    private void FillColorPopup(TodoItemViewModel item)
    {
        _coloringItem = item;
        ShowMaker(false);
        TodoColor?[] colors = [null, .. _viewModel.Palette.Colors];
        ColorChoices.ItemsSource = colors.Select(c => new ColorChoice(c, c == item.Color))
            .Append(new ColorChoice(null, IsAdd: true))
            .ToList();
        ColorName.Text = item.Color?.Name ?? "";
    }

    private void ColorPanel_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is Button { DataContext: ColorChoice choice })
            ColorName.Text = choice.Color is null ? choice.Name : $"{choice.Name} · 우클릭하면 고치기";
    }

    /// <summary>MouseEnter가 아니라 MouseMove라서, 창이 커서 밑에 떴다는 이유만으로 고르던 색이 바뀌지 않는다.</summary>
    private void ColorPanel_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { TemplatedParent: Button { IsKeyboardFocused: false, DataContext: ColorChoice } button })
            button.Focus();
    }

    private void ColorPanel_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button { DataContext: ColorChoice choice })
            return; // 색을 만들고 고치는 버튼은 따로 처리한다.
        if (choice.IsAdd)
            OpenMaker(null);
        else
            PaintAndClose(choice.Color);
    }

    private void ColorPanel_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: ColorChoice { Color: { } color } })
            OpenMaker(color);
        e.Handled = !HexBox.IsMouseOver; // 색 값 칸에서는 붙여넣기 등이 있는 기본 메뉴가 뜬다.
    }

    private void ColorPanel_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && MakerPanel.IsVisible)
            CloseMaker();
        else if (e.Key == Key.Escape)
            CloseColorPopup();
        else if (e.Key == Key.Enter && MakerPanel.IsVisible && e.OriginalSource is not Button)
            MakeColor();
        else if (IsMenuKey(e) && e.OriginalSource is Button { DataContext: ColorChoice { Color: { } editing } })
            OpenMaker(editing);
        else if (e.Key == Key.Delete && e.OriginalSource is Button { DataContext: ColorChoice { Color: { } deleting } })
            DeleteColor(deleting);
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && ChoicesPanel.IsVisible && _viewModel.UndoesColor)
            UndoDeleteColor();
        else
            return;
        e.Handled = true;
    }

    private void DeleteColor(TodoColor color)
    {
        var index = 1 + _viewModel.Palette.IndexOf(color); // 맨 앞은 "색 없음"이다.
        _viewModel.DeleteColor(color);
        ReturnToChoices(index); // 뒤에 있던 색이나 "+"가 그 자리로 온다.
        ColorName.Text = "지웠어요 · Ctrl+Z로 되돌리기";
    }

    private void UndoDeleteColor()
    {
        var before = _viewModel.Palette.Colors.ToHashSet();
        _viewModel.UndoDelete();
        ReturnToChoices(1 + _viewModel.Palette.Colors.ToList().FindIndex(c => !before.Contains(c)));
    }

    /// <summary>색 목록이 바뀐 뒤에 색 고르는 창을 새로 채운다.</summary>
    private void ReturnToChoices(int index)
    {
        if (_coloringItem is not { } item)
            return;
        FillColorPopup(item);
        // 전체 보기로 돌아가면 줄이 새로 만들어진다. 창이 없어진 줄에 붙어 있지 않게 새 줄로 옮긴다.
        TodoItems.UpdateLayout();
        if (TodoItems.ItemContainerGenerator.ContainerFromItem(item) is UIElement row && row != ColorPopup.PlacementTarget)
            ColorPopup.PlacementTarget = row;
        FocusChoice(index);
    }

    private void PaintAndClose(TodoColor? color)
    {
        if (_coloringItem is not { } item)
            return;
        var index = TodoItems.Items.IndexOf(item);
        item.ColorKey = color?.Key;
        ColorPopup.IsOpen = false;
        // 모아 보는 중에 다른 색으로 바꾸면 이 할 일은 목록에서 나간다. 그때는 그 자리에 온 줄로 간다.
        var now = TodoItems.Items.IndexOf(item);
        FocusRowLater(now >= 0 ? now : index);
    }

    private void CloseColorPopup()
    {
        ColorPopup.IsOpen = false;
        if (_coloringItem is { } item)
            FocusRow(TodoItems.Items.IndexOf(item));
    }

    // ───────── 색 만들기와 고치기 ─────────

    private void ShowMaker(bool show)
    {
        MakerPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ChoicesPanel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <param name="editing">고칠 색. null이면 새 색을 만들고, 지금 이 할 일의 색에서 시작한다.</param>
    private void OpenMaker(TodoColor? editing)
    {
        _editingColor = editing;
        var from = editing ?? _coloringItem?.Color ?? _viewModel.Palette.Colors.FirstOrDefault();
        _viewModel.ColorMaker.Start(from?.Value ?? Colors.Gray);
        MakerPreview.Text = _coloringItem?.Text;
        MakeButton.Content = editing is null ? "추가" : "저장";
        DeleteColorButton.Visibility = editing is null ? Visibility.Collapsed : Visibility.Visible;
        ShowMaker(true);
        ColorPanel.UpdateLayout();
        ShadePad.Focus();
    }

    /// <summary>만들던 것을 버리고, 고치던 색이나 "+"로 돌아간다.</summary>
    private void CloseMaker()
    {
        ShowMaker(false);
        FocusChoice(_editingColor is null ? ColorChoices.Items.Count - 1 : 1 + _viewModel.Palette.IndexOf(_editingColor));
    }

    /// <summary>새 색은 이 할 일에 바로 칠하고 닫는다. 고친 색은 그 색을 쓰는 할 일이 모두 따라 바뀐다.</summary>
    private void MakeColor()
    {
        if (_viewModel.ColorMaker.Color is not { } made)
            return;
        if (_editingColor is not { } editing)
        {
            PaintAndClose(_viewModel.Palette.Add(made.Value));
            return;
        }
        var index = 1 + _viewModel.Palette.IndexOf(editing);
        _viewModel.Palette.Change(editing, made.Value);
        ReturnToChoices(index);
    }

    private void MakeButton_Click(object sender, RoutedEventArgs e) => MakeColor();

    private void CancelMakeButton_Click(object sender, RoutedEventArgs e) => CloseMaker();

    private void DeleteColorButton_Click(object sender, RoutedEventArgs e)
    {
        if (_editingColor is { } editing)
            DeleteColor(editing);
    }

    // ───────── 글꼴 목록 ─────────

    private void FontPopup_Opened(object? sender, EventArgs e)
    {
        _viewModel.Settings.LoadFonts();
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

    public PixelRect GetCardBounds()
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
