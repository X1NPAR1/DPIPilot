using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.App.Services;

namespace DPIPilot.App.ViewModels;

public enum Page { Home, Finder, Profiles, Settings, About }

public interface IDialogs
{
    Task<bool> ConfirmAsync(string title, string message, string yes, string no);
    Task InfoAsync(string title, string message);
    string? PickOpenFile(string filter);
    string? PickSaveFile(string filter, string defaultName);
}

public sealed partial class ShellViewModel : ObservableObject
{
    public AppServices Services { get; }
    public IDialogs Dialogs { get; }
    public HomeViewModel Home { get; }
    public FinderViewModel Finder { get; }
    public ProfilesViewModel Profiles { get; }
    public SettingsViewModel Settings { get; }
    public AboutViewModel About { get; } = new();

    [ObservableProperty] private Page _page = Page.Home;

    public object CurrentViewModel => Page switch
    {
        Page.Finder => Finder,
        Page.Profiles => Profiles,
        Page.Settings => Settings,
        Page.About => About,
        _ => Home,
    };

    public ShellViewModel(AppServices services, IDialogs dialogs)
    {
        Services = services;
        Dialogs = dialogs;
        Home = new HomeViewModel(this);
        Finder = new FinderViewModel(this);
        Profiles = new ProfilesViewModel(this);
        Settings = new SettingsViewModel(this);
    }

    partial void OnPageChanged(Page value) => OnPropertyChanged(nameof(CurrentViewModel));

    [RelayCommand] private void Navigate(Page p) => Page = p;

    public static void Ui(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d is null || d.CheckAccess()) a();
        else d.BeginInvoke(a);
    }

    /// <summary>Kullanıcı eylemindeki beklenmedik hataları tek yerde loglayıp gösterir.</summary>
    public async Task Guard(Func<Task> action, string title)
    {
        try { await action(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Core.Log.Error(title, ex);
            await Dialogs.InfoAsync(title, ex.Message);
        }
    }
}
