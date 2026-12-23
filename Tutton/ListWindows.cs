using System.Windows;
using Tutton.Models;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>
/// 할 일 목록마다 창 하나를 짝지어 열고, 숨기고, 닫는다. 목록은 <see cref="TodoLists"/>에 있고 여기에는 창만 있다.
/// 숨은 채로 시작한 목록의 창은 처음 열 때 만든다.
/// </summary>
public sealed class ListWindows(StateStore store, TodoLists lists, SettingsViewModel settings)
{
    private readonly Dictionary<MainViewModel, MainWindow> _windows = [];
    private readonly List<MainViewModel> _recent = []; // 마지막에 쓴 창이 맨 뒤에 있다.
    private ListsWindow? _listsWindow;
    private bool _hasExited;

    /// <summary>모든 창이 정말 닫혔다. 앱을 끝낼 때다.</summary>
    public event Action? Exited;

    /// <summary>창을 처음으로 숨겼다. 어디서 다시 여는지 한 번 알려 준다. 무엇을 숨겼는지를 문장으로 넘긴다.</summary>
    public event Action<string>? FirstHidden;

    /// <summary>true면 창이 묻지도 숨지도 않고 정말 닫힌다. 종료할 때와 Windows가 꺼질 때 켠다.</summary>
    public bool IsExiting { get; set; }

    public TodoLists Lists => lists;

    public SettingsViewModel Settings => settings;

    private IEnumerable<MainViewModel> Open => lists.Items.Where(l => l.IsOpen);

    /// <summary>마지막에 쓴 창. 화면에 하나도 없으면 가장 나중에 숨긴 창이다.</summary>
    private MainViewModel Current => _recent.LastOrDefault(l => l.IsOpen) ?? Open.LastOrDefault() ?? lists.LastHidden;

    /// <summary>화면에 두었던 창을 모두 앞으로 가져온다. 하나도 없으면 마지막에 숨긴 창을 연다. 켤 때와 다시 실행했을 때 부른다.</summary>
    public void ShowAll()
    {
        var last = Current;
        foreach (var list in Open.Where(l => l != last).OrderBy(_recent.IndexOf).ToList())
            Show(list);
        Show(last); // 마지막에 쓴 창이 맨 앞에 오고 키보드도 받는다.
    }

    public MainWindow Show(MainViewModel list)
    {
        list.IsOpen = true;
        if (!_windows.TryGetValue(list, out var window))
        {
            settings.WindowsIsDark = WindowsMode.IsDark(); // 창이 하나도 없던 동안 바뀌었으면 알림을 받지 못했다.
            window = _windows[list] = new MainWindow(list, store, this);
            window.Activated += (_, _) => MarkRecent(list);
            window.Closed += (_, _) => OnClosed(list);
        }
        MarkRecent(list);
        window.ShowAndActivate();
        return window;
    }

    private void MarkRecent(MainViewModel list)
    {
        _recent.Remove(list);
        _recent.Add(list);
    }

    /// <summary>빈 목록의 새 창을 지금 창 옆에 연다. 화면에 창이 없으면 처음 켰을 때의 자리에 연다.</summary>
    public MainWindow OpenNew(MainViewModel? from = null)
    {
        from ??= Current;
        var list = lists.Add(from);
        if (from.IsOpen && _windows.TryGetValue(from, out var window))
        {
            var others = Open.Where(l => l != from && _windows.ContainsKey(l)).Select(l => _windows[l].GetCardBounds());
            var (x, y) = window.PlaceBeside([.. others]);
            (list.State.WindowX, list.State.WindowY) = (x, y);
        }
        return Show(list);
    }

    /// <summary>설정에서 업데이트를 확인하는 화면을 연다.</summary>
    public void CheckUpdate() => Show(Current).CheckUpdate();

    public bool HasOtherOpen(MainViewModel list) => Open.Any(l => l != list);

    /// <summary>창이 닫히는 것을 막지 않아도 되는지. 앱을 끝내는 중이거나 목록이 지워졌을 때다.</summary>
    public bool AllowsClose(MainViewModel list) => IsExiting || !lists.Items.Contains(list);

    /// <summary>창이 자신을 숨긴 뒤에 부른다.</summary>
    /// <param name="wasAsked">방금 "트레이로 숨기기"를 직접 골랐는지. 어디로 갔는지 아니까 알리지 않는다.</param>
    public void OnHidden(MainViewModel list, bool wasAsked)
    {
        list.IsOpen = false;
        if (store.State.KnowsTray)
            return;
        // 창이 하나뿐이면 지금까지처럼 조용히 숨긴다.
        if (!wasAsked && !lists.CanRemove)
            return;
        store.Update(s => s.KnowsTray = true);
        if (!wasAsked)
            FirstHidden?.Invoke($"'{list.Title}' 창을 숨겼어요");
    }

    /// <summary>모든 창을 트레이로 숨긴다. 앱을 끝내지 않으므로 마지막 창에서도 묻지 않는다.</summary>
    public void HideAll()
    {
        var tells = !store.State.KnowsTray;
        store.Update(s => s.KnowsTray = true); // 창마다 알리지 않고 아래에서 한 번만 알린다.
        _listsWindow?.Close();
        foreach (var list in Open.OrderBy(_recent.IndexOf).ToList())
            _windows[list].HideToTray();
        if (tells)
            FirstHidden?.Invoke("모든 창을 숨겼어요");
    }

    /// <summary>숨긴 창을 모두 연다. 나중에 숨긴 창이 앞에 온다.</summary>
    public void OpenHidden()
    {
        foreach (var list in lists.Items.Where(l => !l.IsOpen).OrderBy(l => l.State.HiddenAt).ToList())
            Show(list);
    }

    /// <summary>숨긴 창까지 모두 보고 골라 여는 창을 연다.</summary>
    /// <param name="from">누른 창. 그 창의 가운데에 같은 테마로 뜬다. 트레이에서 열면 null이고 화면 가운데에 뜬다.</param>
    public void OpenLists(MainViewModel? from = null)
    {
        _listsWindow?.Close();
        _listsWindow = new ListsWindow(this, (from ?? Current).Look) { Topmost = Open.Any(l => l.IsPinned) };
        _listsWindow.Closed += (sender, _) =>
        {
            if (_listsWindow == sender)
                _listsWindow = null;
        };
        _listsWindow.ShowOver(from is null ? null : _windows.GetValueOrDefault(from));
    }

    /// <summary>목록을 지우고 창을 닫는다.</summary>
    /// <param name="opensNext">화면에 남은 창이 없으면 숨겨 둔 것 하나를 열지.</param>
    public void Delete(MainViewModel list, bool opensNext)
    {
        if (!lists.Remove(list))
            return;
        if (_windows.TryGetValue(list, out var window))
            window.Close();
        if (opensNext && !Open.Any())
            Show(lists.LastHidden);
    }

    private void OnClosed(MainViewModel list)
    {
        _windows.Remove(list);
        _recent.Remove(list);
        if (IsExiting)
            Exit();
    }

    /// <summary>업데이트로 다시 켜기 전에 창마다 고치던 것을 저장한다.</summary>
    public void SaveForRestart()
    {
        foreach (var window in _windows.Values)
            window.SaveForRestart();
    }

    public void ForgetDrafts()
    {
        foreach (var window in _windows.Values)
            window.ForgetDraft();
    }

    /// <summary>창을 모두 닫고 앱을 끝낸다. 떠 있던 창은 다음에 켤 때 다시 뜬다.</summary>
    public void Exit()
    {
        IsExiting = true;
        if (_hasExited)
            return;
        _hasExited = true; // 아래에서 닫는 창들도 이 메서드를 다시 부른다.
        _listsWindow?.Close();
        foreach (var window in _windows.Values.ToList())
            window.Close();
        Exited?.Invoke();
    }
}
