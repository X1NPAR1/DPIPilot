using System.Windows;
using System.Windows.Controls;
using DPIPilot.App.Infrastructure;
using DPIPilot.App.ViewModels;

namespace DPIPilot.App.Views;

public partial class ProfilesView : UserControl
{
    public ProfilesView() => InitializeComponent();

    /// <summary>"…" menüsü: hazır profiller kopyalanabilir, kendi profilleri düzenlenip silinebilir.</summary>
    private void OnMore(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ProfileRow row } btn || DataContext is not ProfilesViewModel vm) return;
        var menu = new ContextMenu { PlacementTarget = btn };
        if (row.IsEditable) menu.Items.Add(Item(Loc.T("Edit"), () => vm.EditCommand.Execute(row)));
        menu.Items.Add(Item(Loc.T("Duplicate"), () => vm.DuplicateCommand.Execute(row)));
        if (row.IsEditable) menu.Items.Add(Item(Loc.T("Delete"), () => vm.DeleteCommand.Execute(row)));
        menu.IsOpen = true;
    }

    private static MenuItem Item(string header, Action a)
    {
        var mi = new MenuItem { Header = header };
        mi.Click += (_, _) => a();
        return mi;
    }
}
