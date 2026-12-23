using System;
using System.Collections.Generic;
using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps;

namespace Kadr
{
    public enum PrintLayoutMode { Single, Poster, Multiple, Booklet }
    public enum PrintScaleMode { Fit, ShrinkLarge, Actual, Custom }
    public enum PrintOrientationMode { Auto, Portrait, Landscape }
    public enum PrintPageSelection { All, Current, Range }

    public sealed class PaperSizeOption
    {
        public string Name { get; private set; }
        public double WidthMm { get; private set; }
        public double HeightMm { get; private set; }
        public PageMediaSizeName MediaName { get; private set; }

        public PaperSizeOption(string name, double widthMm, double heightMm, PageMediaSizeName mediaName)
        {
            Name = name;
            WidthMm = widthMm;
            HeightMm = heightMm;
            MediaName = mediaName;
        }

        public override string ToString() { return Name; }
    }

    public sealed class PrintOptions
    {
        public string PrinterName;
        public int Copies = 1;
        public bool Grayscale;
        public bool InkSaving;
        public PrintLayoutMode Layout = PrintLayoutMode.Single;
        public int PosterCols = 2;
        public int PosterRows = 2;
        public int GridCols = 2;
        public int GridRows = 2;
        public PrintScaleMode ScaleMode = PrintScaleMode.Fit;
        public int CustomScalePercent = 100;
        public PrintOrientationMode Orientation = PrintOrientationMode.Auto;
        public bool Duplex;
        public bool DuplexShortEdge;
        public PaperSizeOption Paper;
        public PrintPageSelection PageSelection = PrintPageSelection.All;
        public string PageRange = "";
        public int PreviewPageIndex;
    }

    /// <summary>Рассчитанная раскладка печати: размеры листа в DIP (1/96 дюйма) и положение изображения.</summary>
    public sealed class PrintLayoutResult
    {
        public PrintLayoutMode Layout;
        public bool Landscape;
        public double PaperWidth;
        public double PaperHeight;
        public double PageWidthMm;
        public double PageHeightMm;
        public Rect Imageable;
        public Rect ClipArea;
        public Rect Content;
        public Rect MultipleArea;
        public double Gap;
        public double Scale;
        public double RealWidth;
        public double RealHeight;
        public int PageCount;
        public int Cols;
        public int Rows;
    }

    public static class PrintEngine
    {
        public const double DipPerMm = 96.0 / 25.4;

        public static readonly PaperSizeOption[] StandardPapers = new PaperSizeOption[]
        {
            new PaperSizeOption("A4 (210 × 297 мм)", 210.0, 297.0, PageMediaSizeName.ISOA4),
            new PaperSizeOption("A5 (148 × 210 мм)", 148.0, 210.0, PageMediaSizeName.ISOA5),
            new PaperSizeOption("A3 (297 × 420 мм)", 297.0, 420.0, PageMediaSizeName.ISOA3),
            new PaperSizeOption("A6 (105 × 148 мм)", 105.0, 148.0, PageMediaSizeName.ISOA6),
            new PaperSizeOption("Letter (216 × 279 мм)", 215.9, 279.4, PageMediaSizeName.NorthAmericaLetter),
            new PaperSizeOption("Legal (216 × 356 мм)", 215.9, 355.6, PageMediaSizeName.NorthAmericaLegal),
            new PaperSizeOption("10 × 15 см", 101.6, 152.4, PageMediaSizeName.NorthAmerica4x6),
            new PaperSizeOption("13 × 18 см", 127.0, 177.8, PageMediaSizeName.NorthAmerica5x7)
        };

        public static double MmToDip(double mm) { return mm * DipPerMm; }
        public static double DipToMm(double dip) { return dip / DipPerMm; }

        public static string FormatMm(double mm)
        {
            return mm.ToString("0.#", CultureInfo.GetCultureInfo("ru-RU"));
        }

        /// <summary>Разбирает диапазон страниц вида «1-3, 5». Возвращает упорядоченный список без повторов.</summary>
        public static bool TryParsePageRange(string text, int pageCount, out List<int> pages)
        {
            pages = new List<int>();
            if (string.IsNullOrEmpty(text) || pageCount < 1) return false;
            string[] parts = text.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            var seen = new bool[pageCount + 1];
            foreach (string part in parts)
            {
                string token = part.Trim();
                if (token.Length == 0) continue;
                int dash = token.IndexOf('-');
                if (dash < 0)
                {
                    int n;
                    if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
                    if (n < 1 || n > pageCount) return false;
                    seen[n] = true;
                }
                else
                {
                    string a = token.Substring(0, dash).Trim();
                    string b = token.Substring(dash + 1).Trim();
                    int from, to;
                    if (!int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out from)) return false;
                    if (!int.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out to)) return false;
                    if (from < 1 || to < 1 || from > pageCount || to > pageCount) return false;
                    if (from > to) { int t = from; from = to; to = t; }
                    for (int i = from; i <= to; i++) seen[i] = true;
                }
            }
            for (int i = 1; i <= pageCount; i++)
            {
                if (seen[i]) pages.Add(i);
            }
            return pages.Count > 0;
        }

        public static Rect Inset(Rect rect, double margin)
        {
            double x = rect.X + margin;
            double y = rect.Y + margin;
            double w = Math.Max(1.0, rect.Width - margin * 2.0);
            double h = Math.Max(1.0, rect.Height - margin * 2.0);
            return new Rect(x, y, w, h);
        }

        public static double ContentMargin(Rect imageable)
        {
            return Math.Min(30.0, Math.Min(imageable.Width, imageable.Height) * 0.045);
        }

        private static double ResolveScale(PrintScaleMode mode, int customPercent, double realW, double realH, double availW, double availH)
        {
            double fit = Math.Min(availW / Math.Max(1.0, realW), availH / Math.Max(1.0, realH));
            if (double.IsNaN(fit) || double.IsInfinity(fit) || fit <= 0) fit = 1.0;
            switch (mode)
            {
                case PrintScaleMode.ShrinkLarge:
                    return Math.Min(1.0, fit);
                case PrintScaleMode.Actual:
                    return 1.0;
                case PrintScaleMode.Custom:
                    double s = Math.Max(1, Math.Min(1000, customPercent)) / 100.0;
                    return s;
                default:
                    return fit;
            }
        }

        /// <summary>
        /// Рассчитывает раскладку для заданных параметров. imageWidthPx/imageHeightPx — размеры уже
        /// повёрнутого изображения; imageablePortrait/imageableLandscape — область, доступная для печати
        /// на листе в книжной и альбомной ориентации соответственно.
        /// </summary>
        public static PrintLayoutResult ComputeLayout(PrintOptions options, double imageWidthPx, double imageHeightPx,
            double dpiX, double dpiY, Rect imageablePortrait, Rect imageableLandscape)
        {
            if (options == null) return null;
            PaperSizeOption paper = options.Paper ?? StandardPapers[0];
            if (dpiX <= 0) dpiX = 96.0;
            if (dpiY <= 0) dpiY = 96.0;
            double realW = Math.Max(1.0, imageWidthPx) * 96.0 / dpiX;
            double realH = Math.Max(1.0, imageHeightPx) * 96.0 / dpiY;
            int pCols = Math.Max(1, Math.Min(6, options.PosterCols));
            int pRows = Math.Max(1, Math.Min(6, options.PosterRows));
            int gCols = Math.Max(1, Math.Min(6, options.GridCols));
            int gRows = Math.Max(1, Math.Min(6, options.GridRows));

            bool landscape;
            if (options.Layout == PrintLayoutMode.Booklet) landscape = true;
            else if (options.Orientation == PrintOrientationMode.Portrait) landscape = false;
            else if (options.Orientation == PrintOrientationMode.Landscape) landscape = true;
            else
            {
                double w = realW;
                double h = realH;
                if (options.Layout == PrintLayoutMode.Poster) { w = realW / pCols; h = realH / pRows; }
                else if (options.Layout == PrintLayoutMode.Multiple) { w = realW / gCols; h = realH / gRows; }
                landscape = w >= h;
            }

            double paperW = MmToDip(landscape ? paper.HeightMm : paper.WidthMm);
            double paperH = MmToDip(landscape ? paper.WidthMm : paper.HeightMm);
            Rect imageable = landscape ? imageableLandscape : imageablePortrait;
            Rect paperRect = new Rect(0, 0, paperW, paperH);
            if (imageable.Width <= 1 || imageable.Height <= 1)
            {
                imageable = Insets(paperW, paperH, 5.0);
            }
            imageable.Intersect(paperRect);
            if (imageable.Width <= 1 || imageable.Height <= 1) imageable = new Rect(0, 0, paperW, paperH);

            var result = new PrintLayoutResult();
            result.Layout = options.Layout;
            result.Landscape = landscape;
            result.PaperWidth = paperW;
            result.PaperHeight = paperH;
            result.PageWidthMm = landscape ? paper.HeightMm : paper.WidthMm;
            result.PageHeightMm = landscape ? paper.WidthMm : paper.HeightMm;
            result.Imageable = imageable;
            result.RealWidth = realW;
            result.RealHeight = realH;

            switch (options.Layout)
            {
                case PrintLayoutMode.Poster:
                    {
                        result.Cols = pCols;
                        result.Rows = pRows;
                        result.PageCount = pCols * pRows;
                        double tileW = realW / pCols;
                        double tileH = realH / pRows;
                        double s = Math.Min(imageable.Width / tileW, imageable.Height / tileH);
                        if (double.IsNaN(s) || double.IsInfinity(s) || s <= 0) s = 1.0;
                        result.Scale = s;
                        double tw = tileW * s;
                        double th = tileH * s;
                        result.Content = new Rect(imageable.X + (imageable.Width - tw) / 2.0, imageable.Y + (imageable.Height - th) / 2.0, tw, th);
                        result.ClipArea = result.Content;
                        break;
                    }
                case PrintLayoutMode.Multiple:
                    {
                        result.Cols = gCols;
                        result.Rows = gRows;
                        result.PageCount = 1;
                        Rect avail = Inset(imageable, ContentMargin(imageable));
                        double gap = 8.0;
                        double cellW = (avail.Width - gap * (gCols - 1)) / gCols;
                        double cellH = (avail.Height - gap * (gRows - 1)) / gRows;
                        if (cellW < 4 || cellH < 4)
                        {
                            gap = 0;
                            cellW = avail.Width / gCols;
                            cellH = avail.Height / gRows;
                        }
                        result.MultipleArea = avail;
                        result.ClipArea = avail;
                        result.Gap = gap;
                        result.Content = new Rect(0, 0, cellW, cellH);
                        result.Scale = ResolveScale(options.ScaleMode, options.CustomScalePercent, realW, realH, cellW, cellH);
                        break;
                    }
                case PrintLayoutMode.Booklet:
                    {
                        result.PageCount = 1;
                        Rect half = new Rect(paperW / 2.0, 0, paperW / 2.0, paperH);
                        Rect halfImageable = Rect.Intersect(imageable, half);
                        if (halfImageable.Width <= 1 || halfImageable.Height <= 1) halfImageable = half;
                        Rect avail = Inset(halfImageable, ContentMargin(halfImageable));
                        result.ClipArea = avail;
                        double s = ResolveScale(options.ScaleMode, options.CustomScalePercent, realW, realH, avail.Width, avail.Height);
                        result.Scale = s;
                        double w = realW * s;
                        double h = realH * s;
                        result.Content = new Rect(avail.X + (avail.Width - w) / 2.0, avail.Y + (avail.Height - h) / 2.0, w, h);
                        break;
                    }
                default:
                    {
                        result.PageCount = 1;
                        Rect avail = Inset(imageable, ContentMargin(imageable));
                        result.ClipArea = avail;
                        double s = ResolveScale(options.ScaleMode, options.CustomScalePercent, realW, realH, avail.Width, avail.Height);
                        result.Scale = s;
                        double w = realW * s;
                        double h = realH * s;
                        result.Content = new Rect(avail.X + (avail.Width - w) / 2.0, avail.Y + (avail.Height - h) / 2.0, w, h);
                        break;
                    }
            }
            return result;
        }

        public static Rect Insets(double paperW, double paperH, double marginDip)
        {
            return new Rect(marginDip, marginDip, Math.Max(1.0, paperW - marginDip * 2.0), Math.Max(1.0, paperH - marginDip * 2.0));
        }

        /// <summary>Рисует страницу (белый лист и изображение) в координатах листа (DIP, начало — левый верхний угол).</summary>
        public static void DrawPage(DrawingContext dc, PrintLayoutResult layout, PrintOptions options, BitmapSource image, int pageNumber)
        {
            if (layout == null || image == null) return;
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, layout.PaperWidth, layout.PaperHeight));

            if (layout.Layout == PrintLayoutMode.Multiple)
            {
                int cols = layout.Cols;
                int rows = layout.Rows;
                double s = layout.Scale;
                double w = layout.RealWidth * s;
                double h = layout.RealHeight * s;
                double gap = layout.Gap;
                Rect area = layout.MultipleArea;
                double cellW = layout.Content.Width;
                double cellH = layout.Content.Height;
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        Rect cell = new Rect(area.X + c * (cellW + gap), area.Y + r * (cellH + gap), cellW, cellH);
                        dc.PushClip(new RectangleGeometry(cell));
                        double x = cell.X + (cellW - w) / 2.0;
                        double y = cell.Y + (cellH - h) / 2.0;
                        dc.DrawImage(image, new Rect(x, y, w, h));
                        dc.Pop();
                    }
                }
                return;
            }

            if (layout.Layout == PrintLayoutMode.Poster)
            {
                int cols = layout.Cols;
                int rows = layout.Rows;
                int index = Math.Max(0, Math.Min(layout.PageCount - 1, pageNumber - 1));
                int r = index / cols;
                int c = index % cols;
                double fullW = layout.RealWidth * layout.Scale;
                double fullH = layout.RealHeight * layout.Scale;
                Rect tile = layout.Content;
                dc.PushClip(new RectangleGeometry(tile));
                double x = tile.X - c * fullW / cols;
                double y = tile.Y - r * fullH / rows;
                dc.DrawImage(image, new Rect(x, y, fullW, fullH));
                dc.Pop();
                return;
            }

            // Обычный лист и обложка брошюры.
            dc.PushClip(new RectangleGeometry(layout.ClipArea));
            dc.DrawImage(image, layout.Content);
            dc.Pop();
        }
    }

    /// <summary>Готовит растровое изображение для печати: поворот из просмотрщика, чёрно-белый режим, экономия тонера.</summary>
    public static class PrintBitmapFactory
    {
        public static BitmapSource Build(BitmapSource source, double rotationDegrees, bool grayscale, bool inkSaving)
        {
            if (source == null) return null;
            int rot = (int)Math.Round(rotationDegrees / 90.0) % 4;
            if (rot < 0) rot += 4;
            if (rot == 0 && !grayscale && !inkSaving) return source;

            BitmapSource bgra = source;
            if (source.Format != PixelFormats.Bgra32)
            {
                FormatConvertedBitmap converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                converted.Freeze();
                bgra = converted;
            }
            int w = bgra.PixelWidth;
            int h = bgra.PixelHeight;
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            bgra.CopyPixels(pixels, stride, 0);

            if (grayscale || inkSaving)
            {
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int b = pixels[i];
                    int g = pixels[i + 1];
                    int r = pixels[i + 2];
                    if (grayscale)
                    {
                        int lum = (29 * b + 150 * g + 77 * r) >> 8;
                        b = lum;
                        g = lum;
                        r = lum;
                    }
                    if (inkSaving)
                    {
                        // Смешиваем с белым на 35 % — расход чернил или тонера заметно меньше.
                        b = 255 - (((255 - b) * 65) / 100);
                        g = 255 - (((255 - g) * 65) / 100);
                        r = 255 - (((255 - r) * 65) / 100);
                    }
                    pixels[i] = (byte)b;
                    pixels[i + 1] = (byte)g;
                    pixels[i + 2] = (byte)r;
                }
            }

            double dpiX = source.DpiX > 0 ? source.DpiX : 96.0;
            double dpiY = source.DpiY > 0 ? source.DpiY : 96.0;
            if (rot == 0)
            {
                BitmapSource plain = BitmapSource.Create(w, h, dpiX, dpiY, PixelFormats.Bgra32, null, pixels, stride);
                plain.Freeze();
                return plain;
            }

            int outW = (rot == 1 || rot == 3) ? h : w;
            int outH = (rot == 1 || rot == 3) ? w : h;
            byte[] dest = new byte[outW * outH * 4];
            for (int y = 0; y < h; y++)
            {
                int rowSrc = y * stride;
                for (int x = 0; x < w; x++)
                {
                    int dx;
                    int dy;
                    if (rot == 1) { dx = h - 1 - y; dy = x; }
                    else if (rot == 2) { dx = w - 1 - x; dy = h - 1 - y; }
                    else { dx = y; dy = w - 1 - x; }
                    int si = rowSrc + x * 4;
                    int di = (dy * outW + dx) * 4;
                    dest[di] = pixels[si];
                    dest[di + 1] = pixels[si + 1];
                    dest[di + 2] = pixels[si + 2];
                    dest[di + 3] = pixels[si + 3];
                }
            }
            if (rot == 1 || rot == 3)
            {
                double t = dpiX;
                dpiX = dpiY;
                dpiY = t;
            }
            BitmapSource rotated = BitmapSource.Create(outW, outH, dpiX, dpiY, PixelFormats.Bgra32, null, dest, outW * 4);
            rotated.Freeze();
            return rotated;
        }
    }

    /// <summary>Задание на печать: готовые страницы-визуалы и параметры принтера.</summary>
    public sealed class PrintJob
    {
        public string PrinterName;
        public PaperSizeOption Paper;
        public bool Landscape;
        public bool Duplex;
        public bool DuplexShortEdge;
        public double PaperWidth;
        public double PaperHeight;
        public List<Visual> Pages = new List<Visual>();

        public static PrintQueue FindQueue(LocalPrintServer server, string name)
        {
            if (server == null || string.IsNullOrEmpty(name)) return null;
            try
            {
                foreach (PrintQueue q in server.GetPrintQueues(new EnumeratedPrintQueueTypes[] { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections }))
                {
                    if (string.Equals(q.Name, name, StringComparison.OrdinalIgnoreCase)) return q;
                }
            }
            catch
            {
            }
            try { return server.GetPrintQueue(name); }
            catch { return null; }
        }

        public void Execute()
        {
            LocalPrintServer server = new LocalPrintServer();
            PrintQueue queue = FindQueue(server, PrinterName);
            if (queue == null) throw new InvalidOperationException("Принтер не найден: " + PrinterName);

            PrintTicket baseTicket = null;
            try { baseTicket = queue.UserPrintTicket ?? queue.DefaultPrintTicket; }
            catch { }
            PrintTicket requested = baseTicket != null ? baseTicket.Clone() : new PrintTicket();
            requested.PageMediaSize = new PageMediaSize(Paper.MediaName, PrintEngine.MmToDip(Paper.WidthMm), PrintEngine.MmToDip(Paper.HeightMm));
            requested.PageOrientation = Landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            requested.CopyCount = 1;
            requested.Duplexing = Duplex ? (DuplexShortEdge ? Duplexing.TwoSidedShortEdge : Duplexing.TwoSidedLongEdge) : Duplexing.OneSided;

            PrintTicket ticket = requested;
            try
            {
                ValidationResult result = queue.MergeAndValidatePrintTicket(baseTicket ?? requested, requested);
                if (result != null && result.ValidatedPrintTicket != null) ticket = result.ValidatedPrintTicket;
            }
            catch
            {
                // Некоторые драйверы не поддерживают проверку задания — печатаем с запрошенными параметрами.
            }

            XpsDocumentWriter writer = PrintQueue.CreateXpsDocumentWriter(queue);
            var paginator = new VisualDocumentPaginator(Pages, new Size(PaperWidth, PaperHeight));
            writer.Write(paginator, ticket);
        }
    }

    /// <summary>Постраничный источник для XpsDocumentWriter: каждая страница — готовый DrawingVisual.</summary>
    public sealed class VisualDocumentPaginator : DocumentPaginator
    {
        private readonly List<Visual> _pages;
        private Size _pageSize;

        public VisualDocumentPaginator(List<Visual> pages, Size pageSize)
        {
            _pages = pages ?? new List<Visual>();
            _pageSize = pageSize;
        }

        public override bool IsPageCountValid { get { return true; } }
        public override int PageCount { get { return _pages.Count; } }
        public override Size PageSize
        {
            get { return _pageSize; }
            set { _pageSize = value; }
        }
        public override IDocumentPaginatorSource Source { get { return null; } }

        public override DocumentPage GetPage(int pageNumber)
        {
            Visual visual = _pages[pageNumber];
            Rect box = new Rect(new Point(0, 0), _pageSize);
            return new DocumentPage(visual, _pageSize, box, box);
        }
    }
}
