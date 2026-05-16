using System.IO;
using System.Windows.Media.Imaging;

namespace ClipboardHistory.Services;

public class ImageService
{
    private readonly string _imageFolder;

    public ImageService()
    {
        _imageFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipboardHistory",
            "Images");
        Directory.CreateDirectory(_imageFolder);
    }

    /// <summary>
    /// 保存图片到本地，返回唯一文件名
    /// </summary>
    public string SaveImage(BitmapSource bitmap)
    {
        var fileName = $"{Guid.NewGuid():N}.png";
        var filePath = Path.Combine(_imageFolder, fileName);

        using var stream = new FileStream(filePath, FileMode.Create);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);

        return fileName;
    }

    /// <summary>
    /// 加载图片缩略图，最大尺寸 200px
    /// </summary>
    public BitmapSource? LoadThumbnail(string fileName, int maxSize = 200)
    {
        var filePath = GetFullPath(fileName);
        if (!File.Exists(filePath))
            return null;

        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(filePath);
        image.DecodePixelWidth = maxSize;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();

        return image;
    }

    /// <summary>
    /// 加载原始图片
    /// </summary>
    public BitmapSource? LoadImage(string fileName)
    {
        var filePath = GetFullPath(fileName);
        if (!File.Exists(filePath))
            return null;

        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(filePath);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();

        return image;
    }

    /// <summary>
    /// 删除图片文件
    /// </summary>
    public void DeleteImage(string fileName)
    {
        var filePath = GetFullPath(fileName);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    /// <summary>
    /// 获取图片完整路径
    /// </summary>
    public string GetFullPath(string fileName)
    {
        return Path.Combine(_imageFolder, fileName);
    }
}
