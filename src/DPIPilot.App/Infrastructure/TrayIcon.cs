using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DPIPilot.Engine;

namespace DPIPilot.App.Infrastructure;

/// <summary>
/// Bildirim alanı simgesi. Simge, uygulama logosunun üzerine durum rengini (yeşil/gri/sarı/kırmızı) işler.
/// Tek tık ve çift tık ayrımı için tek tık, sistemin çift tık süresi kadar ertelenir.
/// </summary>
public sealed partial class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Dictionary<DpiState, Icon> _cache = [];
    private readonly System.Windows.Forms.Timer _clickTimer;
    private readonly Bitmap _logo;

    public event EventHandler? SingleClick;
    public event EventHandler? DoubleClick;
    public event EventHandler? BalloonClicked;

    public ContextMenuStrip Menu { get; } = new() { ShowImageMargin = false, RenderMode = ToolStripRenderMode.System };

    public TrayIcon()
    {
        var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!;
        using (var ico = new Icon(res.Stream, 32, 32)) _logo = ico.ToBitmap();

        _icon = new NotifyIcon { Visible = false, ContextMenuStrip = Menu, Text = Core.AppInfo.Name };
        _clickTimer = new System.Windows.Forms.Timer { Interval = SystemInformation.DoubleClickTime };
        _clickTimer.Tick += (_, _) => { _clickTimer.Stop(); SingleClick?.Invoke(this, EventArgs.Empty); };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) _clickTimer.Start(); };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            _clickTimer.Stop();
            DoubleClick?.Invoke(this, EventArgs.Empty);
        };
        _icon.BalloonTipClicked += (_, _) => BalloonClicked?.Invoke(this, EventArgs.Empty);
    }

    public void Show(DpiState state, string tooltip)
    {
        _icon.Icon = GetIcon(state);
        _icon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;   // NotifyIcon sınırı
        _icon.Visible = true;
    }

    public void Notify(string title, string text, ToolTipIcon kind = ToolTipIcon.None) =>
        _icon.ShowBalloonTip(3000, title, text, kind);

    private Icon GetIcon(DpiState s)
    {
        if (_cache.TryGetValue(s, out var i)) return i;
        var color = s switch
        {
            DpiState.On => Color.FromArgb(22, 163, 74),
            DpiState.Starting or DpiState.Stopping => Color.FromArgb(234, 179, 8),
            DpiState.Error => Color.FromArgb(220, 38, 38),
            _ => Color.FromArgb(120, 120, 120),
        };
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (s == DpiState.Off)
            {
                // Kapalıyken logo soluk: tepside bir bakışta ayırt edilsin.
                using var attrs = new System.Drawing.Imaging.ImageAttributes();
                attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(
                [
                    [0.33f, 0.33f, 0.33f, 0, 0], [0.33f, 0.33f, 0.33f, 0, 0], [0.33f, 0.33f, 0.33f, 0, 0], [0, 0, 0, 0.85f, 0], [0, 0, 0, 0, 1],
                ]));
                g.DrawImage(_logo, new Rectangle(0, 0, 32, 32), 0, 0, 32, 32, GraphicsUnit.Pixel, attrs);
            }
            else g.DrawImage(_logo, 0, 0, 32, 32);
            using var ring = new SolidBrush(Color.White);
            using var dot = new SolidBrush(color);
            g.FillEllipse(ring, 17, 17, 15, 15);
            g.FillEllipse(dot, 19, 19, 11, 11);
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        _cache[s] = icon;
        return icon;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _clickTimer.Dispose();
        Menu.Dispose();
        _logo.Dispose();
        foreach (var i in _cache.Values) i.Dispose();
    }
}
