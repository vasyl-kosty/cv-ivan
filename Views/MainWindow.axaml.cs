using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using StyledTextToPdf.Services;
using StyledTextToPdf.ViewModels;

namespace StyledTextToPdf.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += OnOpened;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        vm.PickFolderAsync = async () =>
        {
            var result = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Choose PDF output folder",
                AllowMultiple = false
            });
            return result;
        };

        vm.ReadClipboardAsync = () => ClipboardReader.ReadAsync(Clipboard);
    }

    private void OnOpenPdfClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.OpenSavedPdf();
        }
    }

    private void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.OpenSavedFolder();
        }
    }
}
