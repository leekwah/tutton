using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Tutton.Services;

/// <summary>트레이 메뉴에 나오는 창 하나.</summary>
public sealed record TrayWindow(string Title, System.Drawing.Color Color, bool IsHidden, Action Open);

/// <summary>WPF에는 트레이 아이콘이 없어서 WinForms의 NotifyIcon을 감싸 쓴다.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly System.Drawing.Icon _image;

    private readonly Func<IReadOnlyList<TrayWindow>> _windows;
    private readonly List<Forms.ToolStripItem> _windowItems = [];

    /// <param name="windows">모든 창. 메뉴를 열 때마다 물어본다.</param>
    /// <param name="isTransparent">창이 비치는 중인지. 메뉴를 열 때마다 물어본다.</param>
    public TrayIcon(Func<IReadOnlyList<TrayWindow>> windows, Action openHidden, Action hideAll, Action openNew, Action openLists,
        Func<bool> isTransparent, Action resetTransparency, Action checkUpdate, Action exit)
    {
        _windows = windows;
        using (var stream = System.Windows.Application.GetResourceStream(
                   new Uri("pack://application:,,,/Assets/app.ico")).Stream)
        {
            _image = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }

        var openAll = _menu.Items.Add("모두 열기", null, (_, _) => openHidden());
        var hide = _menu.Items.Add("모두 숨기기", null, (_, _) => hideAll());
        ((Forms.ToolStripMenuItem)hide).ShortcutKeyDisplayString = "Shift+X";
        var line = new Forms.ToolStripSeparator();
        _menu.Items.Add(line);
        _menu.Items.Add("새 창", null, (_, _) => openNew());
        _menu.Items.Add("할 일 목록", null, (_, _) => openLists());
        var reset = _menu.Items.Add("투명도 되돌리기", null, (_, _) => resetTransparency());
        _menu.Items.Add("업데이트 확인", null, (_, _) => checkUpdate());
        _menu.Items.Add("종료", null, (_, _) => exit());
        _menu.Opening += (_, _) => Refill(); // 키보드로 열 때는 누르는 순간이 없다.

        void Refill()
        {
            var all = ListWindows();
            // 할 것이 있을 때만 보인다. 창이 하나면 "열기"가 있으므로 "모두 열기"는 필요 없다.
            openAll.Available = all.Count > 1 && all.Any(w => w.IsHidden);
            hide.Available = all.Any(w => !w.IsHidden);
            line.Available = openAll.Available || hide.Available;
            reset.Visible = isTransparent(); // 되돌릴 것이 없으면 메뉴에 두지 않는다.
        }

        _icon = new Forms.NotifyIcon { Icon = _image, Text = "할 일", ContextMenuStrip = _menu, Visible = true };
        // 메뉴의 자리는 열리기(Opening) 전에 크기를 보고 정해지므로, 누르는 순간에 미리 채워 둔다.
        _icon.MouseDown += (_, _) => Refill();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                OpenOrChoose();
        };
    }

    /// <summary>창이 하나면 바로 열고, 여러 개면 고를 수 있게 메뉴를 보여 준다.</summary>
    private void OpenOrChoose()
    {
        if (_windows() is [var only])
        {
            only.Open();
            return;
        }
        SetForegroundWindow(_menu.Handle); // 앞에 있는 창이 아니면 바깥을 눌러도 메뉴가 닫히지 않는다.
        _menu.Show(Forms.Cursor.Position, Forms.ToolStripDropDownDirection.AboveLeft);
    }

    /// <summary>메뉴 맨 위에 창들을 다시 채운다.</summary>
    private IReadOnlyList<TrayWindow> ListWindows()
    {
        foreach (var item in _windowItems)
        {
            item.Image?.Dispose();
            item.Dispose(); // 메뉴에서도 빠진다.
        }
        _windowItems.Clear();

        var windows = _windows();
        foreach (var window in windows)
        {
            // &는 밑줄 표시로 쓰이는 글자라서 두 번 적어야 그대로 보인다.
            _windowItems.Add(new Forms.ToolStripMenuItem(window.Title.Replace("&", "&&"), Swatch(window.Color), (_, _) => window.Open())
            {
                ShortcutKeyDisplayString = window.IsHidden ? "숨김" : "",
            });
        }
        if (windows.Count == 1)
            _windowItems[0].Text = "열기";
        _windowItems.Add(new Forms.ToolStripSeparator());
        for (var i = 0; i < _windowItems.Count; i++)
            _menu.Items.Insert(i, _windowItems[i]);
        return windows;
    }

    /// <summary>창의 테마 색을 칠한 작은 네모.</summary>
    private static System.Drawing.Bitmap Swatch(System.Drawing.Color color)
    {
        var size = Forms.SystemInformation.SmallIconSize;
        var image = new System.Drawing.Bitmap(size.Width, size.Height);
        using var canvas = System.Drawing.Graphics.FromImage(image);
        using var fill = new System.Drawing.SolidBrush(color);
        var box = new System.Drawing.Rectangle(size.Width / 8, size.Height / 8, size.Width * 3 / 4, size.Height * 3 / 4);
        canvas.FillRectangle(fill, box);
        canvas.DrawRectangle(System.Drawing.Pens.Gray, box);
        return image;
    }

    public void Notify(string title, string message, bool isProblem = true) =>
        _icon.ShowBalloonTip(5000, title, message, isProblem ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        // 숨기지 않고 끝내면 마우스를 올릴 때까지 죽은 아이콘이 트레이에 남는다.
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _image.Dispose();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);
}
