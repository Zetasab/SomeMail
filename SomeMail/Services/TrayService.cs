using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace SomeMail.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private System.Drawing.Icon? _icon;
    private IntPtr _iconHandle;
    private readonly Forms.ToolStripItem _openItem;
    private readonly Forms.ToolStripItem _exitItem;
    private bool? _showingUnreadDot;

    public TrayService()
    {
        var menu = new Forms.ContextMenuStrip();
        _openItem = menu.Items.Add(Loc.Get("Tray.Open"), null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        _exitItem = menu.Items.Add(Loc.Get("Tray.Exit"), null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new Forms.NotifyIcon { ContextMenuStrip = menu, Text = "SomeMail" };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
        };

        SetUnreadTotal(0);
        _notifyIcon.Visible = true;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public void SetUnreadTotal(int total)
    {
        var showDot = total > 0;
        if (_showingUnreadDot != showDot)
        {
            ReplaceIcon(IconFactory.CreateAppIcon(32, showDot));
            _showingUnreadDot = showDot;
        }

        _notifyIcon.Text = total > 0 ? $"SomeMail · {Loc.Format("Unread.Count", total)}" : "SomeMail";
    }

    public void RefreshTexts()
    {
        _openItem.Text = Loc.Get("Tray.Open");
        _exitItem.Text = Loc.Get("Tray.Exit");
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        ReleaseIcon();
    }

    private void ReplaceIcon(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;

        using var bitmap = new System.Drawing.Bitmap(stream);
        var handle = bitmap.GetHicon();
        var icon = System.Drawing.Icon.FromHandle(handle);
        _notifyIcon.Icon = icon;

        ReleaseIcon();
        _icon = icon;
        _iconHandle = handle;
    }

    // Icon.FromHandle no es dueño del HICON creado por GetHicon: hay que liberarlo a mano
    private void ReleaseIcon()
    {
        _icon?.Dispose();
        if (_iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
            _iconHandle = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
