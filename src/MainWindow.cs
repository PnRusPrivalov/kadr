using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Kadr
{
    public sealed partial class MainWindow : Window
    {
        private enum SourceTab
        {
            Folder,
            Favorites,
            Recent
        }

        private readonly AppSettings _settings;
        private readonly string _initialPath;

        // Корневые элементы
        private Grid _root;
        private Grid _titleBar;
        private Button _btnTheme;
        private Button _btnSettings;
        private Button _btnMin;
        private Button _btnMax;
        private Button _btnClose;
        private IconGlyph _themeIcon;
        private Grid _content;
        private ColumnDefinition _sidebarCol;
        private Border _sidebar;
        private Border _sidebarExpandHost;
        private Button _btnSidebarExpand;
        private bool _sidebarCollapsed;
        private Grid _mainArea;
        private Border _detailsPanel;
        private Grid _overlayLayer;
        private Grid _settingsOverlay;
        private Grid _confirmOverlay;
        private Grid _dropOverlay;

        // Состояние
        private bool _infoVisible;
        private bool _isFullscreen;
        private bool _autoInfoApplied;
        private bool _startupComplete;

        // Коллекции и вкладки
        private SourceTab _tab = SourceTab.Folder;
        private string _folderPath;
        private List<ImageItem> _folderAll = new List<ImageItem>();
        private List<ImageItem> _favoritesAll = new List<ImageItem>();
        private List<ImageItem> _recentsAll = new List<ImageItem>();
        private List<ImageItem> _sourceItems = new List<ImageItem>();
        private List<ImageItem> _viewItems = new List<ImageItem>();
        private ImageItem _selected;
        private bool _suppressSelectionChanged;
        private bool _suppressFilter;
        private string _searchText = string.Empty;

        // Таймеры и фокус
        private DispatcherTimer _hudTimer;
        private DispatcherTimer _toastTimer;
        private DispatcherTimer _gifTimer;
        private DispatcherTimer _loadDelayTimer;
        private int _hudVersion;
        private int _toastVersion;

        // Видеовыход
        private Image _imageView;
        private Canvas _imageCanvas;
        private ScaleTransform _scaleTransform;
        private RotateTransform _rotateTransform;
        private TranslateTransform _translateTransform;
        private double _zoom = 1.0;
        private double _rotation;
        private Point _pan;
        private bool _fitMode = true;
        private bool _isPanning;
        private Point _panStartPoint;
        private Point _panStartOffset;
        private LoadedImage _loaded;
        private bool _loadFailed;
        private bool _loadingInProgress;
        private int _loadVersion;
        private int _gifFrameIndex;
        private bool _hudHidden;

        public MainWindow(AppSettings settings, string initialPath)
        {
            _settings = settings;
            _initialPath = initialPath;

            Title = "Кадр — просмотр изображений";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Background = Theme.Brush("WindowBg");
            FontFamily = Ui.FontText;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            MinWidth = 1100;
            MinHeight = 660;
            ApplyInitialBounds();
            ApplyWindowChrome(false);

            Resources[typeof(ScrollBar)] = Ui.ScrollBarStyle;
            Resources["ScrollThumb"] = Theme.Brush("ScrollThumb");
            Resources["ScrollThumbHover"] = Theme.Brush("ScrollThumbHover");

            BuildUi();
            _sidebarCollapsed = _settings.SidebarCollapsed;
            ApplySidebarState();
            InitTimers();

            Theme.Changed += OnThemeChanged;
            Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;
            StateChanged += OnWindowStateChanged;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewMouseMove += OnWindowPreviewMouseMove;
            Deactivated += OnWindowDeactivated;
            AllowDrop = true;
            DragEnter += OnWindowDragEnter;
            DragOver += OnWindowDragOver;
            DragLeave += OnWindowDragLeave;
            Drop += OnWindowDrop;
        }

        // ── Инициализация окна ───────────────────────────────────────────────

        private void ApplyInitialBounds()
        {
            Rect area = SystemParameters.WorkArea;
            double width = Math.Min(1360, Math.Max(900, area.Width - 40));
            double height = Math.Min(860, Math.Max(600, area.Height - 40));
            width = Math.Min(width, area.Width);
            height = Math.Min(height, area.Height);
            if (width < MinWidth) MinWidth = Math.Max(900, width);
            if (height < MinHeight) MinHeight = Math.Max(600, height);
            Width = width;
            Height = height;
            Left = area.Left + (area.Width - width) / 2.0;
            Top = area.Top + (area.Height - height) / 2.0;
        }

        private void ApplyWindowChrome(bool fullscreen)
        {
            var chrome = new WindowChrome
            {
                CaptionHeight = fullscreen ? 0 : 50,
                ResizeBorderThickness = fullscreen ? new Thickness(0) : new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);
        }

        private void BuildUi()
        {
            _root = new Grid { Background = Theme.Brush("WindowBg") };
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _titleBar = BuildTitleBar();
            Grid.SetRow(_titleBar, 0);
            _root.Children.Add(_titleBar);

            _content = new Grid();
            _content.ColumnDefinitions.Add(_sidebarCol = new ColumnDefinition { Width = new GridLength(284) });
            _content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(_content, 1);
            _root.Children.Add(_content);

            _sidebar = BuildSidebar();
            Grid.SetColumn(_sidebar, 0);
            _content.Children.Add(_sidebar);

            _mainArea = new Grid
            {
                Background = Theme.ViewerBackground,
                ClipToBounds = true
            };
            Grid.SetColumn(_mainArea, 1);
            _content.Children.Add(_mainArea);
            BuildViewer();

            _detailsPanel = BuildDetailsPanel();
            Grid.SetColumn(_detailsPanel, 2);
            _detailsPanel.Visibility = Visibility.Collapsed;
            _content.Children.Add(_detailsPanel);

            _overlayLayer = new Grid
            {
                Visibility = Visibility.Collapsed,
                Background = Brushes.Transparent
            };
            Grid.SetRowSpan(_overlayLayer, 2);
            Panel.SetZIndex(_overlayLayer, 60);
            WindowChrome.SetIsHitTestVisibleInChrome(_overlayLayer, true);
            _settingsOverlay = BuildSettingsOverlay();
            _overlayLayer.Children.Add(_settingsOverlay);
            _confirmOverlay = BuildConfirmOverlay();
            _overlayLayer.Children.Add(_confirmOverlay);
            _root.Children.Add(_overlayLayer);

            _dropOverlay = BuildDropOverlay();
            Grid.SetRowSpan(_dropOverlay, 2);
            Panel.SetZIndex(_dropOverlay, 90);
            WindowChrome.SetIsHitTestVisibleInChrome(_dropOverlay, true);
            _root.Children.Add(_dropOverlay);

            Content = _root;
        }

        private Grid BuildTitleBar()
        {
            var bar = new Grid
            {
                Height = 50,
                Background = Theme.Brush("WindowBg")
            };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Логотип и название
            var brand = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 0, 0)
            };

            var logoBrush = new LinearGradientBrush(
                Color.FromRgb(0x6C, 0x8B, 0xFF), Color.FromRgb(0x9D, 0x6B, 0xFF),
                new Point(0, 0), new Point(1, 1));
            logoBrush.Freeze();
            var logo = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = logoBrush,
                Effect = Ui.Shadow(12, 3, 0.35),
                Child = Ui.Icon("image", 17, 2.0, false, null)
            };
            ((IconGlyph)logo.Child).Foreground = Brushes.White;
            brand.Children.Add(logo);

            TextBlock name = Ui.Text("Кадр", 15.5, FontWeights.SemiBold, "TextPrimary");
            name.FontFamily = Ui.FontDisplay;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(10, 0, 0, 0);
            brand.Children.Add(name);

            var divider = new Border
            {
                Width = 1,
                Height = 15,
                Background = Theme.Brush("Border"),
                Margin = new Thickness(11, 0, 11, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            brand.Children.Add(divider);

            TextBlock subtitle = Ui.Text("просмотр изображений", 12, FontWeights.Normal, "TextTertiary");
            subtitle.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(subtitle);

            Grid.SetColumn(brand, 0);
            bar.Children.Add(brand);

            // Кнопки справа
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };

            _btnTheme = Ui.IconButton("sun", "Светлая тема", 17, 34, 1.8);
            _themeIcon = (IconGlyph)_btnTheme.Content;
            _btnTheme.Click += delegate { ToggleTheme(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnTheme, true);
            actions.Children.Add(_btnTheme);

            _btnSettings = Ui.IconButton("settings", "Настройки", 18, 34, 1.8);
            _btnSettings.Click += delegate { ShowSettings(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnSettings, true);
            actions.Children.Add(_btnSettings);

            var divider2 = new Border
            {
                Width = 1,
                Height = 20,
                Background = Theme.Brush("Border"),
                Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            actions.Children.Add(divider2);

            _btnMin = Ui.WindowButton("minimize", false, "Свернуть");
            _btnMin.Click += delegate { WindowState = WindowState.Minimized; };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnMin, true);
            actions.Children.Add(_btnMin);

            _btnMax = Ui.WindowButton("maximize", false, "Развернуть");
            _btnMax.Click += delegate
            {
                if (_isFullscreen) return;
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnMax, true);
            actions.Children.Add(_btnMax);

            _btnClose = Ui.WindowButton("close", true, "Закрыть");
            _btnClose.Click += delegate { Close(); };
            WindowChrome.SetIsHitTestVisibleInChrome(_btnClose, true);
            actions.Children.Add(_btnClose);

            Grid.SetColumn(actions, 2);
            bar.Children.Add(actions);

            var bottomLine = new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Theme.Brush("BorderSubtle"),
                IsHitTestVisible = false
            };
            Grid.SetColumnSpan(bottomLine, 3);
            bar.Children.Add(bottomLine);

            return bar;
        }

        private void InitTimers()
        {
            _hudTimer = new DispatcherTimer();
            _hudTimer.Tick += delegate { OnHudTimerTick(); };

            _toastTimer = new DispatcherTimer();
            _toastTimer.Tick += delegate { HideToastAnimated(); };

            _gifTimer = new DispatcherTimer();
            _gifTimer.Tick += delegate { OnGifTick(); };

            _loadDelayTimer = new DispatcherTimer();
            _loadDelayTimer.Interval = TimeSpan.FromMilliseconds(140);
            _loadDelayTimer.Tick += delegate
            {
                _loadDelayTimer.Stop();
                if (_loadingInProgress && _loadingPill != null && _selected != null && _overlayLayer.Visibility != Visibility.Visible)
                {
                    _loadingPill.Visibility = Visibility.Visible;
                }
            };

            _slideTimer = new DispatcherTimer();
            _slideTimer.Tick += delegate
            {
                if (_slideshowActive && !_slideshowPaused)
                {
                    NextImage(true, false);
                }
            };
        }

        // ── События окна ─────────────────────────────────────────────────────

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            Native.SetRoundedCorners(hwnd, true);
            Native.SetImmersiveDarkMode(hwnd, Theme.IsDark);
        }

        private void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            _startupComplete = true;
            UpdateThemeControls();

            if (!string.IsNullOrEmpty(_initialPath))
            {
                OpenPath(_initialPath, true);
            }
            else
            {
                _tab = SourceTab.Folder;
                RebuildSourceItems();
                UpdateTabUi();
                ApplyFilter(null, false);
            }

            if (_viewItems.Count == 0)
            {
                UpdateEmptyStateForTab();
            }

            // Фокус на просмотр, чтобы стрелки и пробел сразу работали.
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_viewerHost != null)
                {
                    _viewerHost.Focus();
                }
            }), DispatcherPriority.ApplicationIdle);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _hudTimer.Stop();
            _toastTimer.Stop();
            _gifTimer.Stop();
            _loadDelayTimer.Stop();
            _slideTimer.Stop();
            CancelSearchTimer();
            Theme.Changed -= OnThemeChanged;
            _settings.Save();
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (_btnMax == null || _isFullscreen) return;
            bool maximized = WindowState == WindowState.Maximized;
            _btnMax.Content = Ui.Icon(maximized ? "restore" : "maximize", 15, 1.7, false, null);
            TipButton(_btnMax, maximized ? "Восстановить" : "Развернуть");
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (_dropOverlay != null && _dropOverlay.Visibility == Visibility.Visible)
            {
                _dropOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void OnWindowPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isFullscreen)
            {
                NotifyMouseMoved();
            }
        }

        private static void TipButton(Button button, string text)
        {
            button.ToolTip = new ToolTip { Content = text, Style = Ui.ToolTipStyle };
        }

        // ── Тема ─────────────────────────────────────────────────────────────

        private void ToggleTheme()
        {
            _settings.DarkTheme = !_settings.DarkTheme;
            Theme.Apply(_settings.DarkTheme, true);
            _settings.Save();
            UpdateThemeControls();
        }

        private void UpdateThemeControls()
        {
            if (_btnTheme == null) return;
            _themeIcon = (IconGlyph)_btnTheme.Content;
            _themeIcon.Data = Icons.Get(Theme.IsDark ? "sun" : "moon");
            TipButton(_btnTheme, Theme.IsDark ? "Светлая тема" : "Тёмная тема");
            if (_titleBar != null)
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle != IntPtr.Zero)
                {
                    Native.SetImmersiveDarkMode(handle, Theme.IsDark);
                }
            }
            UpdateThemeCards();
        }

        private void OnThemeChanged()
        {
            UpdateThemeControls();
            // Перерисовываем иконки, у которых цвет задан локально.
            RefreshLocalIconColors();
            if (_emptyIllustration != null)
            {
                _emptyIllustration.InvalidateVisual();
            }
        }

        // ── Клавиатура ───────────────────────────────────────────────────────

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_confirmOverlay != null && _confirmOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape)
                {
                    HideConfirm();
                    e.Handled = true;
                }
                return;
            }
            if (_settingsOverlay != null && _settingsOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape)
                {
                    HideSettings();
                    e.Handled = true;
                }
                return;
            }

            if (e.Key == Key.Escape)
            {
                if (_isFullscreen)
                {
                    ExitFullscreen();
                    e.Handled = true;
                    return;
                }
                if (_searchBox != null && _searchBox.IsKeyboardFocusWithin)
                {
                    _searchBox.Text = string.Empty;
                    Keyboard.ClearFocus();
                    FocusViewer();
                    e.Handled = true;
                    return;
                }
                return;
            }

            if (e.Key == Key.F11)
            {
                ToggleFullscreen();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F5)
            {
                ToggleSlideshow();
                e.Handled = true;
                return;
            }

            // Ввод в строке поиска не должен перехватываться горячими клавишами.
            if (_searchBox != null && _searchBox.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.Enter)
                {
                    FocusViewer();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    FocusList();
                    e.Handled = true;
                }
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;

            if (mods == ModifierKeys.Control && e.Key == Key.P)
            {
                PrintCurrentImage();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.O)
            {
                OpenFileDialog();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.O)
            {
                OpenFolderFromDialog();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.B)
            {
                ToggleSidebar();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.D)
            {
                ToggleFavorite();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.C)
            {
                CopyCurrentImage();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
            {
                CopyCurrentPath();
                e.Handled = true;
                return;
            }

            bool plainOrShift = mods == ModifierKeys.None || mods == ModifierKeys.Shift;
            if (!plainOrShift)
            {
                return;
            }

            if (_isFullscreen)
            {
                ShowHud();
            }

            switch (e.Key)
            {
                case Key.Left:
                case Key.PageUp:
                    PreviousImage(false, true);
                    e.Handled = true;
                    break;
                case Key.Right:
                case Key.PageDown:
                    NextImage(_slideshowActive, true);
                    e.Handled = true;
                    break;
                case Key.Home:
                    GoFirst();
                    e.Handled = true;
                    break;
                case Key.End:
                    GoLast();
                    e.Handled = true;
                    break;
                case Key.Space:
                    if (_slideshowActive)
                    {
                        ToggleSlideshowPause();
                    }
                    else
                    {
                        NextImage(false, true);
                    }
                    e.Handled = true;
                    break;
                case Key.Add:
                case Key.OemPlus:
                    ZoomByFactor(1.2);
                    e.Handled = true;
                    break;
                case Key.Subtract:
                case Key.OemMinus:
                    ZoomByFactor(1.0 / 1.2);
                    e.Handled = true;
                    break;
                case Key.D0:
                case Key.NumPad0:
                    ApplyFit();
                    e.Handled = true;
                    break;
                case Key.D1:
                case Key.NumPad1:
                    SetActualSize();
                    e.Handled = true;
                    break;
                case Key.R:
                    if (mods == ModifierKeys.Shift) RotateLeft(); else RotateRight();
                    e.Handled = true;
                    break;
                case Key.I:
                    ToggleInfoPanel();
                    e.Handled = true;
                    break;
                case Key.Delete:
                    RequestDeleteCurrent();
                    e.Handled = true;
                    break;
            }
        }

        // ── Открытие файлов и папок ──────────────────────────────────────────

        private void OpenFileDialog()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Открыть изображение",
                Filter = Utils.ImagesDialogFilter,
                CheckFileExists = true,
                Multiselect = false
            };
            string start = GetDialogStartFolder();
            if (!string.IsNullOrEmpty(start))
            {
                dialog.InitialDirectory = start;
            }
            bool? result = dialog.ShowDialog(this);
            if (result == true)
            {
                OpenPath(dialog.FileName, true);
            }
        }

        private void OpenFolderFromDialog()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Выберите папку с изображениями";
                dialog.ShowNewFolderButton = false;
                string start = GetDialogStartFolder();
                if (!string.IsNullOrEmpty(start))
                {
                    dialog.SelectedPath = start;
                }
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    OpenFolder(dialog.SelectedPath);
                }
            }
        }

        private string GetDialogStartFolder()
        {
            try
            {
                if (!string.IsNullOrEmpty(_folderPath) && Directory.Exists(_folderPath))
                {
                    return _folderPath;
                }
                if (_selected != null && Directory.Exists(_selected.DirectoryPath))
                {
                    return _selected.DirectoryPath;
                }
                string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (Directory.Exists(pictures))
                {
                    return pictures;
                }
            }
            catch
            {
            }
            return null;
        }

        /// <summary>Открывает файл или папку. Возвращает true, если путь удалось обработать.</summary>
        private bool OpenPath(string path, bool notifyErrors)
        {
            if (string.IsNullOrEmpty(path) || path.Trim().Length == 0)
            {
                return false;
            }
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path.Trim().Trim('"'));
            }
            catch
            {
                if (notifyErrors) ShowToast("Некорректный путь к файлу", true);
                return false;
            }

            try
            {
                if (Directory.Exists(fullPath))
                {
                    OpenFolder(fullPath);
                    return true;
                }
                if (File.Exists(fullPath))
                {
                    if (!Utils.IsSupportedFile(fullPath))
                    {
                        if (notifyErrors)
                        {
                            string ext = Path.GetExtension(fullPath);
                            ShowToast("Формат «" + (string.IsNullOrEmpty(ext) ? "без расширения" : ext) + "» не поддерживается", true);
                        }
                        return false;
                    }
                    OpenFolderInternal(Path.GetDirectoryName(fullPath), fullPath);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                if (notifyErrors) ShowToast("Не удалось открыть файл или папку", true);
                return false;
            }

            if (notifyErrors) ShowToast("Файл или папка не найдены", true);
            return false;
        }

        private void OpenFolder(string folder)
        {
            OpenFolderInternal(folder, null);
        }

        private void OpenFolderInternal(string folder, string selectPath)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                ShowToast("Папка недоступна", true);
                return;
            }

            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                _folderPath = folder;
                _folderAll = ImageLoader.ScanFolder(folder, _settings.SortMode);
                _tab = SourceTab.Folder;
                ClearSearchInternal();
                _sourceItems = new List<ImageItem>(_folderAll);
                UpdateTabUi();
                ApplyFilter(selectPath, true);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }

            if (_folderAll.Count == 0)
            {
                ShowToast("В этой папке не найдено изображений", false);
            }
        }

        // ── Навигация по коллекции ───────────────────────────────────────────

        private void NextImage(bool wrap, bool addRecent)
        {
            if (_viewItems.Count == 0) return;
            int index = IndexOfPath(_viewItems, _selected != null ? _selected.Path : null);
            int next = index + 1;
            if (next >= _viewItems.Count)
            {
                if (!wrap) return;
                next = 0;
            }
            if (next < 0) next = 0;
            SelectItem(_viewItems[next], addRecent && _tab == SourceTab.Folder, false);
        }

        private void PreviousImage(bool wrap, bool addRecent)
        {
            if (_viewItems.Count == 0) return;
            int index = IndexOfPath(_viewItems, _selected != null ? _selected.Path : null);
            int prev = index - 1;
            if (index < 0) prev = wrap ? _viewItems.Count - 1 : -1;
            if (prev < 0)
            {
                if (!wrap) return;
                prev = _viewItems.Count - 1;
            }
            SelectItem(_viewItems[prev], addRecent && _tab == SourceTab.Folder, false);
        }

        private void GoFirst()
        {
            if (_viewItems.Count == 0) return;
            SelectItem(_viewItems[0], _tab == SourceTab.Folder, false);
        }

        private void GoLast()
        {
            if (_viewItems.Count == 0) return;
            SelectItem(_viewItems[_viewItems.Count - 1], _tab == SourceTab.Folder, false);
        }

        // ── Действия с текущим файлом ────────────────────────────────────────

        private void CopyCurrentImage()
        {
            BitmapSource frame = _imageView != null ? _imageView.Source as BitmapSource : null;
            if (frame == null)
            {
                ShowToast("Нет изображения для копирования", true);
                return;
            }
            try
            {
                Clipboard.SetImage(frame);
                ShowToast("Изображение скопировано в буфер обмена");
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowToast("Не удалось скопировать изображение", true);
            }
        }

        private void CopyCurrentPath()
        {
            if (_selected == null) return;
            try
            {
                Clipboard.SetText(_selected.Path);
                ShowToast("Путь к файлу скопирован");
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowToast("Не удалось скопировать путь", true);
            }
        }

        private void OpenInExplorer()
        {
            if (_selected == null) return;
            try
            {
                if (!File.Exists(_selected.Path))
                {
                    ShowToast("Файл больше не существует", true);
                    return;
                }
                var info = new ProcessStartInfo("explorer.exe", "/select,\"" + _selected.Path + "\"");
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowToast("Не удалось открыть проводник", true);
            }
        }

        private void SetAsWallpaper()
        {
            if (_selected == null) return;
            if (!Utils.IsWallpaperFormat(_selected.Path))
            {
                ShowToast("Этот формат нельзя установить фоном рабочего стола", true);
                return;
            }
            if (Native.SetWallpaper(_selected.Path))
            {
                ShowToast("Фон рабочего стола изменён");
            }
            else
            {
                ShowToast("Не удалось установить фон рабочего стола", true);
            }
        }

        private void RequestDeleteCurrent()
        {
            if (_selected == null) return;
            if (_settings.ConfirmDelete)
            {
                ShowConfirmDelete(_selected);
            }
            else
            {
                DeleteItem(_selected);
            }
        }

        private void DeleteItem(ImageItem item)
        {
            if (item == null) return;
            string path = item.Path;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            bool moved = Native.MoveToRecycleBin(hwnd, path);
            if (!moved && File.Exists(path))
            {
                ShowToast("Не удалось переместить файл в корзину", true);
                return;
            }

            int oldIndex = IndexOfPath(_viewItems, path);
            _settings.RemoveFromAll(path);
            _settings.Save();

            _folderAll.RemoveAll(delegate(ImageItem x) { return PathEquals(x.Path, path); });
            _favoritesAll.RemoveAll(delegate(ImageItem x) { return PathEquals(x.Path, path); });
            _recentsAll.RemoveAll(delegate(ImageItem x) { return PathEquals(x.Path, path); });
            _sourceItems.RemoveAll(delegate(ImageItem x) { return PathEquals(x.Path, path); });
            _viewItems.RemoveAll(delegate(ImageItem x) { return PathEquals(x.Path, path); });

            StopGif();
            CancelPendingLoad();
            _loaded = null;
            _loadFailed = false;
            _imageView.Source = null;
            _imageView.Visibility = Visibility.Collapsed;

            ResetListItemsSource();

            ImageItem next = null;
            if (_viewItems.Count > 0)
            {
                if (oldIndex < 0) oldIndex = 0;
                if (oldIndex >= _viewItems.Count) oldIndex = _viewItems.Count - 1;
                next = _viewItems[oldIndex];
            }

            UpdateTabUi();
            // _selected всё ещё указывает на удалённый элемент — SelectItem загрузит следующий.
            _selected = null;
            SelectItem(next, false, false);
            ShowToast("Файл перемещён в корзину");
        }

        public void ShowUnexpectedError()
        {
            if (!_startupComplete) return;
            ShowToast("Произошла непредвиденная ошибка. Подробности записаны в error.log", true);
        }

        // ── Вспомогательные сравнения ────────────────────────────────────────

        internal static bool PathEquals(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        internal static int IndexOfPath(List<ImageItem> items, string path)
        {
            if (items == null || string.IsNullOrEmpty(path)) return -1;
            for (int i = 0; i < items.Count; i++)
            {
                if (PathEquals(items[i].Path, path))
                {
                    return i;
                }
            }
            return -1;
        }

        internal static ImageItem FindByPath(List<ImageItem> items, string path)
        {
            int index = IndexOfPath(items, path);
            return index >= 0 ? items[index] : null;
        }
    }
}
