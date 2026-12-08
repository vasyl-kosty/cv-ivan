using Avalonia;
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
        FitToWorkArea();
    }

    private void FitToWorkArea()
    {
        var screen = Screens?.ScreenFromWindow(this) ?? Screens?.Primary;
        if (screen is null || screen.Scaling <= 0)
        {
            return;
        }

        var scale = screen.Scaling;
        var work = screen.WorkingArea;
        var maxWidth = work.Width / scale - 48;
        var maxHeight = work.Height / scale - 48;
        if (maxWidth < 640 || maxHeight < 480)
        {
            return;
        }

        var width = Math.Min(Width, maxWidth);
        var height = Math.Min(Height, maxHeight);
        Width = width;
        Height = height;

        var x = work.X + (int)((work.Width - width * scale) / 2);
        var y = work.Y + (int)((work.Height - height * scale) / 2);
        Position = new PixelPoint(Math.Max(work.X, x), Math.Max(work.Y, y));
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
