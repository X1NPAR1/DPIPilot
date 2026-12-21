using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using DPIPilot.App.Infrastructure;
using DPIPilot.App.Services;
using DPIPilot.App.ViewModels;
using DPIPilot.Core;
using DPIPilot.Core.Updates;
using DPIPilot.Core.Settings;
using DPIPilot.Engine;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Application = System.Windows.Application;

namespace DPIPilot.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private AppServices? _services;
    private ShellViewModel? _shell;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private readonly GlobalHotkey _hotkey = new();
    private DispatcherTimer? _monitor;
    private int _monitorFailures;
    private bool _exiting;
    private bool _screenshotMode;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, x) => Log.Error("İşlenmeyen hata", x.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, x) => { Log.Error("Gözlenmeyen görev hatası", x.Exception); x.SetObserved(); };

        var shotIdx = Array.IndexOf(args, "--screenshot");
        if (shotIdx >= 0)
        {
            _screenshotMode = true;
            await Screenshotter.RunAsync(args.Length > shotIdx + 1 ? args[shotIdx + 1] : "screenshots");
            Shutdown();
            return;
        }

        _instance = SingleInstance.Acquire(() => Dispatcher.BeginInvoke(ShowWindow), waitForPrevious: args.Contains("--elevated-restart"));
        if (!_instance.IsFirst)
        {
            _instance.SignalFirst();
            Shutdown();
            return;
        }

        _services = new AppServices();
        await Task.Run(_services.InitializeSync);
        Loc.Instance.SetLanguage(_services.Settings.Language);

        _shell = new ShellViewModel(_services, new Dialogs(() => _window));
        _window = new MainWindow(_shell);
        ApplyTheme();
        _shell.Settings.AppearanceChanged += (_, _) => ApplyTheme();
        _shell.Settings.HotkeyChanged += (_, _) => RegisterHotkey();
        _shell.Settings.MonitorChanged += (_, _) => ConfigureMonitor();
        _shell.Settings.CheckUpdatesRequested += async (_, _) => await CheckUpdatesAsync(interactive: true);
        _window.Closing += OnWindowClosing;

        SetupTray();
        _hotkey.Attach(_window);
        _hotkey.Pressed += async (_, _) => await ToggleAsync();
        RegisterHotkey();

        _services.Controller.StateChanged += (_, x) => Dispatcher.BeginInvoke(() => OnStateChanged(x));
        _services.Controller.Restarted += (_, _) => Dispatcher.BeginInvoke(() => Notify(Loc.T("NotifyRestarted"), ToolTipIcon.Warning));

        var fromStartup = args.Contains("--startup");
        if (!(fromStartup && _services.Settings.StartMinimized)) ShowWindow();

        _shell.Home.RefreshConflicts();
        _ = DetectIspSafeAsync();
        ConfigureMonitor();

        if (_services.Settings.AutoEnableOnStart && Elevation.IsAdministrator && _services.StartupProblem is null)
            await _shell.Home.TurnOnAsync(null);

        AppUpdater.CleanupOld(Elevation.ExePath);
        if (_services.Settings.AutoUpdate) _ = CheckUpdatesAsync(interactive: false);
    }

    /// <summary>
    /// GitHub'daki en son sürümleri denetler: GoodbyeDPI sessizce güncellenir (DPI açıksa yeni sürümle yeniden başlar),
    /// DPI Pilot'un yeni sürümü için kullanıcıya sorulur. Hiçbir dosya SHA256 doğrulaması olmadan kurulmaz.
    /// </summary>
    private async Task CheckUpdatesAsync(bool interactive)
    {
        var s = _services!;
        var status = new List<string>();
        try
        {
            if (Elevation.IsAdministrator)
            {
                var v = await s.UpdateGoodbyeDpiAsync(CancellationToken.None);
                if (v is not null) { Notify(Loc.F("UpdateGdpiDone", v), ToolTipIcon.Info); status.Add(Loc.F("UpdateGdpiDone", v)); }
            }

            var rel = await new AppUpdater(s.Http, AppInfo.AppRepo).CheckAsync(CancellationToken.None);
            if (rel is not null)
            {
                ShowWindow();
                if (await _shell!.Dialogs.ConfirmAsync(Loc.T("UpdateAppTitle"), Loc.F("UpdateAppMsg", rel.Tag, AppInfo.Version), Loc.T("UpdateNow"), Loc.T("Later")))
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                    await new AppUpdater(http, AppInfo.AppRepo).InstallAsync(rel, Elevation.ExePath, CancellationToken.None);
                    await RestartAfterUpdateAsync();
                    return;
                }
            }
            if (status.Count == 0) status.Add(Loc.T("UpToDate"));
        }
        catch (Exception ex)
        {
            Log.Warn("Güncelleme denetimi başarısız", ex);
            status.Add(Loc.F("UpdateFailed", ex.Message));
            if (interactive) await _shell!.Dialogs.InfoAsync(Loc.T("AutoUpdate"), Loc.F("UpdateFailed", ex.Message));
        }
        _shell!.Settings.UpdateStatus = $"{DateTime.Now:HH:mm} · {string.Join(" ", status)}";
    }

    private async Task RestartAfterUpdateAsync()
    {
        _exiting = true;
        try { await _services!.DisableAsync(); } catch (Exception ex) { Log.Warn("Güncelleme öncesi kapatma", ex); }
        _monitor?.Stop();
        _hotkey.Dispose();
        _tray?.Dispose();
        _instance?.Dispose();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Elevation.ExePath, "--elevated-restart") { UseShellExecute = false });
        Shutdown();
    }

    private async Task DetectIspSafeAsync()
    {
        try { await _services!.DetectIspAsync(); }
        catch (Exception ex) { Log.Warn("ISS tespit edilemedi", ex); }
    }

    private void ApplyTheme()
    {
        var mode = _services!.Settings.Theme;
        var theme = mode switch
        {
            Core.Settings.ThemeMode.Light => ApplicationTheme.Light,
            Core.Settings.ThemeMode.Dark => ApplicationTheme.Dark,
            _ => ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark,
        };
        ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: true);
        if (_window is null) return;
        if (mode == Core.Settings.ThemeMode.System) SystemThemeWatcher.Watch(_window, WindowBackdropType.Mica, updateAccents: true);
        else SystemThemeWatcher.UnWatch(_window);
    }

    private void RegisterHotkey()
    {
        var s = _services!.Settings;
        if (s.HotkeyEnabled) _hotkey.Register(s.Hotkey); else _hotkey.Unregister();
    }

    private void SetupTray()
    {
        _tray = new TrayIcon();
        _tray.SingleClick += async (_, _) =>
        {
            if (_services!.Settings.TrayClickToggles) await ToggleAsync(); else ShowWindow();
        };
        _tray.DoubleClick += (_, _) => ShowWindow();
        _tray.BalloonClicked += (_, _) =>
        {
            ShowWindow();
            if (_shell!.Home.RescanSuggested) _shell.Page = ViewModels.Page.Finder;
        };
        _tray.Menu.Opening += (_, _) => BuildTrayMenu();
        UpdateTray();
    }

    private void BuildTrayMenu()
    {
        var m = _tray!.Menu;
        m.Items.Clear();
        var on = _services!.Controller.State == DpiState.On;
        m.Items.Add(new ToolStripMenuItem(Loc.T(on ? "TrayToggleOff" : "TrayToggleOn"), null, async (_, _) => await ToggleAsync()) { Font = new System.Drawing.Font(m.Font, System.Drawing.FontStyle.Bold) });
        var profiles = new ToolStripMenuItem(Loc.T("TrayProfiles"));
        foreach (var p in _services.Catalog.All.Where(p => p.Category != Core.Profiles.ProfileCategory.Builtin || p.LastTest?.Passed == true).Take(25))
        {
            var item = new ToolStripMenuItem(p.Name) { Checked = p.Id == _services.Settings.ActiveProfileId };
            var profile = p;
            item.Click += async (_, _) =>
            {
                _services.Settings.ActiveProfileId = profile.Id;
                _services.SaveSettings();
                _shell!.Profiles.Reload();
                _shell.Home.RefreshProfile();
                if (_services.Controller.State is DpiState.On or DpiState.Error) await _shell.Home.TurnOnAsync(profile);
            };
            profiles.DropDownItems.Add(item);
        }
        m.Items.Add(profiles);
        m.Items.Add(new ToolStripMenuItem(Loc.T("TestConnection"), null, async (_, _) =>
        {
            ShowWindow();
            _shell!.Page = ViewModels.Page.Home;
            await _shell.Home.TestConnectionCommand.ExecuteAsync(null);
        }));
        m.Items.Add(new ToolStripMenuItem(Loc.T("TrayShow"), null, (_, _) => ShowWindow()));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem(Loc.T("TrayExit"), null, async (_, _) => await ExitAsync()));
    }

    private async Task ToggleAsync()
    {
        if (_shell is null || _shell.Home.IsBusy) return;
        await _shell.Home.ToggleCommand.ExecuteAsync(null);
    }

    private void OnStateChanged(DpiStateChangedEventArgs e)
    {
        UpdateTray();
        switch (e.State)
        {
            case DpiState.On: Notify(Loc.F("NotifyOn", _services!.ActiveProfile.Name), ToolTipIcon.Info); _monitorFailures = 0; break;
            case DpiState.Off when !_exiting: Notify(Loc.T("NotifyOff"), ToolTipIcon.None); break;
            case DpiState.Error: Notify(e.Message ?? Loc.T("StateError"), ToolTipIcon.Error); break;
        }
    }

    private void UpdateTray()
    {
        var st = _services!.Controller.State;
        _tray?.Show(st, $"{AppInfo.Name} · {Loc.T("State" + st)}");
    }

    private void Notify(string text, ToolTipIcon icon)
    {
        if (_services!.Settings.Notifications) _tray?.Notify(AppInfo.Name, text, icon);
    }

    /// <summary>Bağlantı izleme: DPI açıkken aralıklarla hafif test; hedefler art arda 2 kez açılmazsa yeniden tarama önerilir.</summary>
    private void ConfigureMonitor()
    {
        _monitor?.Stop();
        var s = _services!.Settings;
        if (!s.MonitorEnabled) return;
        _monitor ??= new DispatcherTimer();
        _monitor.Interval = TimeSpan.FromMinutes(s.MonitorIntervalMinutes);
        _monitor.Tick -= OnMonitorTick;
        _monitor.Tick += OnMonitorTick;
        _monitor.Start();
    }

    private async void OnMonitorTick(object? sender, EventArgs e)
    {
        if (_services!.Controller.State != DpiState.On) return;
        try
        {
            var res = await _services.QuickTestAsync(CancellationToken.None);
            _shell!.Home.OnMonitorResult(res);
            var controlsOk = res.Where(r => _services.Settings.ControlTargets.Contains(r.Host)).All(r => r.Success);
            var targetsOk = res.Where(r => _services.Settings.TestTargets.Contains(r.Host)).All(r => r.Success);
            _monitorFailures = controlsOk && !targetsOk ? _monitorFailures + 1 : 0;   // kontroller de düştüyse sorun genel internet
            if (_monitorFailures == 2)
            {
                _shell.Home.RescanSuggested = true;
                Notify(Loc.T("RescanSuggest"), ToolTipIcon.Warning);
            }
        }
        catch (Exception ex) { Log.Warn("Bağlantı izleme testi başarısız", ex); }
    }

    private void ShowWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    private async void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exiting) return;
        e.Cancel = true;
        if (_services!.Settings.MinimizeToTray) { _window!.Hide(); return; }
        await ExitAsync();
    }

    private async Task ExitAsync()
    {
        if (_exiting) return;
        var stop = true;
        if (_services!.Controller.State == DpiState.On && _services.Settings.AskOnExit)
        {
            ShowWindow();
            stop = await _shell!.Dialogs.ConfirmAsync(Loc.T("ExitTitle"), Loc.T("ExitAsk"), Loc.T("ExitStop"), Loc.T("ExitKeep"));
        }
        _exiting = true;
        try
        {
            _monitor?.Stop();
            _hotkey.Dispose();
            if (stop)
            {
                await _services.DisableAsync();
                Log.Info("Çıkış: DPI kapatıldı. WinDivert: " + (ConflictDetector.WinDivertDriverState() ?? "yüklü değil"));
            }
            else Log.Info($"Çıkış: GoodbyeDPI açık bırakıldı (PID {_services.Controller.ProcessId}).");
        }
        catch (Exception ex) { Log.Error("Çıkışta hata", ex); }
        finally
        {
            _tray?.Dispose();
            _instance?.Dispose();
            _window?.Close();
            Shutdown();
        }
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Arayüz hatası", e.Exception);
        e.Handled = true;
        if (_screenshotMode)
        {
            // Otomasyonda diyalog açıp beklemek yerine hızlı başarısız ol.
            Console.Error.WriteLine(e.Exception);
            Shutdown(1);
            return;
        }
        _ = _shell?.Dialogs.InfoAsync(AppInfo.Name, e.Exception.Message);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}

/// <summary>WPF-UI MessageBox tabanlı diyaloglar.</summary>
public sealed class Dialogs(Func<Window?> owner) : IDialogs
{
    public async Task<bool> ConfirmAsync(string title, string message, string yes, string no)
    {
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = title, Content = new System.Windows.Controls.TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 },
            PrimaryButtonText = yes, CloseButtonText = no, Owner = owner(),
        };
        return await box.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }

    public async Task InfoAsync(string title, string message)
    {
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = title, Content = new System.Windows.Controls.TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 },
            CloseButtonText = "OK", Owner = owner(),
        };
        await box.ShowDialogAsync();
    }

    public string? PickOpenFile(string filter)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = filter };
        return d.ShowDialog(owner()) == true ? d.FileName : null;
    }

    public string? PickSaveFile(string filter, string defaultName)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = defaultName };
        return d.ShowDialog(owner()) == true ? d.FileName : null;
    }
}
