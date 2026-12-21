using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using DPIPilot.Core;

namespace DPIPilot.App.Infrastructure;

public static class Elevation
{
    public static bool IsAdministrator { get; internal set; } =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public static string ExePath => Environment.ProcessPath ?? AppContext.BaseDirectory;

    /// <summary>Kendini yönetici olarak yeniden başlatır. Kullanıcı UAC'yi reddederse false.</summary>
    public static bool RestartElevated()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ExePath) { UseShellExecute = true, Verb = "runas", Arguments = "--elevated-restart" });
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}

/// <summary>Tek örnek: adlandırılmış mutex + "göster" olayı. İkinci kopya ilkini öne getirip kapanır.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\DPIPilot.SingleInstance";
    private const string EventName = @"Local\DPIPilot.Show";
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private readonly RegisteredWaitHandle? _wait;

    public bool IsFirst { get; }

    public SingleInstance(Action onShowRequested)
    {
        _mutex = new Mutex(true, MutexName, out var created);
        IsFirst = created;
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        if (IsFirst)
            _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Yönetici yeniden başlatmasında eski örneğin mutex'i bırakmasını kısa süre bekler.</summary>
    public static SingleInstance Acquire(Action onShow, bool waitForPrevious)
    {
        var si = new SingleInstance(onShow);
        if (si.IsFirst || !waitForPrevious) return si;
        si.Dispose();
        for (var i = 0; i < 20; i++)
        {
            Thread.Sleep(250);
            si = new SingleInstance(onShow);
            if (si.IsFirst) return si;
            si.Dispose();
        }
        return new SingleInstance(onShow);
    }

    public void SignalFirst() => _show.Set();

    public void Dispose()
    {
        _wait?.Unregister(null);
        if (IsFirst) { try { _mutex.ReleaseMutex(); } catch (ApplicationException) { } }
        _mutex.Dispose();
        _show.Dispose();
    }
}

/// <summary>RegisterHotKey tabanlı global kısayol ("Ctrl+Alt+D" biçimi).</summary>
public sealed partial class GlobalHotkey : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const int Id = 0xD1;
    private HwndSource? _source;
    private bool _registered;
    public event EventHandler? Pressed;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hWnd, int id);

    public void Attach(Window w)
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(w).EnsureHandle());
        _source.AddHook(Hook);
    }

    /// <summary>Kaydeder; başka uygulama kullanıyorsa veya biçim geçersizse false.</summary>
    public bool Register(string? gesture)
    {
        Unregister();
        if (_source is null || !TryParse(gesture, out var mods, out var vk)) return false;
        _registered = RegisterHotKey(_source.Handle, Id, mods | 0x4000 /* MOD_NOREPEAT */, vk);
        if (!_registered) Log.Warn($"Kısayol kaydedilemedi (başka uygulama kullanıyor olabilir): {gesture}");
        return _registered;
    }

    public void Unregister()
    {
        if (_registered && _source is not null) UnregisterHotKey(_source.Handle, Id);
        _registered = false;
    }

    public static bool TryParse(string? gesture, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        if (string.IsNullOrWhiteSpace(gesture)) return false;
        var parts = gesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in parts[..^1])
        {
            switch (p.ToUpperInvariant())
            {
                case "CTRL" or "CONTROL": mods |= 0x2; break;
                case "ALT": mods |= 0x1; break;
                case "SHIFT": mods |= 0x4; break;
                case "WIN": mods |= 0x8; break;
                default: return false;
            }
        }
        if (mods == 0) return false;   // değiştiricisiz kısayol yazmayı engeller
        if (!Enum.TryParse<Key>(parts[^1], true, out var key)) return false;
        vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        return vk != 0;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == Id)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(Hook);
    }
}
