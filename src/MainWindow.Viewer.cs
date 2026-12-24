using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Kadr
{
    public sealed partial class MainWindow
    {
        private Grid _viewerHost;
        private Border _toolbar;
        private Border _statusBar;
        private TextBlock _statusName;
        private TextBlock _statusFormat;
        private TextBlock _statusCount;
        private TextBlock _statusDims;
        private Border _loadingPill;

        private Button _btnPrev;
        private Button _btnNext;
        private Button _btnZoomOut;
        private Button _btnZoomIn;
        private Button _btnZoomLabel;
        private Button _btnFit;
        private Button _btnActual;
        private Button _btnRotateLeft;
        private Button _btnRotateRight;
        private Button _btnPrint;
        private Button _btnSlideshow;
        private Button _btnFavorite;
        private Button _btnInfo;
        private IconGlyph _icoSlideshow;
        private IconGlyph _icoFavorite;
        private IconGlyph _icoInfo;

        private Grid _emptyState;
        private TextBlock _emptyTitle;
        private TextBlock _emptyText;
        private FrameworkElement _emptyIllustration;
        private Button _btnEmptyOpenFile;
        private Button _btnEmptyOpenFolder;

        private Grid _errorState;
        private TextBlock _errorFileName;
        private TextBlock _errorHint;
        private Button _btnErrorNext;
        private Button _btnErrorExplorer;

        private ContextMenu _viewerContextMenu;

        // Слайд-шоу и полный экран
        private DispatcherTimer _slideTimer;
        private bool _slideshowActive;
        private bool _slideshowPaused;
        private WindowState _preFsState;
        private Rect _preFsRect;
        private bool _preFsInfo;

        private const double MinZoom = 0.02;
        private const double MaxZoom = 24.0;

        // ── Построение области просмотра ─────────────────────────────────────

        private void BuildViewer()
        {
            _viewerHost = new Grid
            {
                Background = Brushes.Transparent,
                ClipToBounds = true,
                Focusable = true,
                FocusVisualStyle = null,
                Cursor = Cursors.Arrow
            };
            _viewerHost.MouseWheel += OnViewerMouseWheel;
            _viewerHost.MouseLeftButtonDown += OnViewerMouseLeftButtonDown;
            _viewerHost.MouseMove += OnViewerMouseMove;
            _viewerHost.MouseLeftButtonUp += OnViewerMouseLeftButtonUp;
            _viewerHost.LostMouseCapture += delegate { EndPan(); };
            _viewerHost.SizeChanged += delegate { OnViewerSizeChanged(); };
            _viewerHost.MouseRightButtonUp += OnViewerMouseRightButtonUp;
            _mainArea.Children.Add(_viewerHost);

            _scaleTransform = new ScaleTransform(1, 1);
            _rotateTransform = new RotateTransform(0);
            _translateTransform = new TranslateTransform(0, 0);
            var group = new TransformGroup();
            group.Children.Add(_scaleTransform);
            group.Children.Add(_rotateTransform);
            group.Children.Add(_translateTransform);

            _imageView = new Image
            {
                // Размеры задаются в пикселях изображения (см. LoadCurrentAsync),
                // а масштаб/поворот/панорама — через RenderTransform.
                Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = group,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(_imageView, BitmapScalingMode.HighQuality);
            _imageView.Effect = new DropShadowEffect
            {
                BlurRadius = 34,
                ShadowDepth = 13,
                Direction = 270,
                Opacity = 0.42,
                Color = Colors.Black,
                RenderingBias = RenderingBias.Performance
            };
            // Canvas не ограничивает желаемый размер ребёнка размером окна,
            // поэтому Image сохраняет полный размер картинки и не обрезается до масштабирования.
            _imageCanvas = new Canvas { IsHitTestVisible = false };
            _imageCanvas.Children.Add(_imageView);
            _viewerHost.Children.Add(_imageCanvas);

            _emptyState = BuildEmptyState();
            _mainArea.Children.Add(_emptyState);

            _errorState = BuildErrorState();
            _mainArea.Children.Add(_errorState);

            _loadingPill = BuildLoadingPill();
            _mainArea.Children.Add(_loadingPill);

            _toolbar = BuildToolbar();
            _mainArea.Children.Add(_toolbar);

            // Кнопка возврата свёрнутой боковой панели (видна только когда панель свёрнута).
            _sidebarExpandHost = new Border
            {
                Background = Theme.Brush("ToolbarBg"),
                CornerRadius = new CornerRadius(12),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(16, 14, 0, 0),
                Effect = Ui.Shadow(18, 5, 0.22),
                Visibility = Visibility.Collapsed
            };
            _btnSidebarExpand = MakeToolButton("panel-left", "Показать боковую панель (Ctrl+B)", 18, 1.8);
            _btnSidebarExpand.Click += delegate { ToggleSidebar(); };
            _sidebarExpandHost.Child = _btnSidebarExpand;
            _mainArea.Children.Add(_sidebarExpandHost);

            _statusBar = BuildStatusBar();
            _mainArea.Children.Add(_statusBar);

            _toast = BuildToast();
            _mainArea.Children.Add(_toast);
        }

        private Button MakeToolButton(string iconName, string tooltip, double iconSize, double weight)
        {
            Button button = Ui.IconButton(iconName, tooltip, iconSize, 34, weight);
            button.Margin = new Thickness(0);
            return button;
        }

        private static Border MakeToolSeparator()
        {
            return new Border
            {
                Width = 1,
                Height = 18,
                Background = Theme.Brush("Border"),
                Margin = new Thickness(3, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private Border BuildToolbar()
        {
            var bar = new Border
            {
                Background = Theme.Brush("ToolbarBg"),
                CornerRadius = new CornerRadius(14),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 14, 0, 0),
                Effect = Ui.Shadow(20, 6, 0.24),
                Visibility = Visibility.Collapsed
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal };

            _btnPrev = MakeToolButton("chevron-left", "Предыдущий файл (←)", 20, 1.9);
            _btnPrev.Click += delegate { PreviousImage(false, true); };
            panel.Children.Add(_btnPrev);

            _btnNext = MakeToolButton("chevron-right", "Следующий файл (→)", 20, 1.9);
            _btnNext.Click += delegate { NextImage(false, true); };
            panel.Children.Add(_btnNext);

            panel.Children.Add(MakeToolSeparator());

            _btnZoomOut = MakeToolButton("zoom-out", "Уменьшить (−)", 18, 1.8);
            _btnZoomOut.Click += delegate { ZoomByFactor(1.0 / 1.2); };
            panel.Children.Add(_btnZoomOut);

            _btnZoomLabel = new Button
            {
                Style = Ui.IconButtonStyle,
                Width = 52,
                Height = 34,
                Content = "100%",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                FontFamily = Ui.FontText
            };
            Ui.Tip(_btnZoomLabel, "Вписать в окно (0)");
            _btnZoomLabel.Click += delegate { ApplyFit(); };
            panel.Children.Add(_btnZoomLabel);

            _btnZoomIn = MakeToolButton("zoom-in", "Увеличить (+)", 18, 1.8);
            _btnZoomIn.Click += delegate { ZoomByFactor(1.2); };
            panel.Children.Add(_btnZoomIn);

            panel.Children.Add(MakeToolSeparator());

            _btnFit = MakeToolButton("fit", "Вписать в окно (0)", 18, 1.8);
            _btnFit.Click += delegate { ApplyFit(); };
            panel.Children.Add(_btnFit);

            _btnActual = new Button
            {
                Style = Ui.IconButtonStyle,
                Width = 36,
                Height = 34,
                Content = "1:1",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                FontFamily = Ui.FontText
            };
            Ui.Tip(_btnActual, "Реальный размер (1)");
            _btnActual.Click += delegate { SetActualSize(); };
            panel.Children.Add(_btnActual);

            panel.Children.Add(MakeToolSeparator());

            _btnRotateLeft = MakeToolButton("rotate-left", "Повернуть влево (Shift+R)", 18, 1.8);
            _btnRotateLeft.Click += delegate { RotateLeft(); };
            panel.Children.Add(_btnRotateLeft);

            _btnRotateRight = MakeToolButton("rotate-right", "Повернуть вправо (R)", 18, 1.8);
            _btnRotateRight.Click += delegate { RotateRight(); };
            panel.Children.Add(_btnRotateRight);

            panel.Children.Add(MakeToolSeparator());

            _btnPrint = MakeToolButton("printer", "Отправить на печать (Ctrl+P)", 18, 1.8);
            _btnPrint.Click += delegate { PrintCurrentImage(); };
            panel.Children.Add(_btnPrint);

            panel.Children.Add(MakeToolSeparator());

            _btnSlideshow = MakeToolButton("play", "Слайд-шоу (F5)", 18, 1.8);
            _icoSlideshow = (IconGlyph)_btnSlideshow.Content;
            _icoSlideshow.Filled = true;
            _btnSlideshow.Click += delegate { ToggleSlideshow(); };
            panel.Children.Add(_btnSlideshow);

            _btnFavorite = MakeToolButton("heart", "В избранное (Ctrl+D)", 18, 1.8);
            _icoFavorite = (IconGlyph)_btnFavorite.Content;
            _btnFavorite.Click += delegate { ToggleFavorite(); };
            panel.Children.Add(_btnFavorite);

            _btnInfo = MakeToolButton("info", "Сведения о файле (I)", 18, 1.8);
            _icoInfo = (IconGlyph)_btnInfo.Content;
            _btnInfo.Click += delegate { ToggleInfoPanel(); };
            panel.Children.Add(_btnInfo);

            bar.Child = panel;
            return bar;
        }

        private Border BuildStatusBar()
        {
            var bar = new Border
            {
                Height = 38,
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush("StatusBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 0, 14, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(16, 0, 16, 14),
                Effect = Ui.Shadow(16, 4, 0.16),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Слева: имя файла и формат
            var left = new Grid { VerticalAlignment = VerticalAlignment.Center };
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusName = Ui.Text(string.Empty, 12.5, FontWeights.SemiBold, "TextPrimary");
            _statusName.TextTrimming = TextTrimming.CharacterEllipsis;
            _statusName.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(_statusName);

            var formatBorder = new Border
            {
                Background = Theme.Brush("BadgeBg"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusFormat = Ui.Text(string.Empty, 10.0, FontWeights.SemiBold, "TextSecondary");
            formatBorder.Child = _statusFormat;
            Grid.SetColumn(formatBorder, 1);
            left.Children.Add(formatBorder);
            grid.Children.Add(left);

            _statusCount = Ui.Text(string.Empty, 12, FontWeights.Medium, "TextSecondary");
            _statusCount.VerticalAlignment = VerticalAlignment.Center;
            _statusCount.Margin = new Thickness(16, 0, 16, 0);
            _statusCount.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(_statusCount, 1);
            grid.Children.Add(_statusCount);

            _statusDims = Ui.Text(string.Empty, 12, FontWeights.Normal, "TextSecondary");
            _statusDims.VerticalAlignment = VerticalAlignment.Center;
            _statusDims.HorizontalAlignment = HorizontalAlignment.Right;
            _statusDims.TextAlignment = TextAlignment.Right;
            _statusDims.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_statusDims, 2);
            grid.Children.Add(_statusDims);

            bar.Child = grid;
            return bar;
        }

        private Border BuildLoadingPill()
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            IconGlyph icon = Ui.Icon("image", 15, 1.8, false, "Accent");
            icon.Margin = new Thickness(0, 0, 8, 0);
            panel.Children.Add(icon);
            panel.Children.Add(Ui.Text("Открытие изображения…", 12.5, FontWeights.Medium, "TextSecondary"));

            return new Border
            {
                Background = Theme.Brush("ToolbarBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 8, 14, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 74, 0, 0),
                Effect = Ui.Shadow(14, 4, 0.2),
                Child = panel,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
        }

        // ── Пустое состояние ─────────────────────────────────────────────────

        private Grid BuildEmptyState()
        {
            var state = new Grid { Background = Brushes.Transparent };
            var panel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 640,
                Margin = new Thickness(32, 12, 32, 54)
            };

            _emptyIllustration = BuildEmptyIllustration();
            panel.Children.Add(_emptyIllustration);

            _emptyTitle = Ui.Text("Откройте первое изображение", 26, FontWeights.SemiBold, "TextPrimary");
            _emptyTitle.FontFamily = Ui.FontDisplay;
            _emptyTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _emptyTitle.TextAlignment = TextAlignment.Center;
            _emptyTitle.Margin = new Thickness(0, 20, 0, 0);
            panel.Children.Add(_emptyTitle);

            _emptyText = Ui.Text(
                "Перетащите файлы или папку прямо в окно либо выберите их на компьютере. Поддерживаются JPG, PNG, GIF, BMP, TIFF, WebP и другие форматы.",
                13.5, FontWeights.Normal, "TextSecondary");
            _emptyText.TextWrapping = TextWrapping.Wrap;
            _emptyText.TextAlignment = TextAlignment.Center;
            _emptyText.LineHeight = 21;
            _emptyText.MaxWidth = 520;
            _emptyText.HorizontalAlignment = HorizontalAlignment.Center;
            _emptyText.Margin = new Thickness(0, 10, 0, 0);
            panel.Children.Add(_emptyText);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 24, 0, 0)
            };
            _btnEmptyOpenFile = Ui.PrimaryButton("Открыть файл", "image", 44, 13.5);
            _btnEmptyOpenFile.Padding = new Thickness(20, 0, 20, 0);
            _btnEmptyOpenFile.Click += delegate { OpenFileDialog(); };
            buttons.Children.Add(_btnEmptyOpenFile);

            _btnEmptyOpenFolder = Ui.SecondaryButton("Открыть папку", "folder", 44, 13.5);
            _btnEmptyOpenFolder.Padding = new Thickness(18, 0, 18, 0);
            _btnEmptyOpenFolder.Margin = new Thickness(10, 0, 0, 0);
            _btnEmptyOpenFolder.Click += delegate { OpenFolderFromDialog(); };
            buttons.Children.Add(_btnEmptyOpenFolder);
            panel.Children.Add(buttons);

            var chips = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 26, 0, 0)
            };
            chips.Children.Add(BuildFeatureChip("shield", "Без рекламы"));
            chips.Children.Add(BuildFeatureChip("heart", "Бесплатно навсегда"));
            chips.Children.Add(BuildFeatureChip("globe", "Работает офлайн"));
            panel.Children.Add(chips);

            var hint = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 0)
            };
            IconGlyph hintIcon = Ui.Icon("folder-open", 14, 1.7, false, "TextTertiary");
            hintIcon.Margin = new Thickness(0, 0, 6, 0);
            hint.Children.Add(hintIcon);
            hint.Children.Add(Ui.Text("Перетащите файлы или папку в любое место окна", 12, FontWeights.Normal, "TextTertiary"));
            panel.Children.Add(hint);

            state.Children.Add(panel);
            return state;
        }

        private Grid BuildEmptyIllustration()
        {
            var wrap = new Grid
            {
                Width = 136,
                Height = 120,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            wrap.Children.Add(new Border
            {
                Width = 116,
                Height = 116,
                CornerRadius = new CornerRadius(36),
                Background = Theme.Brush("AccentSoft"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });

            var gradient = new LinearGradientBrush(
                Color.FromRgb(0x6C, 0x8B, 0xFF), Color.FromRgb(0xA6, 0x6B, 0xFF),
                new Point(0, 0), new Point(1, 1));
            gradient.Freeze();
            wrap.Children.Add(new Border
            {
                Width = 86,
                Height = 86,
                CornerRadius = new CornerRadius(25),
                Background = gradient,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Ui.Shadow(26, 10, 0.35),
                Child = Ui.Icon("image", 40, 1.7, false, null)
            });
            ((IconGlyph)((Border)wrap.Children[1]).Child).Foreground = Brushes.White;

            wrap.Children.Add(new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(16),
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 12, 10),
                Child = Ui.Icon("check", 15, 2.0, false, "Accent")
            });

            return wrap;
        }

        private Border BuildFeatureChip(string iconName, string text)
        {
            IconGlyph icon = Ui.Icon(iconName, 14, 1.8, false, "Accent");
            icon.Margin = new Thickness(0, 0, 6, 0);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(icon);
            content.Children.Add(Ui.Text(text, 12, FontWeights.Medium, "TextSecondary"));
            return new Border
            {
                Background = Theme.Brush("Surface"),
                BorderBrush = Theme.Brush("BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Height = 32,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(4, 0, 4, 0),
                Child = content
            };
        }

        private Grid BuildErrorState()
        {
            var state = new Grid { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
            var panel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 500,
                Margin = new Thickness(32, 12, 32, 50)
            };

            var iconCircle = new Border
            {
                Width = 72,
                Height = 72,
                CornerRadius = new CornerRadius(36),
                Background = Theme.Brush("DangerSoft"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = Ui.Icon("warning", 32, 1.8, false, "Danger")
            };
            panel.Children.Add(iconCircle);

            TextBlock title = Ui.Text("Не удалось открыть изображение", 21, FontWeights.SemiBold, "TextPrimary");
            title.FontFamily = Ui.FontDisplay;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 18, 0, 0);
            panel.Children.Add(title);

            _errorFileName = Ui.Text(string.Empty, 13.5, FontWeights.SemiBold, "TextSecondary");
            _errorFileName.HorizontalAlignment = HorizontalAlignment.Center;
            _errorFileName.TextAlignment = TextAlignment.Center;
            _errorFileName.TextWrapping = TextWrapping.Wrap;
            _errorFileName.Margin = new Thickness(0, 10, 0, 0);
            panel.Children.Add(_errorFileName);

            _errorHint = Ui.Text(
                "Возможно, формат не поддерживается системой или файл повреждён. Остальные файлы папки доступны для просмотра.",
                12.5, FontWeights.Normal, "TextTertiary");
            _errorHint.TextWrapping = TextWrapping.Wrap;
            _errorHint.TextAlignment = TextAlignment.Center;
            _errorHint.LineHeight = 19;
            _errorHint.HorizontalAlignment = HorizontalAlignment.Center;
            _errorHint.Margin = new Thickness(0, 8, 0, 0);
            _errorHint.MaxWidth = 430;
            panel.Children.Add(_errorHint);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 0)
            };
            _btnErrorNext = Ui.SecondaryButton("Следующий файл", "arrow-right", 38, 13);
            _btnErrorNext.Click += delegate { NextImage(false, true); };
            buttons.Children.Add(_btnErrorNext);

            _btnErrorExplorer = Ui.GhostButton("Показать в проводнике", "external", 38, 13);
            _btnErrorExplorer.Margin = new Thickness(8, 0, 0, 0);
            _btnErrorExplorer.Click += delegate { OpenInExplorer(); };
            buttons.Children.Add(_btnErrorExplorer);
            panel.Children.Add(buttons);

            state.Children.Add(panel);
            return state;
        }

        private void HideEmptyAndError()
        {
            if (_emptyState != null) _emptyState.Visibility = Visibility.Collapsed;
            if (_errorState != null) _errorState.Visibility = Visibility.Collapsed;
        }

        private void UpdateEmptyStateForTab()
        {
            if (_emptyState == null) return;
            _emptyState.Visibility = Visibility.Visible;
            _errorState.Visibility = Visibility.Collapsed;

            if (!string.IsNullOrEmpty((_searchText ?? string.Empty).Trim()))
            {
                _emptyTitle.Text = "Ничего не найдено";
                _emptyText.Text = "Попробуйте изменить запрос или очистите поиск клавишей Esc. Поддерживаются JPG, PNG, GIF, BMP, TIFF, WebP и другие форматы.";
            }
            else if (_tab == SourceTab.Folder && string.IsNullOrEmpty(_folderPath))
            {
                _emptyTitle.Text = "Откройте первое изображение";
                _emptyText.Text = "Перетащите файлы или папку прямо в окно либо выберите их на компьютере. Поддерживаются JPG, PNG, GIF, BMP, TIFF, WebP и другие форматы.";
            }
            else if (_tab == SourceTab.Folder)
            {
                string folderName = string.Empty;
                try
                {
                    folderName = Path.GetFileName(_folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                }
                catch
                {
                }
                _emptyTitle.Text = string.IsNullOrEmpty(folderName)
                    ? "В этой папке нет изображений"
                    : "В папке «" + folderName + "» нет изображений";
                _emptyText.Text = "Выберите другую папку или откройте отдельный файл. Поддерживаются JPG, PNG, GIF, BMP, TIFF, WebP и другие форматы.";
            }
            else if (_tab == SourceTab.Favorites)
            {
                _emptyTitle.Text = "В избранном пока пусто";
                _emptyText.Text = "Нажмите Ctrl+D или на сердечко на панели инструментов, чтобы сохранить изображение здесь. Избранное хранится только на этом компьютере.";
            }
            else
            {
                _emptyTitle.Text = "Недавних файлов пока нет";
                _emptyText.Text = "Открытые изображения появятся здесь, чтобы к ним можно было быстро вернуться.";
            }
            UpdateAllUi();
        }

        private void ShowErrorState(ImageItem item)
        {
            _emptyState.Visibility = Visibility.Collapsed;
            _errorState.Visibility = Visibility.Visible;
            _errorFileName.Text = item.FileName;
            _btnErrorNext.Visibility = _viewItems.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            _statusDims.Text = "Не удалось открыть";
        }

        // ── Загрузка изображения ─────────────────────────────────────────────

        private async void LoadCurrentAsync(ImageItem item, bool addRecent)
        {
            int version = ++_loadVersion;
            StopGif();
            _loadingInProgress = true;
            _loadFailed = false;
            _loaded = null;
            _imageView.Visibility = Visibility.Visible;
            _loadDelayTimer.Stop();
            _loadDelayTimer.Start();
            UpdateAllUi();

            try
            {
                LoadedImage loaded = await Task.Run(delegate
                {
                    return ImageLoader.Load(item.Path);
                });

                if (version != _loadVersion || _selected == null || !PathEquals(_selected.Path, item.Path))
                {
                    return;
                }

                _loadingInProgress = false;
                _loadDelayTimer.Stop();
                _loadingPill.Visibility = Visibility.Collapsed;
                _loaded = loaded;
                _loadFailed = false;

                item.UpdateDimensions(loaded.Width, loaded.Height);
                _imageView.Width = loaded.Width;
                _imageView.Height = loaded.Height;
                _imageView.Source = loaded.Frame;
                _imageView.Visibility = Visibility.Visible;
                HideEmptyAndError();

                _fitMode = true;
                _rotation = 0;
                _pan = new Point(0, 0);
                ApplyFit();

                StartGifIfNeeded(loaded);
                UpdateAllUi();

                if (addRecent)
                {
                    _settings.AddRecent(item.Path);
                    _settings.Save();
                }

                if (!_autoInfoApplied)
                {
                    _autoInfoApplied = true;
                    if (_settings.InfoOnOpen && !_isFullscreen)
                    {
                        SetInfoVisible(true, true);
                    }
                }
            }
            catch (Exception ex)
            {
                if (version != _loadVersion) return;
                _loadingInProgress = false;
                _loadDelayTimer.Stop();
                _loadingPill.Visibility = Visibility.Collapsed;
                _loaded = null;
                _loadFailed = true;
                StopGif();
                _imageView.Source = null;
                _imageView.Visibility = Visibility.Collapsed;
                ShowErrorState(item);
                UpdateAllUi();
                if (!(ex is NotSupportedException) && !(ex is FileFormatException) && !(ex is IOException) && !(ex is UnauthorizedAccessException))
                {
                    Program.WriteErrorLog(ex);
                }
            }
        }

        private void CancelPendingLoad()
        {
            _loadVersion++;
            _loadingInProgress = false;
            _loadDelayTimer.Stop();
            if (_loadingPill != null) _loadingPill.Visibility = Visibility.Collapsed;
        }

        private void StartGifIfNeeded(LoadedImage loaded)
        {
            StopGif();
            if (loaded == null || !loaded.IsAnimated || loaded.Frames == null || loaded.Frames.Count < 2)
            {
                return;
            }
            _gifFrameIndex = 0;
            int delay = loaded.Delays != null && loaded.Delays.Count > 0 ? loaded.Delays[0] : 100;
            _gifTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, delay));
            _gifTimer.Start();
        }

        private void StopGif()
        {
            if (_gifTimer != null) _gifTimer.Stop();
            _gifFrameIndex = 0;
        }

        private void OnGifTick()
        {
            if (_loaded == null || !_loaded.IsAnimated || _loaded.Frames == null || _loaded.Frames.Count == 0)
            {
                StopGif();
                return;
            }
            _gifFrameIndex = (_gifFrameIndex + 1) % _loaded.Frames.Count;
            _imageView.Source = _loaded.Frames[_gifFrameIndex];
            int delay = _loaded.Delays != null && _gifFrameIndex < _loaded.Delays.Count ? _loaded.Delays[_gifFrameIndex] : 100;
            _gifTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, delay));
        }

        // ── Обновление интерфейса ────────────────────────────────────────────

        private void UpdateAllUi()
        {
            bool hasSelection = _selected != null;

            if (_toolbar != null)
            {
                bool showBars = hasSelection && !(_isFullscreen && _hudHidden);
                _toolbar.Visibility = showBars ? Visibility.Visible : Visibility.Collapsed;
                _statusBar.Visibility = showBars ? Visibility.Visible : Visibility.Collapsed;
            }

            if (!hasSelection)
            {
                if (_viewerHost != null && !_isPanning)
                {
                    _viewerHost.Cursor = Cursors.Arrow;
                }
                UpdateDetailsPanel();
                return;
            }

            _statusName.Text = _selected.FileName;
            _statusFormat.Text = _selected.FormatName;
            UpdateStatusCount();
            UpdateStatusDims();
            UpdateToolbarState();
            UpdateFavoriteButton();
            UpdateSlideshowButton();
            UpdateInfoButtonVisual();
            UpdateDetailsPanel();

            if (_viewerHost != null && !_isPanning)
            {
                _viewerHost.Cursor = _loaded != null ? Cursors.Hand : Cursors.Arrow;
            }
        }

        private void UpdateStatusCount()
        {
            int index = _selected != null ? IndexOfPath(_viewItems, _selected.Path) : -1;
            if (index >= 0)
            {
                _statusCount.Text = (index + 1).ToString(CultureInfo.InvariantCulture) + " из "
                    + _viewItems.Count.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                _statusCount.Text = "—";
            }
        }

        private void UpdateStatusDims()
        {
            if (_loaded != null)
            {
                _statusDims.Text = _loaded.Width.ToString(CultureInfo.InvariantCulture) + " × "
                    + _loaded.Height.ToString(CultureInfo.InvariantCulture) + " px  ·  "
                    + Utils.FormatSize(_selected != null ? _selected.FileSizeBytes : 0);
            }
            else if (_loadFailed)
            {
                _statusDims.Text = "Не удалось открыть";
            }
            else
            {
                _statusDims.Text = "Загрузка…";
            }
        }

        private void UpdateToolbarState()
        {
            if (_toolbar == null) return;
            bool hasSelection = _selected != null;
            bool hasImage = _loaded != null;
            int index = hasSelection ? IndexOfPath(_viewItems, _selected.Path) : -1;

            _btnPrev.IsEnabled = hasSelection && (index > 0 || _slideshowActive);
            _btnNext.IsEnabled = hasSelection && ((index >= 0 && index < _viewItems.Count - 1) || _slideshowActive);
            _btnZoomOut.IsEnabled = hasImage;
            _btnZoomIn.IsEnabled = hasImage;
            _btnZoomLabel.IsEnabled = hasImage;
            _btnFit.IsEnabled = hasImage;
            _btnActual.IsEnabled = hasImage;
            _btnRotateLeft.IsEnabled = hasImage;
            _btnRotateRight.IsEnabled = hasImage;
            _btnPrint.IsEnabled = hasImage;
            _btnSlideshow.IsEnabled = hasSelection;
            _btnFavorite.IsEnabled = hasSelection;
            _btnInfo.IsEnabled = hasSelection && !_isFullscreen;
        }

        private void UpdateFavoriteButton()
        {
            if (_btnFavorite == null) return;
            bool favorite = _selected != null && _settings.IsFavorite(_selected.Path);
            _icoFavorite.Filled = favorite;
            if (favorite)
            {
                _icoFavorite.Foreground = Theme.Brush("Accent");
            }
            else
            {
                _icoFavorite.ClearValue(Control.ForegroundProperty);
            }
            TipButton(_btnFavorite, favorite ? "Убрать из избранного (Ctrl+D)" : "В избранное (Ctrl+D)");
            if (_viewerContextMenu != null && _viewerContextMenu.IsOpen)
            {
                RefreshContextMenuFavoriteState();
            }
        }

        private void UpdateSlideshowButton()
        {
            if (_btnSlideshow == null) return;
            _icoSlideshow.Data = Icons.Get(_slideshowActive && !_slideshowPaused ? "pause" : "play");
            _icoSlideshow.Filled = true;
            string tip;
            if (!_slideshowActive)
            {
                tip = "Слайд-шоу (F5)";
            }
            else if (_slideshowPaused)
            {
                tip = "Продолжить слайд-шоу (F5)";
            }
            else
            {
                tip = "Пауза (F5)";
            }
            TipButton(_btnSlideshow, tip);
        }

        private void RefreshLocalIconColors()
        {
            if (_icoFavorite == null) return;
            UpdateFavoriteButton();
            UpdateInfoButtonVisual();
        }

        private void UpdateZoomLabel()
        {
            if (_btnZoomLabel == null) return;
            int percent = (int)Math.Round(_zoom * 100.0);
            if (percent < 1) percent = 1;
            _btnZoomLabel.Content = percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        // ── Масштаб и панорамирование ────────────────────────────────────────

        private double FitScale()
        {
            if (_loaded == null || _viewerHost == null) return 1.0;
            double width = _loaded.Width;
            double height = _loaded.Height;
            if (((int)Math.Round(_rotation) % 180) != 0)
            {
                double temp = width;
                width = height;
                height = temp;
            }
            double availableWidth = Math.Max(80.0, _viewerHost.ActualWidth - 64.0);
            double availableHeight = Math.Max(80.0, _viewerHost.ActualHeight - 136.0);
            double fit = Math.Min(availableWidth / width, availableHeight / height);
            if (double.IsNaN(fit) || double.IsInfinity(fit) || fit <= 0) fit = 1.0;
            fit = Math.Min(fit, 1.0);
            return Math.Max(MinZoom, fit);
        }

        private void ApplyFit()
        {
            if (_loaded == null) return;
            _fitMode = true;
            _pan = new Point(0, 0);
            _zoom = FitScale();
            ApplyTransform();
            UpdateZoomLabel();
        }

        private void SetActualSize()
        {
            if (_loaded == null) return;
            _fitMode = false;
            _zoom = 1.0;
            _pan = new Point(0, 0);
            ApplyTransform();
            UpdateZoomLabel();
        }

        private void ApplyTransform()
        {
            if (_scaleTransform == null) return;
            if (_imageCanvas != null && _viewerHost != null && _loaded != null)
            {
                Canvas.SetLeft(_imageView, (_viewerHost.ActualWidth - _loaded.Width) / 2.0);
                Canvas.SetTop(_imageView, (_viewerHost.ActualHeight - _loaded.Height) / 2.0);
            }
            _scaleTransform.ScaleX = _zoom;
            _scaleTransform.ScaleY = _zoom;
            _rotateTransform.Angle = _rotation;
            _translateTransform.X = _pan.X;
            _translateTransform.Y = _pan.Y;
        }

        private void ClampPan()
        {
            if (_loaded == null || _viewerHost == null)
            {
                _pan = new Point(0, 0);
                return;
            }
            double width = _loaded.Width;
            double height = _loaded.Height;
            if (((int)Math.Round(_rotation) % 180) != 0)
            {
                double temp = width;
                width = height;
                height = temp;
            }
            double displayedWidth = width * _zoom;
            double displayedHeight = height * _zoom;
            double maxX = Math.Max(0, (displayedWidth - _viewerHost.ActualWidth) / 2.0);
            double maxY = Math.Max(0, (displayedHeight - _viewerHost.ActualHeight) / 2.0);
            double x = Math.Max(-maxX, Math.Min(maxX, _pan.X));
            double y = Math.Max(-maxY, Math.Min(maxY, _pan.Y));
            _pan = new Point(x, y);
        }

        private void ZoomByFactor(double factor)
        {
            if (_loaded == null || _viewerHost == null) return;
            ZoomAt(new Point(_viewerHost.ActualWidth / 2.0, _viewerHost.ActualHeight / 2.0), factor);
        }

        private void ZoomAt(Point hostPoint, double factor)
        {
            if (_loaded == null || _viewerHost == null) return;
            double oldZoom = _zoom;
            double newZoom = Math.Max(MinZoom, Math.Min(MaxZoom, oldZoom * factor));
            if (Math.Abs(newZoom - oldZoom) < 0.000001) return;

            double k = newZoom / oldZoom;
            double centerX = _viewerHost.ActualWidth / 2.0;
            double centerY = _viewerHost.ActualHeight / 2.0;
            double pcx = hostPoint.X - centerX;
            double pcy = hostPoint.Y - centerY;
            double newX = pcx - k * (pcx - _pan.X);
            double newY = pcy - k * (pcy - _pan.Y);

            _zoom = newZoom;
            _fitMode = false;
            _pan = new Point(newX, newY);
            ClampPan();
            ApplyTransform();
            UpdateZoomLabel();
        }

        private void RotateRight()
        {
            RotateBy(90);
        }

        private void RotateLeft()
        {
            RotateBy(-90);
        }

        private void RotateBy(int delta)
        {
            if (_loaded == null) return;
            _rotation = (_rotation + delta) % 360;
            if (_rotation < 0) _rotation += 360;
            _pan = new Point(0, 0);
            if (_fitMode)
            {
                _zoom = FitScale();
            }
            ApplyTransform();
            UpdateZoomLabel();
        }

        private void ToggleFitActual()
        {
            if (_loaded == null) return;
            if (_fitMode || Math.Abs(_zoom - 1.0) < 0.005)
            {
                SetActualSize();
            }
            else
            {
                ApplyFit();
            }
        }

        private void OnViewerSizeChanged()
        {
            if (_loaded == null) return;
            if (_fitMode)
            {
                ApplyFit();
            }
            else
            {
                ClampPan();
                ApplyTransform();
            }
        }

        private void OnViewerMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_loaded == null || e.Delta == 0) return;
            double factor = Math.Pow(1.16, e.Delta / 120.0);
            ZoomAt(e.GetPosition(_viewerHost), factor);
            e.Handled = true;
        }

        private void OnViewerMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_loaded == null) return;
            FocusViewer();
            if (e.ClickCount == 2)
            {
                ToggleFitActual();
                e.Handled = true;
                return;
            }
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isPanning = true;
                _panStartPoint = e.GetPosition(_viewerHost);
                _panStartOffset = _pan;
                _viewerHost.CaptureMouse();
                Mouse.OverrideCursor = Cursors.SizeAll;
                e.Handled = true;
            }
        }

        private void OnViewerMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning || _loaded == null) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndPan();
                return;
            }
            Point current = e.GetPosition(_viewerHost);
            double dx = current.X - _panStartPoint.X;
            double dy = current.Y - _panStartPoint.Y;
            _pan = new Point(_panStartOffset.X + dx, _panStartOffset.Y + dy);
            ClampPan();
            ApplyTransform();
            e.Handled = true;
        }

        private void OnViewerMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPanning)
            {
                EndPan();
                e.Handled = true;
            }
        }

        private void EndPan()
        {
            if (!_isPanning) return;
            _isPanning = false;
            if (_viewerHost != null && _viewerHost.IsMouseCaptured)
            {
                _viewerHost.ReleaseMouseCapture();
            }
            if (!(_isFullscreen && _hudHidden))
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void OnViewerMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_selected == null) return;
            FocusViewer();
            ShowViewerContextMenu();
            e.Handled = true;
        }

        private void FocusViewer()
        {
            if (_viewerHost != null)
            {
                _viewerHost.Focus();
            }
        }

        // ── Контекстное меню просмотра ───────────────────────────────────────

        private void ShowViewerContextMenu()
        {
            if (_selected == null) return;
            ContextMenu menu = Ui.CreateContextMenu();
            bool hasImage = _loaded != null;

            MenuItem copyItem = Ui.AddMenuItem(menu, "Копировать изображение", "Ctrl+C", delegate { CopyCurrentImage(); });
            copyItem.IsEnabled = hasImage;
            Ui.AddMenuItem(menu, "Копировать путь", "Ctrl+Shift+C", delegate { CopyCurrentPath(); });
            MenuItem printItem = Ui.AddMenuItem(menu, "Отправить на печать…", "Ctrl+P", delegate { PrintCurrentImage(); });
            printItem.IsEnabled = hasImage;
            Ui.AddMenuSeparator(menu);

            MenuItem rotLeft = Ui.AddMenuItem(menu, "Повернуть влево", "Shift+R", delegate { RotateLeft(); });
            rotLeft.IsEnabled = hasImage;
            MenuItem rotRight = Ui.AddMenuItem(menu, "Повернуть вправо", "R", delegate { RotateRight(); });
            rotRight.IsEnabled = hasImage;
            Ui.AddMenuSeparator(menu);

            bool favorite = _settings.IsFavorite(_selected.Path);
            MenuItem favItem = Ui.AddMenuItem(menu,
                favorite ? "Убрать из избранного" : "Добавить в избранное", "Ctrl+D",
                delegate { ToggleFavorite(); });
            favItem.Tag = "favorite";
            Ui.AddMenuItem(menu, "Сведения о файле", "I", delegate { ToggleInfoPanel(); });
            Ui.AddMenuSeparator(menu);

            MenuItem wallpaper = Ui.AddMenuItem(menu, "Сделать фоном рабочего стола", null, delegate { SetAsWallpaper(); });
            wallpaper.IsEnabled = hasImage && Utils.IsWallpaperFormat(_selected.Path);
            MenuItem explorer = Ui.AddMenuItem(menu, "Показать в проводнике", null, delegate { OpenInExplorer(); });
            explorer.IsEnabled = File.Exists(_selected.Path);
            Ui.AddMenuSeparator(menu);

            Ui.AddMenuItem(menu, "Удалить в корзину", "Delete", delegate { RequestDeleteCurrent(); });

            _viewerContextMenu = menu;
            menu.PlacementTarget = _mainArea;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        // ── Сведения ─────────────────────────────────────────────────────────

        private void ToggleInfoPanel()
        {
            if (_selected == null || _isFullscreen) return;
            SetInfoVisible(!_infoVisible, true);
        }

        private void SetInfoVisible(bool visible, bool animate)
        {
            _infoVisible = visible;
            bool show = visible && _selected != null && !_isFullscreen;
            _detailsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            UpdateInfoButtonVisual();
            if (show)
            {
                UpdateDetailsPanel();
            }
            if (_fitMode && _loaded != null)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_fitMode && _loaded != null) ApplyFit();
                }), DispatcherPriority.Loaded);
            }
        }

        private void UpdateInfoButtonVisual()
        {
            if (_icoInfo == null) return;
            bool active = _infoVisible && !_isFullscreen && _selected != null;
            if (active)
            {
                _icoInfo.Foreground = Theme.Brush("Accent");
            }
            else
            {
                _icoInfo.ClearValue(Control.ForegroundProperty);
            }
        }

        // ── Полный экран и HUD ───────────────────────────────────────────────

        private void ToggleFullscreen()
        {
            if (_isFullscreen)
            {
                ExitFullscreen();
            }
            else
            {
                EnterFullscreen(false);
            }
        }

        private void EnterFullscreen(bool forSlideshow)
        {
            if (_isFullscreen) return;
            if (_overlayLayer.Visibility == Visibility.Visible)
            {
                HideSettings();
                HideConfirm();
            }
            if (_dropOverlay.Visibility == Visibility.Visible)
            {
                _dropOverlay.Visibility = Visibility.Collapsed;
            }

            _preFsState = WindowState;
            _preFsRect = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height)
                : RestoreBounds;
            _preFsInfo = _infoVisible;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            Rect monitorPx = Native.GetMonitorBounds(hwnd);
            PresentationSource source = PresentationSource.FromVisual(this);
            Rect monitorDip = monitorPx;
            if (source != null && source.CompositionTarget != null)
            {
                Matrix m = source.CompositionTarget.TransformFromDevice;
                Point topLeft = m.Transform(new Point(monitorPx.Left, monitorPx.Top));
                Point bottomRight = m.Transform(new Point(monitorPx.Right, monitorPx.Bottom));
                monitorDip = new Rect(topLeft, bottomRight);
            }

            _isFullscreen = true;
            _hudHidden = false;
            if (_infoVisible)
            {
                SetInfoVisible(false, false);
            }

            _titleBar.Visibility = Visibility.Collapsed;
            ApplySidebarState();

            WindowState = WindowState.Normal;
            ResizeMode = ResizeMode.NoResize;
            ApplyWindowChrome(true);
            Topmost = true;
            Left = monitorDip.Left;
            Top = monitorDip.Top;
            Width = monitorDip.Width;
            Height = monitorDip.Height;
            Native.SetRoundedCorners(hwnd, false);

            ShowHud();
            if (!forSlideshow)
            {
                ShowToast("Полноэкранный режим · F11 или Esc — выйти");
            }
            FocusViewer();
        }

        private void ExitFullscreen()
        {
            if (!_isFullscreen) return;
            StopSlideshowInternal();

            _isFullscreen = false;
            _hudHidden = false;
            _hudVersion++;
            _hudTimer.Stop();
            Mouse.OverrideCursor = null;
            if (_isPanning)
            {
                EndPan();
            }

            Topmost = false;
            ResizeMode = ResizeMode.CanResize;
            ApplyWindowChrome(false);

            _titleBar.Visibility = Visibility.Visible;
            ApplySidebarState();

            WindowState = WindowState.Normal;
            Left = _preFsRect.Left;
            Top = _preFsRect.Top;
            Width = _preFsRect.Width;
            Height = _preFsRect.Height;
            if (_preFsState == WindowState.Maximized)
            {
                WindowState = WindowState.Maximized;
            }

            Native.SetRoundedCorners(new WindowInteropHelper(this).Handle, true);
            if (_preFsInfo && _selected != null)
            {
                SetInfoVisible(true, false);
            }

            UpdateAllUi();
            FocusViewer();
        }

        private void StartHudTimer()
        {
            _hudTimer.Stop();
            _hudTimer.Interval = TimeSpan.FromMilliseconds(2600);
            int version = ++_hudVersion;
            _hudTimer.Tag = version;
            _hudTimer.Start();
        }

        private void OnHudTimerTick()
        {
            if (!_isFullscreen)
            {
                _hudTimer.Stop();
                return;
            }
            if (_toolbar != null && _toolbar.IsMouseOver)
            {
                StartHudTimer();
                return;
            }
            HideHud();
        }

        private void NotifyMouseMoved()
        {
            if (!_isFullscreen) return;
            if (_hudHidden || !_hudTimer.IsEnabled)
            {
                ShowHud();
            }
            else
            {
                StartHudTimer();
            }
        }

        private void ShowHud()
        {
            if (!_isFullscreen) return;
            _hudHidden = false;
            bool hasSelection = _selected != null;
            if (_toolbar != null)
            {
                _toolbar.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
                _statusBar.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
            }
            Mouse.OverrideCursor = _isPanning ? Cursors.SizeAll : null;
            StartHudTimer();
        }

        private void HideHud()
        {
            if (!_isFullscreen) return;
            _hudHidden = true;
            _hudTimer.Stop();
            if (_toolbar != null)
            {
                _toolbar.Visibility = Visibility.Collapsed;
                _statusBar.Visibility = Visibility.Collapsed;
            }
            Mouse.OverrideCursor = Cursors.None;
        }

        // ── Слайд-шоу ────────────────────────────────────────────────────────

        private void ToggleSlideshow()
        {
            if (_selected == null) return;
            if (!_slideshowActive)
            {
                _slideshowActive = true;
                _slideshowPaused = false;
                if (!_isFullscreen)
                {
                    EnterFullscreen(true);
                }
                _slideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.SlideshowSeconds));
                _slideTimer.Start();
                UpdateSlideshowButton();
                UpdateToolbarState();
                ShowHud();
                ShowToast("Слайд-шоу запущено · F5 — пауза, Esc — выход");
                FocusViewer();
            }
            else
            {
                ToggleSlideshowPause();
            }
        }

        private void ToggleSlideshowPause()
        {
            if (!_slideshowActive) return;
            _slideshowPaused = !_slideshowPaused;
            if (_slideshowPaused)
            {
                _slideTimer.Stop();
                ShowToast("Слайд-шоу на паузе");
            }
            else
            {
                _slideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.SlideshowSeconds));
                _slideTimer.Start();
                ShowToast("Слайд-шоу продолжено");
            }
            UpdateSlideshowButton();
            if (_isFullscreen)
            {
                ShowHud();
            }
        }

        private void StopSlideshowInternal()
        {
            _slideshowActive = false;
            _slideshowPaused = false;
            if (_slideTimer != null) _slideTimer.Stop();
            UpdateSlideshowButton();
        }

        private void ApplySlideshowInterval()
        {
            if (_slideshowActive && !_slideshowPaused)
            {
                _slideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.SlideshowSeconds));
            }
        }
    }
}
