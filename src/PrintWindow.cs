using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Printing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Kadr
{
    /// <summary>Окно печати «Кадр»: принтер, копии, страницы, раскладка, масштаб, ориентация, двусторонняя печать и предпросмотр.</summary>
    internal sealed class PrintDialogWindow : Window
    {
        public PrintJob Job { get; private set; }

        private readonly BitmapSource _source;
        private readonly double _rotation;
        private readonly PrintOptions _options = new PrintOptions();
        private readonly List<string> _printerNames = new List<string>();
        private readonly Dictionary<string, PrintQueue> _printerQueues = new Dictionary<string, PrintQueue>(StringComparer.OrdinalIgnoreCase);
        private readonly List<PaperSizeOption> _papers = new List<PaperSizeOption>(PrintEngine.StandardPapers);

        private BitmapSource _previewBitmap;
        private string _previewKey = "";
        private PrintLayoutResult _layout;
        private int _previewPage;
        private bool _updatingUi;
        private int _capsVersion;
        private string _capsKey = "";
        private Rect _imageablePortrait;
        private Rect _imageableLandscape;
        private bool _duplexSupported = true;
        private string _footerDefaultText = "Enter — печать · Esc — отмена";

        // Элементы управления
        private ComboBox _cmbPrinter;
        private ComboBox _cmbPaper;
        private ComboBox _cmbPosterCols;
        private ComboBox _cmbPosterRows;
        private ComboBox _cmbGridCols;
        private ComboBox _cmbGridRows;
        private Button _btnProperties;
        private Button _btnAdvanced;
        private TextBox _txtCopies;
        private TextBox _txtCustomScale;
        private TextBox _txtRange;
        private CheckBox _chkGray;
        private CheckBox _chkInkSave;
        private CheckBox _chkDuplex;
        private RadioButton _radPagesAll;
        private RadioButton _radPagesCurrent;
        private RadioButton _radPagesRange;
        private RadioButton _radScaleFit;
        private RadioButton _radScaleShrink;
        private RadioButton _radScaleActual;
        private RadioButton _radScaleCustom;
        private RadioButton _radDuplexLong;
        private RadioButton _radDuplexShort;
        private RadioButton _radOrientAuto;
        private RadioButton _radOrientPortrait;
        private RadioButton _radOrientLandscape;
        private readonly Button[] _modeButtons = new Button[4];
        private readonly StackPanel[] _modePanels = new StackPanel[4];
        private Grid _scalePanel;
        private StackPanel _orientPanel;
        private StackPanel _duplexEdgePanel;
        private TextBlock _lblScale;
        private TextBlock _lblPageSize;
        private TextBlock _lblPager;
        private TextBlock _lblTotal;
        private TextBlock _lblRangeError;
        private TextBlock _lblFooter;
        private Button _btnPrevPage;
        private Button _btnNextPage;
        private Button _btnPrint;
        private Button _btnCancel;
        private PrintPreviewView _preview;

        // ── Стили элементов (тёмная и светлая темы через динамические ресурсы) ──

        private static Style _checkStyle;
        private static Style _radioStyle;
        private static Style _textBoxStyle;
        private static Style _comboStyle;
        private static Style _comboItemStyle;
        private static bool _appResourcesReady;

        private static Style ParseStyle(string xaml)
        {
            Style style = (Style)XamlReader.Parse(xaml);
            style.Seal();
            return style;
        }

        private static void EnsureStyles()
        {
            if (!_appResourcesReady && Application.Current != null)
            {
                _appResourcesReady = true;
                ResourceDictionary r = Application.Current.Resources;
                r["PInput"] = Theme.Brush("InputBg");
                r["PBorder"] = Theme.Brush("Border");
                r["PText"] = Theme.Brush("TextPrimary");
                r["PText2"] = Theme.Brush("TextSecondary");
                r["PAccent"] = Theme.Brush("Accent");
                r["PSurface"] = Theme.Brush("Surface");
                r["PSelect"] = Theme.Brush("SelectionBg");
            }
            if (_checkStyle != null) return;

            _checkStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type CheckBox}'>
  <Setter Property='Foreground' Value='{DynamicResource PText}'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='VerticalContentAlignment' Value='Center'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type CheckBox}'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width='Auto'/>
            <ColumnDefinition Width='*'/>
          </Grid.ColumnDefinitions>
          <Border x:Name='Box' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource PInput}' BorderBrush='{DynamicResource PBorder}' BorderThickness='1.4' VerticalAlignment='Center' SnapsToDevicePixels='True'>
            <Path x:Name='Check' Data='M1.5 5.6 L4.8 8.9 L11 1.9' Stroke='White' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Width='13' Height='11' Stretch='Uniform' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='9,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Box' Property='Background' Value='{DynamicResource PAccent}'/>
            <Setter TargetName='Box' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
            <Setter TargetName='Check' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Box' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter Property='Opacity' Value='0.45'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

            _radioStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type RadioButton}'>
  <Setter Property='Foreground' Value='{DynamicResource PText}'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='VerticalContentAlignment' Value='Center'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type RadioButton}'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width='Auto'/>
            <ColumnDefinition Width='*'/>
          </Grid.ColumnDefinitions>
          <Border x:Name='Ring' Width='18' Height='18' CornerRadius='9' Background='{DynamicResource PInput}' BorderBrush='{DynamicResource PBorder}' BorderThickness='1.4' VerticalAlignment='Center' SnapsToDevicePixels='True'>
            <Ellipse x:Name='Dot' Width='8' Height='8' Fill='{DynamicResource PAccent}' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='8,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Ring' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
            <Setter TargetName='Dot' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Ring' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter Property='Opacity' Value='0.45'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

            _textBoxStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>
  <Setter Property='Foreground' Value='{DynamicResource PText}'/>
  <Setter Property='Background' Value='{DynamicResource PInput}'/>
  <Setter Property='BorderBrush' Value='{DynamicResource PBorder}'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='CaretBrush' Value='{DynamicResource PText}'/>
  <Setter Property='SelectionBrush' Value='{DynamicResource PAccent}'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Padding' Value='6,0,6,0'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type TextBox}'>
        <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' SnapsToDevicePixels='True'>
          <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter Property='Opacity' Value='0.45'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

            _comboStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ComboBox}'>
  <Setter Property='Foreground' Value='{DynamicResource PText}'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='MaxDropDownHeight' Value='280'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type ComboBox}'>
        <Grid>
          <ToggleButton Focusable='False' ClickMode='Press' Cursor='Hand' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='{x:Type ToggleButton}'>
                <Border x:Name='Bd' Background='{DynamicResource PInput}' BorderBrush='{DynamicResource PBorder}' BorderThickness='1' CornerRadius='8' SnapsToDevicePixels='True'>
                  <Path Data='M0 0 L4.5 4.5 L9 0' Stroke='{DynamicResource PText2}' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'>
                    <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
                  </Trigger>
                  <Trigger Property='IsChecked' Value='True'>
                    <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource PAccent}'/>
                  </Trigger>
                  <Trigger Property='IsEnabled' Value='False'>
                    <Setter Property='Opacity' Value='0.45'/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentStringFormat='{TemplateBinding SelectionBoxItemStringFormat}' Margin='10,0,28,0' VerticalAlignment='Center' HorizontalAlignment='Left'/>
          <Popup x:Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Background='{DynamicResource PSurface}' BorderBrush='{DynamicResource PBorder}' BorderThickness='1' CornerRadius='8' Margin='0,4,0,10' Padding='4' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
              <ScrollViewer VerticalScrollBarVisibility='Auto' SnapsToDevicePixels='True'>
                <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
              </ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

            _comboItemStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ComboBoxItem}'>
  <Setter Property='Foreground' Value='{DynamicResource PText}'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type ComboBoxItem}'>
        <Border x:Name='Bd' Background='Transparent' CornerRadius='6' Padding='9,6,9,6' SnapsToDevicePixels='True'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource PSelect}'/>
          </Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource PSelect}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        }

        // ── Создание окна ────────────────────────────────────────────────────

        public PrintDialogWindow(Window owner, BitmapSource source, double rotation, string filePath)
        {
            _source = source;
            _rotation = rotation;
            string fileName = string.IsNullOrEmpty(filePath) ? "" : Path.GetFileName(filePath);

            Owner = owner;
            Title = "Печать";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Theme.Brush("WindowBg");
            FontFamily = Ui.FontText;
            FontSize = 12.5;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            try { Icon = owner != null ? owner.Icon : null; }
            catch { }

            double workH = SystemParameters.WorkArea.Height;
            double h = Math.Min(700.0, workH - 36.0);
            if (h < 540.0) h = Math.Max(460.0, workH - 10.0);
            Width = 1000;
            Height = h;

            var chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);

            EnsureStyles();
            Resources[typeof(ScrollBar)] = Ui.ScrollBarStyle;
            Resources["ScrollThumb"] = Theme.Brush("ScrollThumb");
            Resources["ScrollThumbHover"] = Theme.Brush("ScrollThumbHover");
            Resources[typeof(CheckBox)] = _checkStyle;
            Resources[typeof(RadioButton)] = _radioStyle;
            Resources[typeof(TextBox)] = _textBoxStyle;
            Resources[typeof(ComboBox)] = _comboStyle;
            Resources[typeof(ComboBoxItem)] = _comboItemStyle;

            _options.Paper = _papers[0];

            BuildUi(fileName);
            LoadPrinters();
            BuildPreviewBitmap();
            RefreshModeUi();
            UpdateScaleInputs();
            UpdateDuplexInputs();
            RefreshAll();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Native.SetRoundedCorners(hwnd, true);
            }
            catch
            {
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _capsVersion++;
            base.OnClosed(e);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled) return;
            object focused = Keyboard.FocusedElement;
            ComboBox focusedCombo = focused as ComboBox;
            if (e.Key == Key.Escape)
            {
                if (focusedCombo != null && focusedCombo.IsDropDownOpen) return;
                e.Handled = true;
                Close();
            }
            else if (e.Key == Key.Enter)
            {
                if (focusedCombo != null || focused is ComboBoxItem) return;
                e.Handled = true;
                OnPrintClicked();
            }
        }

        // ── Построение интерфейса ────────────────────────────────────────────

        private void BuildUi(string fileName)
        {
            var root = new Border
            {
                Background = Theme.Brush("WindowBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });
            root.Child = grid;
            Content = root;

            // Заголовок
            var header = new Grid { Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titlePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
            titlePanel.Children.Add(Ui.Icon("printer", 18, 1.8, false, "Accent"));
            TextBlock title = Ui.Text("Печать", 16, FontWeights.SemiBold, "TextPrimary");
            title.Margin = new Thickness(10, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            titlePanel.Children.Add(title);
            if (!string.IsNullOrEmpty(fileName))
            {
                TextBlock fileLabel = Ui.Text(fileName, 12.5, FontWeights.Normal, "TextTertiary");
                fileLabel.Margin = new Thickness(12, 1, 0, 0);
                fileLabel.VerticalAlignment = VerticalAlignment.Center;
                fileLabel.TextTrimming = TextTrimming.CharacterEllipsis;
                fileLabel.MaxWidth = 520;
                titlePanel.Children.Add(fileLabel);
            }
            header.Children.Add(titlePanel);

            Button closeButton = new Button
            {
                Style = Ui.WindowButtonStyle,
                Width = 42,
                Height = 32,
                Content = Ui.Icon("close", 15, 1.7, false, null),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            closeButton.Click += delegate { Close(); };
            Grid.SetColumn(closeButton, 1);
            header.Children.Add(closeButton);

            var headerLine = new Border { Height = 1, Background = Theme.Brush("BorderSubtle"), VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            Grid.SetColumnSpan(headerLine, 2);
            header.Children.Add(headerLine);

            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); }
                    catch { }
                }
            };
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // Содержимое: слева параметры, справа предпросмотр
            var contentGrid = new Grid();
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            Grid.SetRow(contentGrid, 1);
            grid.Children.Add(contentGrid);
            contentGrid.Children.Add(BuildLeftPanel());
            Border right = BuildRightPanel();
            Grid.SetColumn(right, 1);
            contentGrid.Children.Add(right);

            // Нижняя панель
            var footer = new Border
            {
                Background = Theme.Brush("SidebarBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _lblFooter = Ui.Text(_footerDefaultText, 11.5, FontWeights.Normal, "TextTertiary");
            _lblFooter.VerticalAlignment = VerticalAlignment.Center;
            _lblFooter.Margin = new Thickness(20, 0, 0, 0);
            _lblFooter.TextTrimming = TextTrimming.CharacterEllipsis;
            footerGrid.Children.Add(_lblFooter);

            _btnCancel = Ui.SecondaryButton("Отмена", null, 38, 12.5);
            _btnCancel.Width = 112;
            _btnCancel.Margin = new Thickness(0, 0, 10, 0);
            _btnCancel.VerticalAlignment = VerticalAlignment.Center;
            _btnCancel.Click += delegate { Close(); };
            Grid.SetColumn(_btnCancel, 1);
            footerGrid.Children.Add(_btnCancel);

            _btnPrint = Ui.PrimaryButton("Печать", null, 38, 12.5);
            _btnPrint.Width = 132;
            _btnPrint.Margin = new Thickness(0, 0, 20, 0);
            _btnPrint.VerticalAlignment = VerticalAlignment.Center;
            _btnPrint.Click += delegate { OnPrintClicked(); };
            Grid.SetColumn(_btnPrint, 2);
            footerGrid.Children.Add(_btnPrint);

            footer.Child = footerGrid;
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);
        }

        private Border MakeSeparator()
        {
            return new Border
            {
                Height = 1,
                Background = Theme.Brush("BorderSubtle"),
                Margin = new Thickness(0, 12, 0, 12),
                IsHitTestVisible = false
            };
        }

        private static TextBlock SectionTitle(string text)
        {
            TextBlock block = Ui.Text(text, 13, FontWeights.SemiBold, "TextPrimary");
            block.Margin = new Thickness(0, 0, 0, 8);
            return block;
        }

        private static TextBlock InfoLabel(string text, string brushKey)
        {
            TextBlock block = Ui.Text(text, 12.5, FontWeights.Normal, brushKey);
            block.VerticalAlignment = VerticalAlignment.Center;
            return block;
        }

        private static RadioButton MakeRadio(string group, string text)
        {
            return new RadioButton
            {
                Content = text,
                GroupName = group,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };
        }

        private static ComboBox MakeSmallCombo(int from, int to, int selected)
        {
            var combo = new ComboBox { Width = 58, Height = 30, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            for (int i = from; i <= to; i++) combo.Items.Add(i);
            combo.SelectedItem = selected;
            return combo;
        }

        private static int ParseComboInt(object value, int fallback)
        {
            if (value is int) return (int)value;
            return fallback;
        }

        private ScrollViewer BuildLeftPanel()
        {
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false
            };
            var left = new StackPanel { Margin = new Thickness(22, 14, 16, 16) };
            scroll.Content = left;

            // 1. Принтер
            left.Children.Add(SectionTitle("Принтер"));
            var printerRow = new Grid();
            printerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            printerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            printerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _cmbPrinter = new ComboBox { Height = 34, VerticalAlignment = VerticalAlignment.Center };
            Ui.Tip(_cmbPrinter, "Принтер для печати");
            _cmbPrinter.SelectionChanged += OnPrinterChanged;
            printerRow.Children.Add(_cmbPrinter);

            _btnProperties = Ui.SecondaryButton("Свойства", null, 34, 12);
            _btnProperties.Margin = new Thickness(8, 0, 0, 0);
            _btnProperties.Click += delegate { OpenPrinterProperties(false); };
            Ui.Tip(_btnProperties, "Свойства принтера: порт, качество печати, дополнительные параметры");
            Grid.SetColumn(_btnProperties, 1);
            printerRow.Children.Add(_btnProperties);

            _btnAdvanced = Ui.SecondaryButton("Дополнительно", null, 34, 12);
            _btnAdvanced.Margin = new Thickness(6, 0, 0, 0);
            _btnAdvanced.Click += delegate { OpenPrinterProperties(true); };
            Ui.Tip(_btnAdvanced, "Параметры печати принтера (качество, лоток, тип бумаги и другие)");
            Grid.SetColumn(_btnAdvanced, 2);
            printerRow.Children.Add(_btnAdvanced);
            left.Children.Add(printerRow);

            // 2. Копии и режимы обработки
            left.Children.Add(MakeSeparator());
            var copiesRow = new WrapPanel { Orientation = Orientation.Horizontal };
            TextBlock copiesLabel = InfoLabel("Копии:", "TextSecondary");
            copiesLabel.Margin = new Thickness(0, 0, 8, 0);
            copiesRow.Children.Add(copiesLabel);
            Button copiesMinus = Ui.IconButton("minus", "Меньше копий", 12, 30, 1.9);
            copiesMinus.Click += delegate { ChangeCopies(-1); };
            copiesRow.Children.Add(copiesMinus);
            _txtCopies = new TextBox
            {
                Width = 46,
                Height = 30,
                Text = "1",
                TextAlignment = TextAlignment.Center,
                MaxLength = 2,
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Ui.Tip(_txtCopies, "Число копий (от 1 до 99)");
            _txtCopies.TextChanged += OnCopiesChanged;
            _txtCopies.LostKeyboardFocus += delegate
            {
                string normalized = _options.Copies.ToString(CultureInfo.InvariantCulture);
                if (_txtCopies.Text != normalized)
                {
                    _updatingUi = true;
                    _txtCopies.Text = normalized;
                    _updatingUi = false;
                }
            };
            copiesRow.Children.Add(_txtCopies);
            Button copiesPlus = Ui.IconButton("plus", "Больше копий", 12, 30, 1.9);
            copiesPlus.Click += delegate { ChangeCopies(1); };
            copiesRow.Children.Add(copiesPlus);

            _chkGray = new CheckBox { Content = "Печать в градациях серого (чёрно-белая)", Margin = new Thickness(18, 5, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Ui.Tip(_chkGray, "Преобразовать изображение в оттенки серого перед печатью");
            _chkGray.Checked += delegate { if (_updatingUi) return; _options.Grayscale = true; OnBitmapOptionsChanged(); };
            _chkGray.Unchecked += delegate { if (_updatingUi) return; _options.Grayscale = false; OnBitmapOptionsChanged(); };
            copiesRow.Children.Add(_chkGray);

            _chkInkSave = new CheckBox { Content = "Экономия чернил/тонера", Margin = new Thickness(14, 5, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Ui.Tip(_chkInkSave, "Изображение печатается светлее — расход чернил или тонера меньше");
            _chkInkSave.Checked += delegate { if (_updatingUi) return; _options.InkSaving = true; OnBitmapOptionsChanged(); };
            _chkInkSave.Unchecked += delegate { if (_updatingUi) return; _options.InkSaving = false; OnBitmapOptionsChanged(); };
            copiesRow.Children.Add(_chkInkSave);
            left.Children.Add(copiesRow);

            // 3. Страницы для печати
            left.Children.Add(MakeSeparator());
            left.Children.Add(SectionTitle("Страницы для печати"));
            var pagesRow = new Grid();
            pagesRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pagesRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pagesRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pagesRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _radPagesAll = MakeRadio("PgSel", "Все");
            _radPagesAll.IsChecked = true;
            _radPagesAll.Margin = new Thickness(0, 0, 18, 0);
            _radPagesAll.Checked += delegate
            {
                if (_updatingUi) return;
                _options.PageSelection = PrintPageSelection.All;
                _txtRange.IsEnabled = false;
                RefreshAll();
            };
            pagesRow.Children.Add(_radPagesAll);

            _radPagesCurrent = MakeRadio("PgSel", "Текущая страница");
            _radPagesCurrent.Margin = new Thickness(0, 0, 18, 0);
            Ui.Tip(_radPagesCurrent, "Напечатать только страницу, показанную в предпросмотре");
            _radPagesCurrent.Checked += delegate
            {
                if (_updatingUi) return;
                _options.PageSelection = PrintPageSelection.Current;
                _txtRange.IsEnabled = false;
                RefreshAll();
            };
            Grid.SetColumn(_radPagesCurrent, 1);
            pagesRow.Children.Add(_radPagesCurrent);

            _radPagesRange = MakeRadio("PgSel", "Страницы");
            _radPagesRange.Margin = new Thickness(0, 0, 10, 0);
            _radPagesRange.Checked += delegate
            {
                if (_updatingUi) return;
                _options.PageSelection = PrintPageSelection.Range;
                _txtRange.IsEnabled = true;
                _txtRange.Focus();
                _txtRange.SelectAll();
                RefreshAll();
            };
            Grid.SetColumn(_radPagesRange, 2);
            pagesRow.Children.Add(_radPagesRange);

            _txtRange = new TextBox { Width = 130, Height = 30, MaxLength = 60, IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            Ui.Tip(_txtRange, "Номера страниц через запятую или диапазоном, например: 1-3, 5");
            _txtRange.TextChanged += delegate { if (_updatingUi) return; _options.PageRange = _txtRange.Text; RefreshAll(); };
            Grid.SetColumn(_txtRange, 3);
            pagesRow.Children.Add(_txtRange);
            left.Children.Add(pagesRow);

            _lblRangeError = Ui.Text("", 11.5, FontWeights.Normal, "Danger");
            _lblRangeError.Margin = new Thickness(0, 6, 0, 0);
            _lblRangeError.TextWrapping = TextWrapping.Wrap;
            _lblRangeError.Visibility = Visibility.Collapsed;
            left.Children.Add(_lblRangeError);

            // 4. Настройка размера и обработка страниц
            left.Children.Add(MakeSeparator());
            left.Children.Add(SectionTitle("Настройка размера и обработка страниц"));

            var segBorder = new Border { Background = Theme.Brush("SegBg"), CornerRadius = new CornerRadius(10), Padding = new Thickness(3) };
            var segGrid = new Grid();
            for (int i = 0; i < 4; i++) segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[] modeTitles = { "Размер", "Постер", "Несколько", "Брошюра" };
            string[] modeTips =
            {
                "Одно изображение на листе",
                "Разбить изображение на несколько страниц (постер)",
                "Несколько копий изображения на одном листе",
                "Обложка брошюры: правая половина альбомного листа"
            };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                Button button = new Button
                {
                    Style = Ui.SegmentButtonStyle,
                    Content = modeTitles[i],
                    Height = 32,
                    FontSize = 12.5
                };
                Ui.Tip(button, modeTips[i]);
                button.Click += delegate { SelectLayout((PrintLayoutMode)index); };
                _modeButtons[i] = button;
                Grid.SetColumn(button, i);
                segGrid.Children.Add(button);
            }
            segBorder.Child = segGrid;
            left.Children.Add(segBorder);

            // Параметры выбранного режима
            var modeOptions = new Grid { Margin = new Thickness(2, 10, 0, 0) };
            for (int i = 0; i < 4; i++)
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed };
                _modePanels[i] = panel;
                modeOptions.Children.Add(panel);
            }
            _modePanels[0].Children.Add(InfoLabel("Изображение вписывается в лист выбранного формата.", "TextTertiary"));

            TextBlock posterLabel = InfoLabel("Разбить на:", "TextSecondary");
            _modePanels[1].Children.Add(posterLabel);
            _cmbPosterCols = MakeSmallCombo(1, 4, _options.PosterCols);
            Ui.Tip(_cmbPosterCols, "Частей по горизонтали");
            _cmbPosterCols.SelectionChanged += delegate
            {
                if (_updatingUi) return;
                _options.PosterCols = ParseComboInt(_cmbPosterCols.SelectedItem, 2);
                RefreshAll();
            };
            _modePanels[1].Children.Add(_cmbPosterCols);
            _modePanels[1].Children.Add(InfoLabel("×", "TextSecondary"));
            _cmbPosterRows = MakeSmallCombo(1, 4, _options.PosterRows);
            Ui.Tip(_cmbPosterRows, "Частей по вертикали");
            _cmbPosterRows.SelectionChanged += delegate
            {
                if (_updatingUi) return;
                _options.PosterRows = ParseComboInt(_cmbPosterRows.SelectedItem, 2);
                RefreshAll();
            };
            _modePanels[1].Children.Add(_cmbPosterRows);
            _modePanels[1].Children.Add(InfoLabel("страниц", "TextSecondary"));

            _modePanels[2].Children.Add(InfoLabel("Копий на листе:", "TextSecondary"));
            _cmbGridCols = MakeSmallCombo(1, 4, _options.GridCols);
            Ui.Tip(_cmbGridCols, "Столбцов на листе");
            _cmbGridCols.SelectionChanged += delegate
            {
                if (_updatingUi) return;
                _options.GridCols = ParseComboInt(_cmbGridCols.SelectedItem, 2);
                RefreshAll();
            };
            _modePanels[2].Children.Add(_cmbGridCols);
            _modePanels[2].Children.Add(InfoLabel("×", "TextSecondary"));
            _cmbGridRows = MakeSmallCombo(1, 4, _options.GridRows);
            Ui.Tip(_cmbGridRows, "Строк на листе");
            _cmbGridRows.SelectionChanged += delegate
            {
                if (_updatingUi) return;
                _options.GridRows = ParseComboInt(_cmbGridRows.SelectedItem, 2);
                RefreshAll();
            };
            _modePanels[2].Children.Add(_cmbGridRows);

            TextBlock bookletHint = Ui.Text("Лист складывается пополам: изображение печатается как обложка на правой половине альбомного листа.", 12, FontWeights.Normal, "TextTertiary");
            bookletHint.TextWrapping = TextWrapping.Wrap;
            bookletHint.MaxWidth = 560;
            bookletHint.VerticalAlignment = VerticalAlignment.Center;
            _modePanels[3].Children.Add(bookletHint);
            left.Children.Add(modeOptions);

            // Масштаб
            _scalePanel = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            _scalePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _scalePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _scalePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _scalePanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _radScaleFit = MakeRadio("ScSel", "Подогнать");
            _radScaleFit.IsChecked = true;
            Ui.Tip(_radScaleFit, "Вписать изображение в лист, при необходимости увеличивая или уменьшая его");
            _radScaleFit.Checked += delegate { if (_updatingUi) return; _options.ScaleMode = PrintScaleMode.Fit; UpdateScaleInputs(); RefreshAll(); };
            _scalePanel.Children.Add(_radScaleFit);

            _radScaleActual = MakeRadio("ScSel", "Реальный размер");
            Ui.Tip(_radScaleActual, "Печатать в масштабе 100 % (как на экране)");
            _radScaleActual.Checked += delegate { if (_updatingUi) return; _options.ScaleMode = PrintScaleMode.Actual; UpdateScaleInputs(); RefreshAll(); };
            Grid.SetColumn(_radScaleActual, 1);
            _scalePanel.Children.Add(_radScaleActual);

            _radScaleShrink = MakeRadio("ScSel", "Уменьшить большие до листа");
            _radScaleShrink.Margin = new Thickness(0, 9, 16, 0);
            Ui.Tip(_radScaleShrink, "Уменьшать только изображения, не помещающиеся на лист; остальные печатать в размере 100 %");
            _radScaleShrink.Checked += delegate { if (_updatingUi) return; _options.ScaleMode = PrintScaleMode.ShrinkLarge; UpdateScaleInputs(); RefreshAll(); };
            Grid.SetRow(_radScaleShrink, 1);
            _scalePanel.Children.Add(_radScaleShrink);

            var customPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) };
            _radScaleCustom = MakeRadio("ScSel", "Пользовательский масштаб:");
            _radScaleCustom.Margin = new Thickness(0, 0, 8, 0);
            Ui.Tip(_radScaleCustom, "Печатать с указанным масштабом в процентах от реального размера");
            _radScaleCustom.Checked += delegate { if (_updatingUi) return; _options.ScaleMode = PrintScaleMode.Custom; UpdateScaleInputs(); RefreshAll(); };
            customPanel.Children.Add(_radScaleCustom);
            _txtCustomScale = new TextBox { Width = 52, Height = 30, Text = "100", TextAlignment = TextAlignment.Center, MaxLength = 4, IsEnabled = false, VerticalAlignment = VerticalAlignment.Center };
            Ui.Tip(_txtCustomScale, "Масштаб в процентах (от 1 до 1000)");
            _txtCustomScale.TextChanged += OnCustomScaleChanged;
            _txtCustomScale.LostKeyboardFocus += delegate
            {
                string normalized = _options.CustomScalePercent.ToString(CultureInfo.InvariantCulture);
                if (_txtCustomScale.Text != normalized)
                {
                    _updatingUi = true;
                    _txtCustomScale.Text = normalized;
                    _updatingUi = false;
                }
            };
            customPanel.Children.Add(_txtCustomScale);
            TextBlock percent = InfoLabel("%", "TextSecondary");
            percent.Margin = new Thickness(6, 0, 0, 0);
            customPanel.Children.Add(percent);
            Grid.SetRow(customPanel, 1);
            Grid.SetColumn(customPanel, 1);
            _scalePanel.Children.Add(customPanel);
            left.Children.Add(_scalePanel);

            // Формат бумаги
            var paperRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            TextBlock paperLabel = InfoLabel("Формат бумаги:", "TextSecondary");
            paperLabel.Margin = new Thickness(0, 0, 10, 0);
            paperRow.Children.Add(paperLabel);
            _cmbPaper = new ComboBox { Width = 240, Height = 32, VerticalAlignment = VerticalAlignment.Center };
            foreach (PaperSizeOption paper in _papers) _cmbPaper.Items.Add(paper);
            _cmbPaper.SelectedIndex = 0;
            Ui.Tip(_cmbPaper, "Размер бумаги (листа), на котором печатается изображение");
            _cmbPaper.SelectionChanged += OnPaperChanged;
            paperRow.Children.Add(_cmbPaper);
            left.Children.Add(paperRow);

            // Ориентация
            _orientPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            TextBlock orientLabel = InfoLabel("Ориентация:", "TextSecondary");
            orientLabel.Margin = new Thickness(0, 0, 12, 0);
            _orientPanel.Children.Add(orientLabel);
            _radOrientAuto = MakeRadio("OrSel", "Авто");
            _radOrientAuto.IsChecked = true;
            Ui.Tip(_radOrientAuto, "Выбирать ориентацию листа автоматически по форме изображения");
            _radOrientAuto.Checked += delegate { if (_updatingUi) return; _options.Orientation = PrintOrientationMode.Auto; RefreshAll(); };
            _orientPanel.Children.Add(_radOrientAuto);
            _radOrientPortrait = MakeRadio("OrSel", "Книжная");
            _radOrientPortrait.Checked += delegate { if (_updatingUi) return; _options.Orientation = PrintOrientationMode.Portrait; RefreshAll(); };
            _orientPanel.Children.Add(_radOrientPortrait);
            _radOrientLandscape = MakeRadio("OrSel", "Альбомная");
            _radOrientLandscape.Margin = new Thickness(0);
            _radOrientLandscape.Checked += delegate { if (_updatingUi) return; _options.Orientation = PrintOrientationMode.Landscape; RefreshAll(); };
            _orientPanel.Children.Add(_radOrientLandscape);
            left.Children.Add(_orientPanel);

            // 5. Двусторонняя печать
            left.Children.Add(MakeSeparator());
            _chkDuplex = new CheckBox { Content = "Печать на обеих сторонах бумаги" };
            _chkDuplex.Checked += delegate
            {
                if (_updatingUi) return;
                _options.Duplex = true;
                UpdateDuplexInputs();
                RefreshAll();
            };
            _chkDuplex.Unchecked += delegate
            {
                if (_updatingUi) return;
                _options.Duplex = false;
                UpdateDuplexInputs();
                RefreshAll();
            };
            left.Children.Add(_chkDuplex);

            _duplexEdgePanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(27, 9, 0, 0) };
            _radDuplexLong = MakeRadio("DxSel", "Зеркальное отображение по длинному краю");
            _radDuplexLong.IsChecked = true;
            _radDuplexLong.Checked += delegate { if (_updatingUi) return; _options.DuplexShortEdge = false; };
            _duplexEdgePanel.Children.Add(_radDuplexLong);
            _radDuplexShort = MakeRadio("DxSel", "по короткому краю");
            _radDuplexShort.Margin = new Thickness(0);
            _radDuplexShort.Checked += delegate { if (_updatingUi) return; _options.DuplexShortEdge = true; };
            _duplexEdgePanel.Children.Add(_radDuplexShort);
            left.Children.Add(_duplexEdgePanel);

            return scroll;
        }

        private Border BuildRightPanel()
        {
            var panel = new Border
            {
                Background = Theme.Brush("SidebarBg"),
                BorderBrush = Theme.Brush("Border"),
                BorderThickness = new Thickness(1, 0, 0, 0)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.Child = grid;

            var info = new StackPanel { Margin = new Thickness(18, 16, 18, 0) };
            _lblScale = Ui.Text("Масштаб: 100%", 13, FontWeights.SemiBold, "TextPrimary");
            info.Children.Add(_lblScale);
            _lblPageSize = Ui.Text("210 × 297 мм", 12, FontWeights.Normal, "TextSecondary");
            _lblPageSize.Margin = new Thickness(0, 3, 0, 0);
            info.Children.Add(_lblPageSize);
            grid.Children.Add(info);

            var previewBox = new Border
            {
                Background = Theme.Brush("InputBg"),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(16, 12, 16, 10)
            };
            _preview = new PrintPreviewView { Margin = new Thickness(14) };
            previewBox.Child = _preview;
            Grid.SetRow(previewBox, 1);
            grid.Children.Add(previewBox);

            var pager = new StackPanel { Margin = new Thickness(16, 0, 16, 14) };
            var pagerRow = new Grid();
            pagerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pagerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pagerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _btnPrevPage = Ui.IconButton("chevron-left", "Предыдущая страница", 16, 32, 1.9);
            _btnPrevPage.Click += delegate { ChangePreviewPage(-1); };
            pagerRow.Children.Add(_btnPrevPage);
            _lblPager = Ui.Text("Стр. 1 из 1", 12.5, FontWeights.SemiBold, "TextPrimary");
            _lblPager.HorizontalAlignment = HorizontalAlignment.Center;
            _lblPager.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_lblPager, 1);
            pagerRow.Children.Add(_lblPager);
            _btnNextPage = Ui.IconButton("chevron-right", "Следующая страница", 16, 32, 1.9);
            _btnNextPage.Click += delegate { ChangePreviewPage(1); };
            Grid.SetColumn(_btnNextPage, 2);
            pagerRow.Children.Add(_btnNextPage);
            pager.Children.Add(pagerRow);

            _lblTotal = Ui.Text("", 11.5, FontWeights.Normal, "TextTertiary");
            _lblTotal.HorizontalAlignment = HorizontalAlignment.Center;
            _lblTotal.Margin = new Thickness(0, 4, 0, 0);
            pager.Children.Add(_lblTotal);
            Grid.SetRow(pager, 2);
            grid.Children.Add(pager);

            return panel;
        }

        // ── Загрузка принтеров и возможностей печати ─────────────────────────

        private PrintQueue SelectedPrinter
        {
            get
            {
                if (_cmbPrinter == null) return null;
                string name = _cmbPrinter.SelectedItem as string;
                PrintQueue queue;
                if (name != null && _printerQueues.TryGetValue(name, out queue)) return queue;
                return null;
            }
        }

        private void LoadPrinters()
        {
            string defaultName = null;
            var queues = new List<PrintQueue>();
            try
            {
                var server = new LocalPrintServer();
                try
                {
                    PrintQueue dq = server.DefaultPrintQueue;
                    if (dq != null) defaultName = dq.FullName;
                }
                catch
                {
                }
                foreach (PrintQueue q in server.GetPrintQueues(new EnumeratedPrintQueueTypes[] { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections }))
                {
                    queues.Add(q);
                }
            }
            catch
            {
            }
            queues.Sort(delegate(PrintQueue a, PrintQueue b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });

            string selectedName = null;
            foreach (PrintQueue q in queues)
            {
                string name = q.Name;
                if (string.IsNullOrEmpty(name) || _printerQueues.ContainsKey(name)) continue;
                _printerQueues[name] = q;
                _printerNames.Add(name);
                if (!string.IsNullOrEmpty(defaultName) && string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase)) selectedName = name;
            }
            if (selectedName == null && _printerNames.Count > 0) selectedName = _printerNames[0];

            _updatingUi = true;
            _cmbPrinter.ItemsSource = _printerNames;
            _cmbPrinter.SelectedItem = selectedName;
            _updatingUi = false;

            StartCapabilitiesLoad();
        }

        private void OnPrinterChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingUi) return;
            StartCapabilitiesLoad();
            RefreshAll();
        }

        private void OnPaperChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingUi) return;
            PaperSizeOption paper = _cmbPaper.SelectedItem as PaperSizeOption;
            if (paper != null) _options.Paper = paper;
            StartCapabilitiesLoad();
            RefreshAll();
        }

        private void StartCapabilitiesLoad()
        {
            PrintQueue queue = SelectedPrinter;
            PaperSizeOption paper = _options.Paper ?? _papers[0];
            _options.Paper = paper;
            _options.PrinterName = queue != null ? queue.Name : null;

            // Резервные области печати — лист с полями 5 мм; уточняются по возможностям принтера.
            double portraitW = PrintEngine.MmToDip(paper.WidthMm);
            double portraitH = PrintEngine.MmToDip(paper.HeightMm);
            double margin = PrintEngine.MmToDip(5.0);
            _imageablePortrait = PrintEngine.Insets(portraitW, portraitH, margin);
            _imageableLandscape = PrintEngine.Insets(portraitH, portraitW, margin);
            _duplexSupported = true;

            if (queue == null)
            {
                _capsKey = "";
                UpdateDuplexInputs();
                return;
            }

            string key = queue.Name + "|" + paper.MediaName;
            if (key == _capsKey) return;
            _capsKey = key;
            int version = ++_capsVersion;
            string printerName = queue.Name;
            PageMediaSizeName media = paper.MediaName;
            double wDip = portraitW;
            double hDip = portraitH;

            Task.Run(delegate
            {
                PrinterCapabilities caps = QueryCapabilities(printerName, media, wDip, hDip);
                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (version != _capsVersion || !IsLoaded) return;
                        ApplyCapabilities(caps);
                    }));
                }
                catch
                {
                }
            });
            UpdateDuplexInputs();
        }

        private sealed class PrinterCapabilities
        {
            public bool Ok;
            public Rect ImageablePortrait;
            public Rect ImageableLandscape;
            public bool DuplexSupported;
        }

        private static PrinterCapabilities QueryCapabilities(string printerName, PageMediaSizeName media, double widthDip, double heightDip)
        {
            var result = new PrinterCapabilities();
            try
            {
                var server = new LocalPrintServer();
                PrintQueue queue = PrintJob.FindQueue(server, printerName);
                if (queue == null) return result;
                PrintTicket baseTicket = null;
                try { baseTicket = queue.UserPrintTicket ?? queue.DefaultPrintTicket; }
                catch { }
                PrintTicket ticket = baseTicket != null ? baseTicket.Clone() : new PrintTicket();
                ticket.PageMediaSize = new PageMediaSize(media, widthDip, heightDip);
                ticket.PageOrientation = PageOrientation.Portrait;
                PrintCapabilities portraitCaps = queue.GetPrintCapabilities(ticket);
                Rect portrait = ExtractImageable(portraitCaps, widthDip, heightDip);
                PrintTicket landscapeTicket = ticket.Clone();
                landscapeTicket.PageOrientation = PageOrientation.Landscape;
                PrintCapabilities landscapeCaps = queue.GetPrintCapabilities(landscapeTicket);
                Rect landscape = ExtractImageable(landscapeCaps, heightDip, widthDip);

                bool duplex = false;
                if (portraitCaps.DuplexingCapability != null)
                {
                    foreach (Duplexing d in portraitCaps.DuplexingCapability)
                    {
                        if (d == Duplexing.TwoSidedLongEdge || d == Duplexing.TwoSidedShortEdge) { duplex = true; break; }
                    }
                }
                result.ImageablePortrait = portrait;
                result.ImageableLandscape = landscape;
                result.DuplexSupported = duplex;
                result.Ok = true;
            }
            catch
            {
                result.Ok = false;
            }
            return result;
        }

        private static Rect ExtractImageable(PrintCapabilities caps, double paperW, double paperH)
        {
            double margin = PrintEngine.MmToDip(5.0);
            Rect fallback = PrintEngine.Insets(paperW, paperH, margin);
            if (caps == null) return fallback;
            PageImageableArea area = caps.PageImageableArea;
            if (area == null) return fallback;
            Rect r = new Rect(area.OriginWidth, area.OriginHeight, area.ExtentWidth, area.ExtentHeight);
            if (r.Width <= 1 || r.Height <= 1) return fallback;
            r.Intersect(new Rect(0, 0, paperW, paperH));
            if (r.Width <= 1 || r.Height <= 1) return fallback;
            return r;
        }

        private void ApplyCapabilities(PrinterCapabilities caps)
        {
            if (caps != null && caps.Ok)
            {
                _imageablePortrait = caps.ImageablePortrait;
                _imageableLandscape = caps.ImageableLandscape;
                _duplexSupported = caps.DuplexSupported;
            }
            else
            {
                _duplexSupported = false;
            }
            UpdateDuplexInputs();
            RefreshAll();
        }

        // ── Обработчики параметров ───────────────────────────────────────────

        private void ChangeCopies(int delta)
        {
            int value = _options.Copies + delta;
            if (value < 1) value = 1;
            if (value > 99) value = 99;
            if (value == _options.Copies) return;
            _updatingUi = true;
            _options.Copies = value;
            _txtCopies.Text = value.ToString(CultureInfo.InvariantCulture);
            _updatingUi = false;
            RefreshAll();
        }

        private void OnCopiesChanged(object sender, TextChangedEventArgs e)
        {
            if (_updatingUi) return;
            int value;
            if (int.TryParse(_txtCopies.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1 && value <= 99)
            {
                _options.Copies = value;
                RefreshAll();
            }
        }

        private void OnCustomScaleChanged(object sender, TextChangedEventArgs e)
        {
            if (_updatingUi) return;
            int value;
            if (int.TryParse(_txtCustomScale.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1 && value <= 1000)
            {
                _options.CustomScalePercent = value;
                if (_radScaleCustom.IsChecked == true) RefreshAll();
            }
        }

        private void UpdateScaleInputs()
        {
            if (_txtCustomScale != null) _txtCustomScale.IsEnabled = _radScaleCustom != null && _radScaleCustom.IsChecked == true;
        }

        private void UpdateDuplexInputs()
        {
            bool wasUpdating = _updatingUi;
            _updatingUi = true;
            if (_chkDuplex != null)
            {
                if (!_duplexSupported)
                {
                    _chkDuplex.IsChecked = false;
                    _options.Duplex = false;
                    _chkDuplex.IsEnabled = false;
                    Ui.Tip(_chkDuplex, "Принтер не поддерживает двустороннюю печать");
                }
                else
                {
                    _chkDuplex.IsEnabled = true;
                    Ui.Tip(_chkDuplex, "Печать на обеих сторонах листа");
                }
                if (_chkDuplex.IsChecked != true) _options.Duplex = false;
                bool edges = _duplexSupported && _chkDuplex.IsChecked == true;
                if (_duplexEdgePanel != null)
                {
                    _duplexEdgePanel.IsEnabled = edges;
                    _duplexEdgePanel.Opacity = edges ? 1.0 : 0.45;
                }
            }
            _updatingUi = wasUpdating;
        }

        private void SelectLayout(PrintLayoutMode mode)
        {
            if (_options.Layout == mode) return;
            _options.Layout = mode;
            _previewPage = 0;
            _options.PreviewPageIndex = 0;
            RefreshModeUi();
            RefreshAll();
        }

        private void RefreshModeUi()
        {
            int index = (int)_options.Layout;
            Ui.SetSegmentSelection(_modeButtons, index);
            for (int i = 0; i < _modePanels.Length; i++)
            {
                _modePanels[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_scalePanel != null)
            {
                bool poster = _options.Layout == PrintLayoutMode.Poster;
                _scalePanel.IsEnabled = !poster;
                _scalePanel.Opacity = poster ? 0.45 : 1.0;
            }
            if (_orientPanel != null)
            {
                bool booklet = _options.Layout == PrintLayoutMode.Booklet;
                _orientPanel.IsEnabled = !booklet;
                _orientPanel.Opacity = booklet ? 0.45 : 1.0;
            }
        }

        private void OnBitmapOptionsChanged()
        {
            BuildPreviewBitmap();
            RefreshAll();
        }

        private void BuildPreviewBitmap()
        {
            string key = ((int)Math.Round(_rotation)).ToString(CultureInfo.InvariantCulture) + "|" + (_options.Grayscale ? "g" : "-") + (_options.InkSaving ? "i" : "-");
            if (_previewBitmap != null && _previewKey == key) return;
            BitmapSource bitmap = PrintBitmapFactory.Build(_source, _rotation, _options.Grayscale, _options.InkSaving);
            if (bitmap != null)
            {
                _previewBitmap = bitmap;
                _previewKey = key;
            }
        }

        private void ChangePreviewPage(int delta)
        {
            if (_layout == null) return;
            int page = _previewPage + delta;
            if (page < 0) page = 0;
            if (page > _layout.PageCount - 1) page = _layout.PageCount - 1;
            if (page == _previewPage) return;
            _previewPage = page;
            _options.PreviewPageIndex = page;
            RefreshAll();
        }

        private void OpenPrinterProperties(bool preferences)
        {
            PrintQueue queue = SelectedPrinter;
            if (queue == null) return;
            try
            {
                string args = "printui.dll,PrintUIEntry " + (preferences ? "/e" : "/p") + " /n \"" + queue.Name + "\"";
                var info = new ProcessStartInfo("rundll32.exe", args);
                info.UseShellExecute = false;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Program.WriteErrorLog(ex);
                ShowFooterMessage("Не удалось открыть параметры принтера", true);
            }
        }

        // ── Пересчёт раскладки и предпросмотра ───────────────────────────────

        private static string Plural(int n, string one, string few, string many)
        {
            int n10 = n % 10;
            int n100 = n % 100;
            if (n10 == 1 && n100 != 11) return one;
            if (n10 >= 2 && n10 <= 4 && (n100 < 12 || n100 > 14)) return few;
            return many;
        }

        private List<int> ResolveSelectedPages(out bool valid)
        {
            valid = true;
            int count = _layout != null ? Math.Max(1, _layout.PageCount) : 1;
            var pages = new List<int>();
            if (_options.PageSelection == PrintPageSelection.All)
            {
                for (int i = 1; i <= count; i++) pages.Add(i);
            }
            else if (_options.PageSelection == PrintPageSelection.Current)
            {
                int page = Math.Max(0, Math.Min(count - 1, _previewPage)) + 1;
                pages.Add(page);
            }
            else
            {
                if (!PrintEngine.TryParsePageRange(_options.PageRange, count, out pages))
                {
                    valid = false;
                    pages = null;
                }
            }
            return pages;
        }

        private void ShowFooterMessage(string text, bool error)
        {
            if (_lblFooter == null) return;
            _lblFooter.Text = text;
            _lblFooter.Foreground = Theme.Brush(error ? "Danger" : "TextTertiary");
        }

        private void RefreshAll()
        {
            if (_updatingUi) return;
            PrintQueue queue = SelectedPrinter;
            if (queue == null && _printerNames.Count > 0) return;
            PaperSizeOption paper = _options.Paper ?? _papers[0];
            _options.Paper = paper;
            _options.PrinterName = queue != null ? queue.Name : null;

            double imgW = _previewBitmap != null ? _previewBitmap.PixelWidth : 1;
            double imgH = _previewBitmap != null ? _previewBitmap.PixelHeight : 1;
            double dpiX = _previewBitmap != null && _previewBitmap.DpiX > 0 ? _previewBitmap.DpiX : 96.0;
            double dpiY = _previewBitmap != null && _previewBitmap.DpiY > 0 ? _previewBitmap.DpiY : 96.0;

            _layout = PrintEngine.ComputeLayout(_options, imgW, imgH, dpiX, dpiY, _imageablePortrait, _imageableLandscape);
            if (_layout == null) return;

            if (_previewPage >= _layout.PageCount) _previewPage = _layout.PageCount - 1;
            if (_previewPage < 0) _previewPage = 0;
            _options.PreviewPageIndex = _previewPage;

            int scalePercent = (int)Math.Round(_layout.Scale * 100.0);
            if (scalePercent < 1) scalePercent = 1;
            _lblScale.Text = "Масштаб: " + scalePercent.ToString(CultureInfo.InvariantCulture) + "%";
            _lblPageSize.Text = PrintEngine.FormatMm(_layout.PageWidthMm) + " × " + PrintEngine.FormatMm(_layout.PageHeightMm) + " мм";
            _lblPager.Text = "Стр. " + (_previewPage + 1).ToString(CultureInfo.InvariantCulture) + " из " + _layout.PageCount.ToString(CultureInfo.InvariantCulture);
            _btnPrevPage.IsEnabled = _previewPage > 0;
            _btnNextPage.IsEnabled = _previewPage < _layout.PageCount - 1;

            bool rangeValid;
            List<int> pages = ResolveSelectedPages(out rangeValid);
            bool showRangeError = _options.PageSelection == PrintPageSelection.Range && !rangeValid;
            if (showRangeError)
            {
                _lblRangeError.Text = _layout.PageCount > 1
                    ? "Проверьте диапазон: укажите номера от 1 до " + _layout.PageCount + ", например «1-2» или «1, 3»."
                    : "В этом режиме только одна страница — укажите «1» или выберите «Все».";
                _lblRangeError.Visibility = Visibility.Visible;
            }
            else
            {
                _lblRangeError.Visibility = Visibility.Collapsed;
            }

            int copies = Math.Max(1, Math.Min(99, _options.Copies));
            if (pages != null && pages.Count > 0)
            {
                int total = pages.Count * copies;
                _lblTotal.Text = "К печати: " + total.ToString(CultureInfo.InvariantCulture) + " " + Plural(total, "страница", "страницы", "страниц");
            }
            else
            {
                _lblTotal.Text = "";
            }

            _preview.Layout = _layout;
            _preview.Options = _options;
            _preview.Image = _previewBitmap;
            _preview.PageNumber = _previewPage + 1;
            _preview.InvalidateVisual();

            bool canPrint = queue != null && _previewBitmap != null && rangeValid && pages != null && pages.Count > 0;
            _btnPrint.IsEnabled = canPrint;
            if (_printerNames.Count == 0)
            {
                ShowFooterMessage("Принтеры не найдены. Подключите или установите принтер в Windows.", true);
            }
            else if (queue == null)
            {
                ShowFooterMessage("Принтер не выбран", true);
            }
            else
            {
                ShowFooterMessage(_footerDefaultText, false);
            }
        }

        // ── Печать ───────────────────────────────────────────────────────────

        private void OnPrintClicked()
        {
            if (_layout == null || _previewBitmap == null) return;
            PrintQueue queue = SelectedPrinter;
            if (queue == null)
            {
                ShowFooterMessage("Принтер не выбран", true);
                return;
            }
            bool valid;
            List<int> pages = ResolveSelectedPages(out valid);
            if (!valid || pages == null || pages.Count == 0)
            {
                RefreshAll();
                return;
            }

            int copies = Math.Max(1, Math.Min(99, _options.Copies));
            var job = new PrintJob();
            job.PrinterName = queue.Name;
            job.Paper = _options.Paper;
            job.Landscape = _layout.Landscape;
            job.Duplex = _options.Duplex && _duplexSupported;
            job.DuplexShortEdge = _options.DuplexShortEdge;
            job.PaperWidth = _layout.PaperWidth;
            job.PaperHeight = _layout.PaperHeight;

            for (int copy = 0; copy < copies; copy++)
            {
                foreach (int pageNumber in pages)
                {
                    var visual = new DrawingVisual();
                    RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
                    using (DrawingContext dc = visual.RenderOpen())
                    {
                        PrintEngine.DrawPage(dc, _layout, _options, _previewBitmap, pageNumber);
                    }
                    job.Pages.Add(visual);
                }
            }

            Job = job;
            DialogResult = true;
        }
    }

    /// <summary>Предпросмотр страницы: белый лист с изображением, как он будет напечатан.</summary>
    internal sealed class PrintPreviewView : FrameworkElement
    {
        public PrintLayoutResult Layout;
        public PrintOptions Options;
        public BitmapSource Image;
        public int PageNumber = 1;

        public PrintPreviewView()
        {
            ClipToBounds = false;
            IsHitTestVisible = false;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Effect = new DropShadowEffect
            {
                BlurRadius = 16,
                ShadowDepth = 3,
                Direction = 270,
                Opacity = 0.34,
                Color = Colors.Black,
                RenderingBias = RenderingBias.Performance
            };
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 8 || h < 8 || Layout == null || Image == null) return;
            double inset = 8.0;
            double availW = w - inset * 2.0;
            double availH = h - inset * 2.0;
            if (availW < 4 || availH < 4) return;

            double scale = Math.Min(availW / Layout.PaperWidth, availH / Layout.PaperHeight);
            double pw = Layout.PaperWidth * scale;
            double ph = Layout.PaperHeight * scale;
            double ox = (w - pw) / 2.0;
            double oy = (h - ph) / 2.0;

            dc.PushTransform(new TranslateTransform(ox, oy));
            dc.PushTransform(new ScaleTransform(scale, scale));
            PrintEngine.DrawPage(dc, Layout, Options, Image, PageNumber);
            dc.Pop();
            dc.Pop();

            var borderBrush = new SolidColorBrush(Color.FromArgb(90, 120, 130, 150));
            borderBrush.Freeze();
            var pen = new Pen(borderBrush, 1.0);
            pen.Freeze();
            dc.DrawRectangle(null, pen, new Rect(ox, oy, pw, ph));
        }
    }
}
