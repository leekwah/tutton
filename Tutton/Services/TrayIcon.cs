using Forms = System.Windows.Forms;

namespace Tutton.Services;

/// <summary>WPF에는 트레이 아이콘이 없어서 WinForms의 NotifyIcon을 감싸 쓴다.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly System.Drawing.Icon _image;

    public TrayIcon(Action open, Action checkUpdate, Action exit)
    {
        using (var stream = System.Windows.Application.GetResourceStream(
                   new Uri("pack://application:,,,/Assets/app.ico")).Stream)
        {
            _image = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }

        _menu.Items.Add("열기", null, (_, _) => open());
        _menu.Items.Add("업데이트 확인", null, (_, _) => checkUpdate());
        _menu.Items.Add("종료", null, (_, _) => exit());

        _icon = new Forms.NotifyIcon { Icon = _image, Text = "할 일", ContextMenuStrip = _menu, Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                open();
        };
    }

    public void Notify(string title, string message) =>
        _icon.ShowBalloonTip(5000, title, message, Forms.ToolTipIcon.Warning);

    public void Dispose()
    {
        // 숨기지 않고 끝내면 마우스를 올릴 때까지 죽은 아이콘이 트레이에 남는다.
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _image.Dispose();
    }
}
