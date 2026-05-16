using System.Windows;
using System.Windows.Media.Imaging;

namespace ClipboardHistory.Helpers;

public static class ClipboardHelper
{
    /// <summary>
    /// 获取剪贴板中的文字内容
    /// </summary>
    public static string? GetText()
    {
        if (Clipboard.ContainsText())
        {
            return Clipboard.GetText();
        }
        return null;
    }

    /// <summary>
    /// 获取剪贴板中的图片
    /// </summary>
    public static BitmapSource? GetImage()
    {
        if (Clipboard.ContainsImage())
        {
            return Clipboard.GetImage();
        }
        return null;
    }

    /// <summary>
    /// 将文字写入剪贴板
    /// </summary>
    public static void SetText(string text)
    {
        Clipboard.SetText(text);
    }

    /// <summary>
    /// 将图片写入剪贴板
    /// </summary>
    public static void SetImage(BitmapSource image)
    {
        Clipboard.SetImage(image);
    }

    /// <summary>
    /// 检查剪贴板中是否有文字内容
    /// </summary>
    public static bool HasText()
    {
        return Clipboard.ContainsText();
    }

    /// <summary>
    /// 检查剪贴板中是否有图片内容
    /// </summary>
    public static bool HasImage()
    {
        return Clipboard.ContainsImage();
    }
}
