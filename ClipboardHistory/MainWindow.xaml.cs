using System.Windows;
using System.Windows.Controls;
using ClipboardHistory.ViewModels;
using ClipboardHistory.Models;

namespace ClipboardHistory;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Initialize();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.Shutdown();
    }
}

/// <summary>
/// 根据 ContentType 选择文字或图片模板
/// </summary>
public class ContentTemplateSelector : DataTemplateSelector
{
    public DataTemplate? TextTemplate { get; set; }
    public DataTemplate? ImageTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        if (item is ClipboardItemViewModel vm)
        {
            return vm.ContentType == ContentType.Image ? ImageTemplate : TextTemplate;
        }
        return base.SelectTemplate(item, container);
    }
}
