using System.IO;
using System.Windows;
using SonicZip.ViewModels;

namespace SonicZip;

public partial class MainWindow : Window
{
    private static readonly string[] AllowedExtensions = [".wav", ".mp3"];

    public MainWindow()
    {
        InitializeComponent();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = IsAcceptableDrop(e) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!IsAcceptableDrop(e)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        if (DataContext is not MainViewModel vm) return;

        var path = paths[0];
        if (vm.LoadFileCommand.CanExecute(path))
            vm.LoadFileCommand.Execute(path);
    }

    private static bool IsAcceptableDrop(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return false;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return false;
        var ext = Path.GetExtension(paths[0]).ToLowerInvariant();
        return AllowedExtensions.Contains(ext);
    }
}
