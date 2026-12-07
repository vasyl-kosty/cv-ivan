using Avalonia.Controls;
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
        if (DataContext is not MainViewModel vm) return;
        vm.PickFolderAsync = async () => await StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { Title = "Choose PDF output folder", AllowMultiple = false });
        vm.ReadClipboardAsync = () => ClipboardReader.ReadAsync(Clipboard);
    }
}