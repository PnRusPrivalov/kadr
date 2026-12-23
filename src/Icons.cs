using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Kadr
{
    /// <summary>Векторные иконки в сетке 24×24 (собственные, в едином линейном стиле).</summary>
    public static class Icons
    {
        private static readonly Dictionary<string, Geometry> Cache = new Dictionary<string, Geometry>();
        private static readonly object Sync = new object();

        private static readonly Dictionary<string, string> Data = new Dictionary<string, string>
        {
            { "image", "M5 4.5 H19 A1.5 1.5 0 0 1 20.5 6 V18 A1.5 1.5 0 0 1 19 19.5 H5 A1.5 1.5 0 0 1 3.5 18 V6 A1.5 1.5 0 0 1 5 4.5 Z M4 16.2 L8.8 11.6 L12.6 14.8 L16.2 11.4 L20 15.4 M6.9 9.2 a1.25 1.25 0 1 0 2.5 0 a1.25 1.25 0 1 0 -2.5 0 Z" },
            { "folder", "M5 5 H9.2 L11.2 7.2 H19 A2 2 0 0 1 21 9.2 V17 A2 2 0 0 1 19 19 H5 A2 2 0 0 1 3 17 V7 A2 2 0 0 1 5 5 Z" },
            { "folder-open", "M3.2 7.2 A2 2 0 0 1 5.2 5.2 H9.3 L11.3 7.2 H18.6 A1.8 1.8 0 0 1 20.4 9 V10.2 M3 9.8 H21 L19.2 18.3 A1.8 1.8 0 0 1 17.5 19.7 H5 A1.8 1.8 0 0 1 3.2 17.9 Z" },
            { "chevron-left", "M14.5 5.5 L8 12 L14.5 18.5" },
            { "chevron-right", "M9.5 5.5 L16 12 L9.5 18.5" },
            { "chevron-down", "M6 9 L12 15 L18 9" },
            { "plus", "M12 5 V19 M5 12 H19" },
            { "minus", "M5 12 H19" },
            { "zoom-in", "M4.2 11 a6.6 6.6 0 1 0 13.2 0 a6.6 6.6 0 1 0 -13.2 0 Z M15.8 15.8 L21 21 M10.8 8.2 V13.8 M8 11 H13.6" },
            { "zoom-out", "M4.2 11 a6.6 6.6 0 1 0 13.2 0 a6.6 6.6 0 1 0 -13.2 0 Z M15.8 15.8 L21 21 M8 11 H13.6" },
            { "search", "M4.4 10.8 a6.4 6.4 0 1 0 12.8 0 a6.4 6.4 0 1 0 -12.8 0 Z M15.6 15.6 L21 21" },
            { "fit", "M9 4 H4 V9 M15 4 H20 V9 M20 15 V20 H15 M9 20 H4 V15" },
            { "rotate-left", "M1.5 4.5 V10.5 H7.5 M3.8 15 A9 9 0 1 0 5.7 5.7 L1.5 10.5" },
            { "rotate-right", "M22.5 4.5 V10.5 H16.5 M20.2 15 A9 9 0 1 1 18.3 5.7 L22.5 10.5" },
            { "play", "M8 5.2 V18.8 C8 19.4 8.7 19.8 9.2 19.4 L19.2 12.7 C19.7 12.4 19.7 11.6 19.2 11.3 L9.2 4.6 C8.7 4.2 8 4.6 8 5.2 Z" },
            { "pause", "M7 5 H10.2 V19 H7 Z M13.8 5 H17 V19 H13.8 Z" },
            { "heart", "M12 20.2 C12 20.2 3.6 14.9 3.6 8.8 C3.6 6 5.8 3.8 8.5 3.8 C10.2 3.8 11.3 4.8 12 5.9 C12.7 4.8 13.8 3.8 15.5 3.8 C18.2 3.8 20.4 6 20.4 8.8 C20.4 14.9 12 20.2 12 20.2 Z" },
            { "info", "M3.5 12 a8.5 8.5 0 1 0 17 0 a8.5 8.5 0 1 0 -17 0 Z M12 11 V16.5 M12 7.5 V7.6" },
            { "settings", "M3.5 7 H6.1 M10.9 7 H20.5 M3.5 12 H13.1 M17.9 12 H20.5 M3.5 17 H5.1 M9.9 17 H20.5 M6.1 7 a2.4 2.4 0 1 0 4.8 0 a2.4 2.4 0 1 0 -4.8 0 Z M13.1 12 a2.4 2.4 0 1 0 4.8 0 a2.4 2.4 0 1 0 -4.8 0 Z M5.1 17 a2.4 2.4 0 1 0 4.8 0 a2.4 2.4 0 1 0 -4.8 0 Z" },
            { "sun", "M8 12 a4 4 0 1 0 8 0 a4 4 0 1 0 -8 0 Z M12 2.5 V4.5 M12 19.5 V21.5 M2.5 12 H4.5 M19.5 12 H21.5 M5.3 5.3 L6.7 6.7 M17.3 17.3 L18.7 18.7 M18.7 5.3 L17.3 6.7 M6.7 17.3 L5.3 18.7" },
            { "moon", "M20.2 13.6 A8.4 8.4 0 1 1 10.4 3.8 A6.8 6.8 0 0 0 20.2 13.6 Z" },
            { "minimize", "M5 12 H19" },
            { "maximize", "M5.5 5.5 H18.5 V18.5 H5.5 Z" },
            { "restore", "M8.5 8.5 H19 V19 H8.5 Z M5 15.5 V5 H15.5" },
            { "close", "M6 6 L18 18 M18 6 L6 18" },
            { "trash", "M4 7 H20 M9.2 7 V4.6 H14.8 V7 M6.5 7 L7.4 20 H16.6 L17.5 7 M10 11 V16.2 M14 11 V16.2" },
            { "copy", "M9 9 H20 V20 H9 Z M5.5 15 H4 V4 H15 V5.5" },
            { "external", "M14 4 H20 V10 M20 4 L11 13 M10 5 H5.5 A1.5 1.5 0 0 0 4 6.5 V18.5 A1.5 1.5 0 0 0 5.5 20 H17.5 A1.5 1.5 0 0 0 19 18.5 V14" },
            { "check", "M5 12.5 L10 17.5 L20 6.5" },
            { "clock", "M3.5 12 a8.5 8.5 0 1 0 17 0 a8.5 8.5 0 1 0 -17 0 Z M12 7.5 V12 L15.5 14" },
            { "sort", "M4 6.5 H14 M4 12 H11 M4 17.5 H8 M17.5 5 V19 M14.5 16 L17.5 19 L20.5 16" },
            { "grid", "M4.5 4 H10 V10 H4.5 Z M14 4 H19.5 V10 H14 Z M4.5 14 H10 V20 H4.5 Z M14 14 H19.5 V20 H14 Z" },
            { "fullscreen", "M4 9 V4 H9 M15 4 H20 V9 M20 15 V20 H15 M9 20 H4 V15" },
            { "exit-fullscreen", "M4 9 H9 V4 M20 9 H15 V4 M15 20 V15 H20 M9 20 V15 H4" },
            { "warning", "M12 3.5 L22 20 H2 Z M12 9.5 V14.5 M12 17.2 V17.4" },
            { "shield", "M12 3 L19.5 6 V11.5 C19.5 16.3 16.3 19.7 12 21 C7.7 19.7 4.5 16.3 4.5 11.5 V6 Z M8.5 12 L11 14.5 L15.5 9.5" },
            { "globe", "M3.5 12 a8.5 8.5 0 1 0 17 0 a8.5 8.5 0 1 0 -17 0 Z M3.5 12 H20.5 M12 3.5 C8.8 6.7 8.8 17.3 12 20.5 M12 3.5 C15.2 6.7 15.2 17.3 12 20.5" },
            { "camera", "M4 8 H7.5 L9.2 5.5 H14.8 L16.5 8 H20 V18.5 H4 Z M8.8 12.6 a3.2 3.2 0 1 0 6.4 0 a3.2 3.2 0 1 0 -6.4 0 Z" },
            { "monitor", "M3.5 5 H20.5 V16 H3.5 Z M9 20 H15 M12 16 V20" },
            { "printer", "M6 9 V4 A2 2 0 0 1 8 2 H16 A2 2 0 0 1 18 4 V9 M6 18 H4 A2 2 0 0 1 2 16 V11 A2 2 0 0 1 4 9 H20 A2 2 0 0 1 22 11 V16 A2 2 0 0 1 20 18 H18 M6 14 H18 V20.5 A1.5 1.5 0 0 1 16.5 22 H7.5 A1.5 1.5 0 0 1 6 20.5 Z M9.5 17.7 H14.5" },
            { "panel-left", "M4.5 4.5 H19.5 A1.8 1.8 0 0 1 21.3 6.3 V17.7 A1.8 1.8 0 0 1 19.5 19.5 H4.5 A1.8 1.8 0 0 1 2.7 17.7 V6.3 A1.8 1.8 0 0 1 4.5 4.5 Z M9.2 4.8 V19.2 M5.9 9 H6.1 M5.9 12.2 H6.1" },
            { "download", "M12 4 V15 M7.5 10.5 L12 15 L16.5 10.5 M4.5 19.5 H19.5" },
            { "arrow-right", "M4 12 H20 M14 6 L20 12 L14 18" }
        };

        public static Geometry Get(string name)
        {
            lock (Sync)
            {
                Geometry geometry;
                if (Cache.TryGetValue(name, out geometry))
                {
                    return geometry;
                }
                string data;
                if (!Data.TryGetValue(name, out data))
                {
                    data = Data["image"];
                }
                geometry = Geometry.Parse(data);
                geometry.Freeze();
                Cache[name] = geometry;
                return geometry;
            }
        }
    }

    /// <summary>Лёгкий элемент для отрисовки иконки. Наследует Foreground от родителя.</summary>
    public sealed class IconGlyph : Control
    {
        public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
            "Data", typeof(Geometry), typeof(IconGlyph),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(
            "Filled", typeof(bool), typeof(IconGlyph),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty WeightProperty = DependencyProperty.Register(
            "Weight", typeof(double), typeof(IconGlyph),
            new FrameworkPropertyMetadata(1.8, FrameworkPropertyMetadataOptions.AffectsRender));

        public IconGlyph()
        {
            Focusable = false;
            IsTabStop = false;
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
        }

        public Geometry Data
        {
            get { return (Geometry)GetValue(DataProperty); }
            set { SetValue(DataProperty, value); }
        }

        public bool Filled
        {
            get { return (bool)GetValue(FilledProperty); }
            set { SetValue(FilledProperty, value); }
        }

        public double Weight
        {
            get { return (double)GetValue(WeightProperty); }
            set { SetValue(WeightProperty, value); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            Geometry geometry = Data;
            Brush brush = Foreground;
            double width = ActualWidth;
            double height = ActualHeight;
            if (geometry == null || brush == null || width <= 0 || height <= 0)
            {
                return;
            }

            double size = Math.Min(width, height);
            double scale = size / 24.0;
            dc.PushTransform(new TranslateTransform((width - size) / 2.0, (height - size) / 2.0));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (Filled)
            {
                dc.DrawGeometry(brush, null, geometry);
            }
            else
            {
                var pen = new Pen(brush, Weight)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                dc.DrawGeometry(null, pen, geometry);
            }
            dc.Pop();
            dc.Pop();
        }
    }
}
