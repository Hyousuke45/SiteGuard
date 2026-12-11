using System.Diagnostics;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SiteGuard.Desktop.ViewModels;

namespace SiteGuard.Desktop.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
    }

    private void OnOpenExternalVideoClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DashboardViewModel vm || vm.SelectedAlert == null)
            return;

        var path = vm.SelectedAlert.SnapshotVideoPath;
        if (vm.HasRealVideoStream && DashboardViewModel.HasPlayableVideo(path))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.GetFullPath(path),
                UseShellExecute = true
            });
        }
    }

    private void OnAlertRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm && vm.SelectedAlert != null)
            vm.OpenAlertModal(vm.SelectedAlert);
    }
}
