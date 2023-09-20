using System.IO;
using System.Security.Permissions;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows;

namespace SY.WPF
{
    public class SYWPF
    {
        [SecurityPermission(SecurityAction.Demand, Flags = SecurityPermissionFlag.UnmanagedCode)]
        public static void DoEvents()
        {
            DispatcherFrame dispatcherFrame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new DispatcherOperationCallback(ExitFrame), dispatcherFrame);
            Dispatcher.PushFrame(dispatcherFrame);
        }

        public static object ExitFrame(object f)
        {
            ((DispatcherFrame)f).Continue = false;
            return null;
        }

        public static void SaveFrameworkElementToImage(FrameworkElement ui, string filename)
        {
            FileStream fileStream = new FileStream(filename, FileMode.Create);
            RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)ui.ActualWidth, (int)ui.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);
            renderTargetBitmap.Render(ui);
            BitmapEncoder bitmapEncoder = new PngBitmapEncoder();
            bitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
            bitmapEncoder.Save(fileStream);
            fileStream.Close();
        }
    }
}
