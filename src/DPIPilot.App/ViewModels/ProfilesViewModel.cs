using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DPIPilot.App.Infrastructure;
using DPIPilot.Core.Profiles;
using DPIPilot.Engine;

namespace DPIPilot.App.ViewModels;

public sealed partial class ProfileRow(Profile p, bool active) : ObservableObject
{
    public Profile Profile { get; } = p;
    public string Name => Profile.Name;
    public string Description => Profile.Description;
    public string Cmd => Profile.CommandLine;
    public bool IsActive { get; } = active;
    public bool IsEditable => Profile.IsEditable;
    public int Order => Profile.Category switch { ProfileCategory.Turkey => 0, ProfileCategory.Found => 1, ProfileCategory.User => 2, _ => 3 };
    public string Group => Loc.T("Cat" + Profile.Category);
    public bool? LastPassed => Profile.LastTest?.Passed;
    public string LastTest => Profile.LastTest is { } t
        ? $"{(t.Passed ? "✓" : "✗")} {t.At:dd.MM.yyyy HH:mm}{(t.AvgLatencyMs is { } ms ? $" · {ms} ms" : "")}{(t.Isp is null ? "" : $" · {t.Isp}")}"
        : Loc.T("NeverTested");
    [ObservableProperty] private bool _isTesting;
}

public sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly ShellViewModel _shell;

    public ObservableCollection<ProfileRow> Rows { get; } = [];
    public ICollectionView View { get; }

    [ObservableProperty] private EditorViewModel? _editor;
    [ObservableProperty] private bool _useBlacklist;
    [ObservableProperty] private string _blacklistText;

    public ProfilesViewModel(ShellViewModel shell)
    {
        _shell = shell;
        View = CollectionViewSource.GetDefaultView(Rows);
        View.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ProfileRow.Group)));
        View.SortDescriptions.Add(new SortDescription(nameof(ProfileRow.Order), ListSortDirection.Ascending));
        var s = shell.Services.Settings;
        _useBlacklist = s.UseBlacklist;
        _blacklistText = string.Join(Environment.NewLine, s.BlacklistDomains);
        shell.Services.Catalog.Changed += (_, _) => ShellViewModel.Ui(Reload);
        Loc.Instance.LanguageChanged += (_, _) => Reload();
        Reload();
    }

    public void Reload()
    {
        var active = _shell.Services.Settings.ActiveProfileId;
        Rows.Clear();
        foreach (var p in _shell.Services.Catalog.All) Rows.Add(new ProfileRow(p, p.Id == active));
    }

    partial void OnUseBlacklistChanged(bool value) { _shell.Services.Settings.UseBlacklist = value; _shell.Services.SaveSettings(); }

    [RelayCommand]
    private void SaveBlacklist()
    {
        _shell.Services.Settings.BlacklistDomains = [.. BlacklistText.Split(['\r', '\n', ' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToLowerInvariant()).Distinct()];
        _shell.Services.SaveSettings();
        BlacklistText = string.Join(Environment.NewLine, _shell.Services.Settings.BlacklistDomains);
    }

    [RelayCommand]
    private async Task Use(ProfileRow row)
    {
        _shell.Services.Settings.ActiveProfileId = row.Profile.Id;
        _shell.Services.SaveSettings();
        Reload();
        _shell.Home.RefreshProfile();
        if (_shell.Services.Controller.State is DpiState.On or DpiState.Error)
            await _shell.Home.TurnOnAsync(row.Profile);   // açıkken profil değiştirmek yeni profille yeniden başlatır
    }

    [RelayCommand]
    private async Task Test(ProfileRow row)
    {
        if (!Elevation.IsAdministrator) { await _shell.Dialogs.InfoAsync(Loc.T("NotAdminTitle"), Loc.T("NotAdminMsg")); return; }
        if (!await _shell.Home.EnsureNoConflictsAsync()) return;
        row.IsTesting = true;
        try
        {
            await _shell.Guard(async () =>
            {
                var r = await _shell.Services.TestProfileAsync(row.Profile, CancellationToken.None);
                await _shell.Dialogs.InfoAsync(row.Name, (r.Passed ? "✓ " : "✗ ") + r.Summary);
            }, row.Name);
        }
        finally { row.IsTesting = false; }
    }

    [RelayCommand] private void New() => Editor = new EditorViewModel(_shell, null);
    [RelayCommand] private void Edit(ProfileRow row) => Editor = new EditorViewModel(_shell, row.Profile);
    [RelayCommand] private void Duplicate(ProfileRow row) => Editor = new EditorViewModel(_shell, row.Profile, asCopy: true);

    [RelayCommand]
    private async Task Delete(ProfileRow row)
    {
        if (!await _shell.Dialogs.ConfirmAsync(Loc.T("Delete"), row.Name, Loc.T("Delete"), Loc.T("Cancel"))) return;
        _shell.Services.Catalog.Delete(row.Profile.Id);
    }

    [RelayCommand]
    private async Task Import()
    {
        var path = _shell.Dialogs.PickOpenFile("JSON|*.json");
        if (path is null) return;
        await _shell.Guard(() => { _shell.Services.Catalog.ImportUserProfiles(path); return Task.CompletedTask; }, Loc.T("Import"));
    }

    [RelayCommand]
    private async Task Export()
    {
        var path = _shell.Dialogs.PickSaveFile("JSON|*.json", "dpipilot-profiller.json");
        if (path is null) return;
        await _shell.Guard(() => { _shell.Services.Catalog.ExportUserProfiles(path); return Task.CompletedTask; }, Loc.T("Export"));
    }

    public void CloseEditor() => Editor = null;
}
