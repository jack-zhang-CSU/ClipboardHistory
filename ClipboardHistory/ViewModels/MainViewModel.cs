using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using ClipboardHistory.Helpers;
using ClipboardHistory.Models;
using ClipboardHistory.Services;

namespace ClipboardHistory.ViewModels;

public class RetentionOption
{
    public string Label { get; set; } = "";
    public int Days { get; set; }
}

public class MainViewModel : INotifyPropertyChanged
{
    private readonly DatabaseService _db;
    private readonly ImageService _imageService;
    private readonly ClipboardMonitor _monitor;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _cleanupTimer;

    private string _searchText = string.Empty;
    private int _retentionDays = 3;
    private string _statusText = string.Empty;
    private bool _isInitialized;

    public List<RetentionOption> RetentionOptions { get; } = new()
    {
        new() { Label = "1 天", Days = 1 },
        new() { Label = "3 天", Days = 3 },
        new() { Label = "5 天", Days = 5 },
    };

    public ObservableCollection<ClipboardItemViewModel> Items { get; } = new();
    public ICommand CopyItemCommand { get; }
    public ICommand TogglePinCommand { get; }
    public ICommand DeleteItemCommand { get; }
    public ICommand ChangeRetentionCommand { get; }

    public MainViewModel()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _db = new DatabaseService();
        _imageService = new ImageService();
        _monitor = new ClipboardMonitor(_db, _imageService);

        CopyItemCommand = new RelayCommand(OnCopyItem);
        TogglePinCommand = new RelayCommand(OnTogglePin);
        DeleteItemCommand = new RelayCommand(OnDeleteItem);
        ChangeRetentionCommand = new RelayCommand(OnChangeRetention);

        _monitor.NewItemDetected += OnNewItemDetected;

        // 每小时自动清理过期记录
        _cleanupTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromHours(1)
        };
        _cleanupTimer.Tick += (_, _) => CleanExpired();
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                RefreshItems();
            }
        }
    }

    public int RetentionDays
    {
        get => _retentionDays;
        set
        {
            if (_retentionDays != value)
            {
                _retentionDays = value;
                OnPropertyChanged();
                SaveRetentionSetting();
                CleanExpired();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; OnPropertyChanged(); }
    }

    public void Initialize()
    {
        if (_isInitialized) return;
        _isInitialized = true;

        LoadRetentionSetting();
        CleanExpired();
        RefreshItems();
        _monitor.Start();
        _cleanupTimer.Start();

        UpdateStatus();
    }

    public void Shutdown()
    {
        _cleanupTimer.Stop();
        _monitor.Dispose();
    }

    public void RefreshItems()
    {
        try
        {
            var items = _db.GetHistory(_searchText);
            Items.Clear();

            foreach (var item in items)
            {
                Items.Add(new ClipboardItemViewModel(item, _imageService));
            }

            if (Items.Count == 0)
            {
                StatusText = string.IsNullOrWhiteSpace(_searchText)
                    ? "暂无历史记录"
                    : "未找到匹配的记录";
            }
            else
            {
                StatusText = $"共 {Items.Count} 条记录";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"加载失败: {ex.Message}";
        }
    }

    private void OnNewItemDetected(object? sender, ClipboardItem item)
    {
        _dispatcher.Invoke(() =>
        {
            // 如果当前搜索为空，直接插入到列表头部
            if (string.IsNullOrWhiteSpace(_searchText))
            {
                // 检查是否已存在（去重更新时间戳的情况）
                var existing = Items.FirstOrDefault(i => i.Id == item.Id);
                if (existing != null)
                {
                    existing.UpdateFrom(item);
                    // 移到最前面
                    Items.Move(Items.IndexOf(existing), 0);
                }
                else
                {
                    Items.Insert(0, new ClipboardItemViewModel(item, _imageService));
                }
                UpdateStatus();
            }
            else
            {
                // 有搜索词时刷新以正确过滤
                RefreshItems();
            }
        });
    }

    private void OnCopyItem(object? parameter)
    {
        if (parameter is not ClipboardItemViewModel vm) return;

        try
        {
            if (vm.ContentType == ContentType.Text && vm.TextContent != null)
            {
                ClipboardHelper.SetText(vm.TextContent);
            }
            else if (vm.ContentType == ContentType.Image && vm.ImageFileName != null)
            {
                var image = _imageService.LoadImage(vm.ImageFileName);
                if (image != null)
                {
                    ClipboardHelper.SetImage(image);
                }
            }

            vm.FlashOnCopy();
        }
        catch { }
    }

    private void OnTogglePin(object? parameter)
    {
        if (parameter is not ClipboardItemViewModel vm) return;

        var newPinned = !vm.IsPinned;
        _db.SetPinned(vm.Id, newPinned);
        vm.IsPinned = newPinned;

        RefreshItems();
    }

    private void OnDeleteItem(object? parameter)
    {
        if (parameter is not ClipboardItemViewModel vm) return;

        _db.SoftDeleteItem(vm.Id);

        // 如果是图片，删除图片文件
        if (vm.ContentType == ContentType.Image && vm.ImageFileName != null)
        {
            _imageService.DeleteImage(vm.ImageFileName);
        }

        Items.Remove(vm);
        UpdateStatus();
    }

    private void OnChangeRetention(object? parameter)
    {
        var result = MessageBox.Show(
            "切换存储期限将立即清理超出期限的旧记录，确定吗？",
            "确认更改",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            CleanExpired();
            RefreshItems();
        }
    }

    private void CleanExpired()
    {
        var deleted = _db.CleanExpired(_retentionDays);
        if (deleted > 0)
        {
            StatusText = $"已清理 {deleted} 条过期记录";
        }
    }

    private void UpdateStatus()
    {
        StatusText = Items.Count == 0
            ? "暂无历史记录"
            : $"共 {Items.Count} 条记录";
    }

    private void LoadRetentionSetting()
    {
        try
        {
            var path = GetSettingsPath();
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path);
                if (int.TryParse(text, out var days) && days > 0)
                {
                    _retentionDays = days;
                }
            }
        }
        catch { }
    }

    private void SaveRetentionSetting()
    {
        try
        {
            var path = GetSettingsPath();
            var dir = Path.GetDirectoryName(path);
            if (dir != null) Directory.CreateDirectory(dir);
            File.WriteAllText(path, _retentionDays.ToString());
        }
        catch { }
    }

    private static string GetSettingsPath()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipboardHistory");
        return Path.Combine(folder, "settings.txt");
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public class ClipboardItemViewModel : INotifyPropertyChanged
{
    private bool _isFlashing;

    public int Id { get; }
    public ContentType ContentType { get; }
    public string? TextContent { get; }
    public string? ImageFileName { get; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public bool IsPinned { get; set; }

    public string TimeDisplay => UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    public bool IsText => ContentType == ContentType.Text;
    public bool IsImage => ContentType == ContentType.Image;
    public string PinButtonText => IsPinned ? "取消置顶" : "置顶";
    public string PinIcon => IsPinned ? "📌" : "";

    public string TextPreview
    {
        get
        {
            if (string.IsNullOrEmpty(TextContent)) return "";
            return TextContent.Length > 200 ? TextContent[..200] + "..." : TextContent;
        }
    }

    public bool IsFlashing
    {
        get => _isFlashing;
        set { _isFlashing = value; OnPropertyChanged(); }
    }

    private readonly ImageService _imageService;
    private System.Windows.Media.Imaging.BitmapSource? _thumbnail;

    public System.Windows.Media.Imaging.BitmapSource? Thumbnail
    {
        get
        {
            if (_thumbnail == null && ContentType == ContentType.Image && ImageFileName != null)
            {
                _thumbnail = _imageService.LoadThumbnail(ImageFileName);
            }
            return _thumbnail;
        }
    }

    public ClipboardItemViewModel(ClipboardItem item, ImageService imageService)
    {
        _imageService = imageService;
        Id = item.Id;
        ContentType = item.ContentType;
        TextContent = item.TextContent;
        ImageFileName = item.ImageFileName;
        CreatedAt = item.CreatedAt;
        UpdatedAt = item.UpdatedAt;
        IsPinned = item.IsPinned;
    }

    public void UpdateFrom(ClipboardItem item)
    {
        UpdatedAt = item.UpdatedAt;
        IsPinned = item.IsPinned;
        OnPropertyChanged(nameof(TimeDisplay));
        OnPropertyChanged(nameof(IsPinned));
        OnPropertyChanged(nameof(PinButtonText));
        OnPropertyChanged(nameof(PinIcon));
    }

    public void FlashOnCopy()
    {
        IsFlashing = true;
        Task.Delay(300).ContinueWith(_ =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                IsFlashing = false;
            });
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
