using DPIPilot.App.ViewModels;
using Wpf.Ui.Controls;

namespace DPIPilot.App;

public partial class MainWindow : FluentWindow
{
    public MainWindow(ShellViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        // Sayfa değişince içerik başa kaydırılır.
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.CurrentViewModel)) Scroller.ScrollToTop();
        };
    }
}
