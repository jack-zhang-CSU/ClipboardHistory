using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClipboardHistory.Helpers;
using ClipboardHistory.Models;
using ClipboardHistory.Services;

namespace ClipboardHistory.Services;

public class ClipboardMonitor : IDisposable
{
    private readonly DatabaseService _db;
    private readonly ImageService _imageService;
    private readonly DispatcherTimer _timer;
    private string? _lastTextHash;
    private string? _lastImageHash;
    private bool _isRunning;

    public event EventHandler<ClipboardItem>? NewItemDetected;

    public ClipboardMonitor(DatabaseService db, ImageService imageService)
    {
        _db = db;
        _imageService = imageService;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _timer.Tick += OnTimerTick;
    }

    public void Start()
    {
        if (_isRunning) return;
        _isRunning = true;

        // 初始化时先记录当前剪贴板内容，避免监听到启动前的旧内容
        CaptureCurrentState();
        _timer.Start();
    }

    public void Stop()
    {
        _isRunning = false;
        _timer.Stop();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        try
        {
            // 先检查文字
            if (ClipboardHelper.HasText())
            {
                var text = ClipboardHelper.GetText();
                if (string.IsNullOrEmpty(text)) return;

                var currentHash = ComputeHash(text);
                if (currentHash == _lastTextHash) return;

                _lastTextHash = currentHash;

                var item = new ClipboardItem
                {
                    ContentType = ContentType.Text,
                    TextContent = text,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                // 去重：检查数据库中是否已有相同内容
                var existing = _db.FindExisting(item);
                if (existing != null)
                {
                    // 已有相同内容，更新时间戳
                    _db.TouchExistingItem(item);
                    existing.UpdatedAt = DateTime.UtcNow;
                    NewItemDetected?.Invoke(this, existing);
                }
                else
                {
                    // 新内容入库
                    item.Id = _db.InsertItem(item);
                    _lastTextHash = currentHash;
                    NewItemDetected?.Invoke(this, item);
                }
                return;
            }

            // 再检查图片
            if (ClipboardHelper.HasImage())
            {
                var image = ClipboardHelper.GetImage();
                if (image == null) return;

                // 用图片的像素内容计算哈希
                var currentHash = ComputeImageHash(image);
                if (currentHash == _lastImageHash) return;

                _lastImageHash = currentHash;

                // 保存图片文件
                var fileName = _imageService.SaveImage(image);

                var item = new ClipboardItem
                {
                    ContentType = ContentType.Image,
                    ImageFileName = fileName,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                var existing = _db.FindExisting(item);
                if (existing != null)
                {
                    _db.TouchExistingItem(item);
                    // 新图片已保存，删除旧图片文件
                    _imageService.DeleteImage(fileName);
                    existing.UpdatedAt = DateTime.UtcNow;
                    NewItemDetected?.Invoke(this, existing);
                }
                else
                {
                    item.Id = _db.InsertItem(item);
                    NewItemDetected?.Invoke(this, item);
                }
                return;
            }

            // 剪贴板为空或包含不支持的类型，不做处理
        }
        catch
        {
            // 剪贴板访问可能因其他进程占用而失败，静默重试
        }
    }

    /// <summary>
    /// 初始化时记录当前剪贴板状态，避免重复记录
    /// </summary>
    private void CaptureCurrentState()
    {
        try
        {
            if (ClipboardHelper.HasText())
            {
                var text = ClipboardHelper.GetText();
                if (!string.IsNullOrEmpty(text))
                {
                    _lastTextHash = ComputeHash(text);
                }
            }
            else if (ClipboardHelper.HasImage())
            {
                var image = ClipboardHelper.GetImage();
                if (image != null)
                {
                    _lastImageHash = ComputeImageHash(image);
                }
            }
        }
        catch
        {
            // 静默处理
        }
    }

    private static string ComputeHash(string input)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ComputeImageHash(BitmapSource image)
    {
        // 使用图片的像素数据计算哈希
        var stride = image.PixelWidth * (image.Format.BitsPerPixel / 8);
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);

        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(pixels);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        Stop();
        _timer.Tick -= OnTimerTick;
    }
}
