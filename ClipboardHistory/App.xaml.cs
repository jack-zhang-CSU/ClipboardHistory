using System.Windows;

namespace ClipboardHistory;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // 全局未处理异常捕获
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var ex = args.ExceptionObject as Exception;
            MessageBox.Show(
                $"程序遇到意外错误:\n{ex?.Message}\n\n{ex?.StackTrace}",
                "历史粘贴板 - 错误",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        };

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(
                $"界面线程异常:\n{args.Exception.Message}",
                "历史粘贴板 - 错误",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        base.OnStartup(e);
    }
}
