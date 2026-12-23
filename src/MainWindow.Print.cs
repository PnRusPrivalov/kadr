using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Kadr
{
    public sealed partial class MainWindow
    {
        // ── Печать ───────────────────────────────────────────────────────────

        private void PrintCurrentImage()
        {
            if (_selected == null)
            {
                ShowToast("Нечего печатать: файл не выбран", true);
                return;
            }
            BitmapSource source = _imageView != null ? _imageView.Source as BitmapSource : null;
            if (source == null && _loaded != null)
            {
                source = _loaded.Frame;
            }
            if (source == null)
            {
                ShowToast("Нечего печатать: изображение не открыто", true);
                return;
            }

            double rotation = NormalizePrintRotation(_rotation);
            bool wasTopmost = Topmost;
            PrintDialogWindow dialog = null;
            bool? accepted = false;
            try
            {
                // В полноэкранном режиме окно поверх всех — временно снимаем это, чтобы диалог был виден.
                if (_isFullscreen) Topmost = false;
                dialog = new PrintDialogWindow(this, source, rotation, _selected.Path);
                accepted = dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowToast("Не удалось открыть окно печати", true);
                return;
            }
            finally
            {
                if (_isFullscreen) Topmost = wasTopmost;
            }
            FocusViewer();
            if (accepted != true || dialog == null || dialog.Job == null) return;

            try
            {
                dialog.Job.Execute();
                ShowToast("Изображение отправлено на печать");
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowToast("Не удалось напечатать изображение", true);
            }
        }

        private static double NormalizePrintRotation(double angle)
        {
            double result = angle % 360.0;
            if (result < 0) result += 360.0;
            int quarter = (int)Math.Round(result / 90.0) % 4;
            if (quarter < 0) quarter += 4;
            return quarter * 90.0;
        }
    }
}
