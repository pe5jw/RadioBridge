using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.IO.Ports;
using System.Text;
using System.Threading.Tasks;

namespace RadioBridge;

public partial class MainWindow : Window
{
    // ── Controls ──────────────────────────────────────────────────────────────
    private readonly RadioButton   _rbServer    = new() { Content = "Server  (wacht op verbinding)", IsChecked = true, GroupName = "Mode" };
    private readonly RadioButton   _rbClient    = new() { Content = "Client  (maak verbinding)", GroupName = "Mode" };
    private readonly TextBox       _txtHost     = new() { Text = "127.0.0.1", IsEnabled = false };
    private readonly NumericUpDown _nudPort     = new() { Minimum = 1024, Maximum = 65535, Value = 5000, Width = 120 };
    private readonly ComboBox      _cbCapture   = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox      _cbPlayback  = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    // Volume sliders
    private readonly Slider    _sldCapVol  = new() { Minimum = 0, Maximum = 200, Value = 100, Width = 120, TickFrequency = 10, IsSnapToTickEnabled = false };
    private readonly TextBlock _tblCapVol  = new() { Text = "100%", Width = 36, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider    _sldPbVol   = new() { Minimum = 0, Maximum = 200, Value = 100, Width = 120, TickFrequency = 10, IsSnapToTickEnabled = false };
    private readonly TextBlock _tblPbVol   = new() { Text = "100%", Width = 36, VerticalAlignment = VerticalAlignment.Center };

    // VU meters
    private readonly Border    _vuCapBar   = new() { Height = 8, Width = 0, Background = new SolidColorBrush(Color.Parse("#4caf50")), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Border    _vuPbBar    = new() { Height = 8, Width = 0, Background = new SolidColorBrush(Color.Parse("#2196f3")), HorizontalAlignment = HorizontalAlignment.Left };
    private const double VuMaxWidth = 140.0;

    // Panels voor server/client wisseling (rechterkolom)
    private readonly StackPanel _spServerPorts = new() { Spacing = 3 };
    private readonly StackPanel _spClientPorts = new() { Spacing = 3 };
    private readonly ComboBox      _cbTheme      = new() { MinWidth = 140, ItemsSource = Themes.All.Select(t => t.Name).ToList() };
    private readonly ComboBox      _cbPreset    = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox      _chkNoise    = new() { Content = "Ruisfilter inschakelen" };
    private readonly TextBlock     _tblNoiseMode  = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock     _tblPresetInfo = new() { FontSize = 11, Margin = new Thickness(0,4,0,0) };
    private readonly Button        _btnConnect  = new() { Content = "Server starten", MinWidth = 130 };
    private readonly Button        _btnRefresh  = new() { Content = "↻  Apparaten", MinWidth = 120 };
    private readonly Button        _btnFirewall = new() { Content = "🔥  Firewall", MinWidth = 120 };
    private readonly Button        _btnShortcut = new() { Content = "📌  Snelkoppeling", MinWidth = 120 };
    private readonly TextBlock     _tblLog      = new() { FontFamily = new FontFamily("Consolas,monospace"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(6) };
    private readonly TextBlock     _tblStatus   = new() { Text = "Gestopt", Foreground = new SolidColorBrush(Color.Parse("#6fbf6f")) };
    private readonly Border        _pnlStatus   = new() { Background = new SolidColorBrush(Color.Parse("#1a3a1a")), BorderBrush = new SolidColorBrush(Color.Parse("#2a6a2a")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(8,6) };
    private readonly ScrollViewer  _logScroller = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Height = 230 };   // ~16 regels

    // Serial port 1
    private readonly CheckBox      _chkPort1     = new() { Content = "Inschakelen" };
    private readonly ComboBox      _cbPort1Com   = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _nudPort1Baud = new() { Minimum = 300, Maximum = 115200, Value = 9600, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _nudPort1Tcp  = new() { Minimum = 1024, Maximum = 65535, Value = 5001, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel    _spPort1      = new() { Orientation = Orientation.Horizontal, Spacing = 8, IsEnabled = false, Margin = new Thickness(0,4,0,0) };

    // Serial port 2
    private readonly CheckBox      _chkPort2     = new() { Content = "Inschakelen" };
    private readonly ComboBox      _cbPort2Com   = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _nudPort2Baud = new() { Minimum = 300, Maximum = 115200, Value = 9600, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumericUpDown _nudPort2Tcp  = new() { Minimum = 1024, Maximum = 65535, Value = 5002, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel    _spPort2      = new() { Orientation = Orientation.Horizontal, Spacing = 8, IsEnabled = false, Margin = new Thickness(0,4,0,0) };

    // Client virtuele COM (com0com / PTY)
    private readonly TextBlock     _tblVirtualInfo  = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };
    private readonly Button        _btnDetectCom0Com = new() { Content = "🔍  com0com detecteren", MinWidth = 160 };
    private readonly ComboBox      _cbVCom1         = new() { MinWidth = 220 };
    private readonly ComboBox      _cbVCom2         = new() { MinWidth = 220 };
    private readonly StackPanel    _spVComClient    = new() { Spacing = 6 };

    // Testtoon
    private readonly CheckBox      _chkVu        = new() { Content = "VU-meters tonen", IsChecked = true, Margin = new Thickness(0,6,0,0) };

    // Geminimaliseerd: niets bijtekenen (scheelt veel CPU, zeker via RDP)
    private bool _uiPaused;
    private string _lastStatus = "Gestopt";
    private bool _lastStatusErr;
    private static readonly IBrush StatusOkBg   = new SolidColorBrush(Color.Parse("#1a3a1a"));
    private static readonly IBrush StatusErrBg  = new SolidColorBrush(Color.Parse("#3a1a1a"));
    private static readonly IBrush StatusOkFg   = new SolidColorBrush(Color.Parse("#6fbf6f"));
    private static readonly IBrush StatusErrFg  = new SolidColorBrush(Color.Parse("#bf6f6f"));

    private readonly CheckBox      _chkTone      = new() { Content = "Testtoon injecteren (sinusgolf)" };
    private readonly Slider        _sldToneFreq  = new() { Minimum = 100, Maximum = 3000, Value = 1000, Width = 220, TickFrequency = 100, IsSnapToTickEnabled = true };
    private readonly TextBlock     _tblToneFreq  = new() { Text = "1000 Hz", VerticalAlignment = VerticalAlignment.Center, Width = 60 };
    private readonly Slider        _sldToneVol   = new() { Minimum = 1, Maximum = 100, Value = 25, Width = 160, TickFrequency = 5, IsSnapToTickEnabled = true };
    private readonly TextBlock     _tblToneVol   = new() { Text = "25%", VerticalAlignment = VerticalAlignment.Center, Width = 40 };
    private readonly StackPanel    _spToneSliders = new() { Orientation = Orientation.Vertical, Spacing = 6, IsEnabled = false, Margin = new Thickness(0,6,0,0) };

    // ── App state ─────────────────────────────────────────────────────────────
    private AudioEngine? _engine;
    private bool _connected;
    private bool _restarting;
    private int  _serverPort;
    private int  _serverCaptureIdx;
    private int  _serverPlaybackIdx;

    private readonly StringBuilder _logBuf = new();
    private int _logLineCount;
    private const int MaxLogLines = 100;   // FIFO: oudste regels vallen eraf

    // Laatste instellingen (JSON), zie AppSettings
    private AppSettings _settings = new();
    private bool _loadingSettings;
    private int  _savePending;

    // ── Constructor ───────────────────────────────────────────────────────────

    public MainWindow()
    {
        // Window properties — set directly, no XAML loader needed
        Title      = $"RadioBridge {Program.Version} — Audio over netwerk";
        Icon       = AppIcon.Window();
        Width      = 1300;
        Height     = 760;
        MinWidth   = 960;
        MinHeight  = 600;
        Themes.Find(AppSettings.Load().Theme).Apply(Application.Current!);
        this.Themed(BackgroundProperty, ColorTheme.Keys.BgDeep);
        this.Themed(ForegroundProperty, ColorTheme.Keys.Text);
        FontSize   = 13;

        BuildUI();
        PropertyChanged += (_, e) => { if (e.Property == WindowStateProperty) OnWindowStateChanged(); };
        PopulateDevices();
        PopulatePresets();
        PopulateSerialPorts();
        if (OperatingSystem.IsWindows()) OnDetectCom0Com(null, null);   // com0com-lijst vooraf vullen zodat opgeslagen keuze terugkomt
        LoadSettings();
        UpdateUI();
        HookSettingsSave();

        // --startserver / --startclient: modus forceren en meteen verbinden
        if (Program.AutoStart is { } mode)
        {
            bool srv = mode == StartMode.Server;
            _rbServer.IsChecked = srv;
            _rbClient.IsChecked = !srv;
            Opened += (_, _) => OnConnectClick(null, null!);
        }
    }

    // ── Build UI ──────────────────────────────────────────────────────────────

    private void BuildUI()
    {
        foreach (var tb in new[] { _tblCapVol, _tblPbVol, _tblToneFreq, _tblToneVol })
            tb.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.Text);
        foreach (var tb in new[] { _tblNoiseMode, _tblPresetInfo, _tblVirtualInfo, _tblLog })
            tb.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.TextDim);
        _cbTheme.SelectionChanged += (_, _) =>
        {
            if (_cbTheme.SelectedItem is string name) Themes.Find(name).Apply(Application.Current!);
        };

        // ── Event handlers ────────────────────────────────────────────────────

        _rbServer.IsCheckedChanged += (s, e) => UpdateUI();
        _rbClient.IsCheckedChanged += (s, e) => UpdateUI();

        _sldCapVol.PropertyChanged += (s, e) => {
            if (e.Property.Name == "Value") {
                _tblCapVol.Text = $"{(int)_sldCapVol.Value}%";
                if (_engine != null) _engine.CaptureGain = (float)_sldCapVol.Value / 100f;
            }
        };
        _sldPbVol.PropertyChanged += (s, e) => {
            if (e.Property.Name == "Value") {
                _tblPbVol.Text = $"{(int)_sldPbVol.Value}%";
                if (_engine != null) _engine.PlaybackGain = (float)_sldPbVol.Value / 100f;
            }
        };
        _cbPreset.SelectionChanged += (s, e) => UpdatePresetInfo();
        _chkNoise.IsCheckedChanged += OnNoiseChanged;
        _chkPort1.IsCheckedChanged += (s, e) => _spPort1.IsEnabled = _chkPort1.IsChecked == true;
        _chkPort2.IsCheckedChanged += (s, e) => _spPort2.IsEnabled = _chkPort2.IsChecked == true;
        _btnDetectCom0Com.Click    += OnDetectCom0Com;
        _chkTone.IsCheckedChanged  += OnToneChanged;
        _sldToneFreq.PropertyChanged += (s, e) => {
            if (e.Property.Name == "Value") { _tblToneFreq.Text = $"{(int)_sldToneFreq.Value} Hz"; ApplyTone(); }
        };
        _sldToneVol.PropertyChanged += (s, e) => {
            if (e.Property.Name == "Value") { _tblToneVol.Text = $"{(int)_sldToneVol.Value}%"; ApplyTone(); }
        };
        _btnConnect.Background = new SolidColorBrush(Color.Parse("#1a6b1a"));
        _btnConnect.Click     += OnConnectClick;
        _btnRefresh.Click     += (s, e) => { PopulateDevices(); PopulateSerialPorts(); AppendLog("Apparatenlijst vernieuwd."); };
        _btnFirewall.Click    += OnFirewallClick;
        _btnShortcut.Click    += OnShortcutClick;
        ToolTip.SetTip(_btnShortcut, Shortcuts.Supported
            ? "Snelkoppeling met het RadioBridge-icoon op het bureaublad en in het " + (OperatingSystem.IsWindows() ? "Startmenu" : "programmamenu")
            : "Niet ondersteund op dit systeem");
        _btnShortcut.IsEnabled = Shortcuts.Supported;

        // Muiswiel stelt sliders in (Shift = grotere stappen)
        EnableMouseWheel(_sldCapVol,   1);
        EnableMouseWheel(_sldPbVol,    1);
        EnableMouseWheel(_sldToneFreq, 100);
        EnableMouseWheel(_sldToneVol,  5);

        // ── Bouwen linkerkolom (audio) ────────────────────────────────────────

        var leftCol = new StackPanel { Spacing = 3 };

        // Modus + Verbinding bovenaan (volle breedte → in linkerkolom)
        leftCol.Children.Add(Section("Modus", new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24,
            Children    = { _rbServer, _rbClient }
        }));

        var connGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("100,*,46,100") };
        connGrid.Children.Add(ColLabel("IP-adres:", 0));
        Grid.SetColumn(_txtHost, 1); connGrid.Children.Add(_txtHost);
        connGrid.Children.Add(ColLabel("Poort:", 2));
        Grid.SetColumn(_nudPort, 3); connGrid.Children.Add(_nudPort);
        leftCol.Children.Add(Section("Verbinding", connGrid));

        // VU-meter containers
        var vuCapContainer = new Border { Height = 8, Width = VuMaxWidth,
            CornerRadius = new CornerRadius(3), ClipToBounds = true }.Themed(Border.BackgroundProperty, ColorTheme.Keys.BgInput);
        vuCapContainer.Child = _vuCapBar;
        var vuPbContainer = new Border { Height = 8, Width = VuMaxWidth,
            CornerRadius = new CornerRadius(3), ClipToBounds = true }.Themed(Border.BackgroundProperty, ColorTheme.Keys.BgInput);
        vuPbContainer.Child = _vuPbBar;

        // Audio apparaten + volume + VU
        var devGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("100,*"),
            RowDefinitions    = new RowDefinitions("Auto,3,Auto,6,Auto,3,Auto")
        };
        devGrid.Children.Add(RowColLabel("Opname:", 0, 0));
        Grid.SetRow(_cbCapture, 0); Grid.SetColumn(_cbCapture, 1); devGrid.Children.Add(_cbCapture);

        devGrid.Children.Add(RowColLabel("Mic vol:", 2, 0));
        var capVolRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        capVolRow.Children.Add(_sldCapVol); capVolRow.Children.Add(_tblCapVol); capVolRow.Children.Add(vuCapContainer);
        Grid.SetRow(capVolRow, 2); Grid.SetColumn(capVolRow, 1); devGrid.Children.Add(capVolRow);

        devGrid.Children.Add(RowColLabel("Afspelen:", 4, 0));
        Grid.SetRow(_cbPlayback, 4); Grid.SetColumn(_cbPlayback, 1); devGrid.Children.Add(_cbPlayback);

        devGrid.Children.Add(RowColLabel("Spkr vol:", 6, 0));
        var pbVolRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        pbVolRow.Children.Add(_sldPbVol); pbVolRow.Children.Add(_tblPbVol); pbVolRow.Children.Add(vuPbContainer);
        Grid.SetRow(pbVolRow, 6); Grid.SetColumn(pbVolRow, 1); devGrid.Children.Add(pbVolRow);

        leftCol.Children.Add(Section("🎙  Audio", new StackPanel { Children = { devGrid, _chkVu } }));
        _chkVu.IsCheckedChanged += (s, e) => { _chkVuOn = _chkVu.IsChecked == true; if (!_chkVuOn) { _vuCapBar.Width = 0; _vuPbBar.Width = 0; } };

        // Codec + ruis
        leftCol.Children.Add(Section("Codec", new StackPanel
        {
            Children = { _cbPreset, _tblPresetInfo }
        }));
        leftCol.Children.Add(Section("Ruis", new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10,
            Children    = { _chkNoise, _tblNoiseMode }
        }));

        // ── Bouwen rechterkolom (poorten + test + log) ────────────────────────

        var rightCol = new StackPanel { Spacing = 3 };

        // Server: 2 seriële poorten — COM/Baud/TCP onder elkaar
        static Grid SerialGrid(Control com, Control baud, Control tcp) => new()
        {
            ColumnDefinitions = new ColumnDefinitions("50,*"),
            RowDefinitions    = new RowDefinitions("Auto,4,Auto,4,Auto"),
            Margin            = new Thickness(0, 4, 0, 0),
            Children =
            {
                RowColLabel("COM:",  0, 0), SetRowCol(com,  0, 1),
                RowColLabel("Baud:", 2, 0), SetRowCol(baud, 2, 1),
                RowColLabel("TCP:",  4, 0), SetRowCol(tcp,  4, 1),
            }
        };

        _spServerPorts.Children.Add(Section("Seriële poort 1", new StackPanel { Children = { _chkPort1, SerialGrid(_cbPort1Com, _nudPort1Baud, _nudPort1Tcp) } }));
        _spServerPorts.Children.Add(Section("Seriële poort 2", new StackPanel { Children = { _chkPort2, SerialGrid(_cbPort2Com, _nudPort2Baud, _nudPort2Tcp) } }));

        // Client: com0com / PTY
        _spVComClient.Children.Add(_tblVirtualInfo);
        _spVComClient.Children.Add(_btnDetectCom0Com);
        _spVComClient.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("80,*"),
            RowDefinitions    = new RowDefinitions("Auto,6,Auto"),
            Children          =
            {
                RowColLabel("Poort 1:", 0, 0),
                SetRowCol(_cbVCom1, 0, 1),
                RowColLabel("Poort 2:", 2, 0),
                SetRowCol(_cbVCom2, 2, 1),
            }
        });
        _spClientPorts.Children.Add(Section("💻  Virtuele COM (com0com / PTY)", _spVComClient));

        rightCol.Children.Add(_spServerPorts);
        rightCol.Children.Add(_spClientPorts);

        // Testtoon
        _spToneSliders.Children.Add(new StackPanel
        {
            Orientation = Orientation.Vertical, Spacing = 4,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { SimpleLabel("Freq:"), _sldToneFreq, _tblToneFreq } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { SimpleLabel("Vol: "), _sldToneVol,  _tblToneVol  } }
            }
        });
        rightCol.Children.Add(Section("🔊  Testtoon", new StackPanel { Children = { _chkTone, _spToneSliders } }));

        // ── Derde kolom: knoppen + status + log ──────────────────────────────

        _pnlStatus.Child = _tblStatus;
        _logScroller.Content = _tblLog;

        var monitorCol = new StackPanel { Spacing = 6 };
        monitorCol.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children    = { _btnConnect, _btnRefresh }
        });
        monitorCol.Children.Add(_btnFirewall);
        monitorCol.Children.Add(_btnShortcut);
        monitorCol.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children    = { SimpleLabel("Kleuren:"), _cbTheme }
        });
        monitorCol.Children.Add(_pnlStatus);
        monitorCol.Children.Add(new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius    = new CornerRadius(4),
            Child           = _logScroller,
        }.Themed(Border.BorderBrushProperty, ColorTheme.Keys.Border)
         .Themed(Border.BackgroundProperty,  ColorTheme.Keys.BgInput));

        // ── Hoofd layout: 3 kolommen ──────────────────────────────────────────

        var threeCol = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,8,*,8,*"),
            VerticalAlignment = VerticalAlignment.Top
        };
        Grid.SetColumn(leftCol,    0); threeCol.Children.Add(leftCol);
        Grid.SetColumn(rightCol,   2); threeCol.Children.Add(rightCol);
        Grid.SetColumn(monitorCol, 4); threeCol.Children.Add(monitorCol);

        var root = new StackPanel { Margin = new Thickness(10), Spacing = 4 };
        root.Children.Add(threeCol);

        Content = new ScrollViewer { Content = root };
    }

    private static Control SetRowCol(Control c, int row, int col)
    {
        Grid.SetRow(c, row); Grid.SetColumn(c, col); return c;
    }

    // ── UI helpers ────────────────────────────────────────────────────────────

    private static Border Section(string title, Control content)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text       = title,
            FontSize   = 11,
            FontWeight = FontWeight.SemiBold,
            Margin     = new Thickness(0,0,0,4)
        }.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.Accent));
        panel.Children.Add(content);
        return new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius    = new CornerRadius(4),
            Padding         = new Thickness(10,8),
            Margin          = new Thickness(0,3),
            Child           = panel
        }.Themed(Border.BorderBrushProperty, ColorTheme.Keys.Border)
         .Themed(Border.BackgroundProperty,  ColorTheme.Keys.BgPanel);
    }

    private static Control ColLabel(string text, int col)
    {
        var tb = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.TextDim);
        Grid.SetColumn(tb, col);
        return tb;
    }

    private static Control RowColLabel(string text, int row, int col)
    {
        var tb = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.TextDim);
        Grid.SetRow(tb, row);
        Grid.SetColumn(tb, col);
        return tb;
    }

    private static TextBlock SimpleLabel(string text) => new TextBlock
    {
        Text = text, VerticalAlignment = VerticalAlignment.Center
    }.Themed(TextBlock.ForegroundProperty, ColorTheme.Keys.TextDim);

    // ── Populate ──────────────────────────────────────────────────────────────

    private void PopulateDevices()
    {
        _cbCapture.Items.Clear();
        foreach (var (idx, name) in AudioEngine.GetCaptureDevices())
            _cbCapture.Items.Add(new DeviceItem(idx, name));
        if (_cbCapture.Items.Count > 0) _cbCapture.SelectedIndex = 0;

        _cbPlayback.Items.Clear();
        foreach (var (idx, name) in AudioEngine.GetPlaybackDevices())
            _cbPlayback.Items.Add(new DeviceItem(idx, name));
        if (_cbPlayback.Items.Count > 0) _cbPlayback.SelectedIndex = 0;
    }

    private void PopulatePresets()
    {
        _cbPreset.Items.Clear();
        foreach (var p in AudioPresets.All)
            _cbPreset.Items.Add(p);
        _cbPreset.SelectedIndex = 6;
        UpdatePresetInfo();
    }

    private void PopulateSerialPorts()
    {
        _cbPort1Com.Items.Clear();
        _cbPort2Com.Items.Clear();
        foreach (var p in SerialPort.GetPortNames())
        {
            _cbPort1Com.Items.Add(p);
            _cbPort2Com.Items.Add(p);
        }
        if (_cbPort1Com.Items.Count > 0) { _cbPort1Com.SelectedIndex = 0; _cbPort2Com.SelectedIndex = 0; }
    }

    // ── State ─────────────────────────────────────────────────────────────────

    private void UpdateUI()
    {
        bool isServer = _rbServer.IsChecked == true;
        _txtHost.IsEnabled   = !isServer;
        _chkPort1.IsEnabled  = isServer;
        _chkPort2.IsEnabled  = isServer;
        _spPort1.IsEnabled   = isServer && _chkPort1.IsChecked == true;
        _spPort2.IsEnabled   = isServer && _chkPort2.IsChecked == true;

        // Rechterkolom: serverpoorten OF client virtuele COM
        _spServerPorts.IsVisible = isServer;
        _spClientPorts.IsVisible = !isServer;

        _btnConnect.Content    = _connected ? "Verbreken" : (isServer ? "Server starten" : "Verbinden");
        _btnConnect.Background = _connected
            ? new SolidColorBrush(Color.Parse("#8b1a1a"))
            : new SolidColorBrush(Color.Parse("#1a6b1a"));

        _cbPreset.IsEnabled   = !_connected && !isServer;
        _cbCapture.IsEnabled  = !_connected;
        _cbPlayback.IsEnabled = !_connected;
    }

    private void UpdatePresetInfo()
    {
        if (_cbPreset.SelectedItem is AudioPreset p)
        {
            int kbps = p.UseOpus
                ? p.OpusBitrate / 1000
                : (p.SampleRate * p.BitsPerSample * p.Channels) / 1000;
            _tblPresetInfo.Text =
                $"{p.SampleRate} Hz  {p.BitsPerSample} bit  {p.Channels} ch  buf {p.BufferMs}ms  ~{kbps} kbps  " +
                (p.UseOpus ? "[Opus]" : "[PCM]");
        }
    }

    private void SetStatus(string text, bool error = false)
    {
        _lastStatus = text; _lastStatusErr = error;
        if (_uiPaused) return;
        Dispatcher.UIThread.Post(ApplyStatus);
    }

    private void ApplyStatus()
    {
        _tblStatus.Text       = _lastStatus;
        _pnlStatus.Background = _lastStatusErr ? StatusErrBg : StatusOkBg;
        _tblStatus.Foreground = _lastStatusErr ? StatusErrFg : StatusOkFg;
    }

    private void OnWindowStateChanged()
    {
        _uiPaused = WindowState == WindowState.Minimized;
        if (_uiPaused) return;
        // Terug zichtbaar: alles in één keer bijwerken
        ApplyStatus();
        FlushLog();
    }

    // Logregels worden verzameld en hooguit 10x per seconde naar de UI geschreven,
    // zodat veel logverkeer (bijv. CAT-polling) de UI-thread niet kan blokkeren.
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _logQueue = new();
    private int _logFlushPending;

    private void AppendLog(string msg)
    {
        _logQueue.Enqueue($"[{DateTime.Now:HH:mm:ss}]  {msg}");
        if (_uiPaused)
        {
            // Niet tekenen, wel bewaren (begrensd) voor als het venster terugkomt
            while (_logQueue.Count > MaxLogLines && _logQueue.TryDequeue(out _)) { }
            return;
        }
        if (Interlocked.Exchange(ref _logFlushPending, 1) == 1) return;
        // AppendLog kan vanaf elke thread komen; flush altijd op de UI-thread
        Dispatcher.UIThread.Post(async () => { await Task.Delay(100); FlushLog(); });
    }

    private void FlushLog()
    {
        Interlocked.Exchange(ref _logFlushPending, 0);
        if (_uiPaused) return;
        var lines = new List<string>(_logBuf.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        while (_logQueue.TryDequeue(out var line)) lines.Add(line);
        if (lines.Count > MaxLogLines) lines.RemoveRange(0, lines.Count - MaxLogLines);
        _logBuf.Clear();
        foreach (var l in lines) _logBuf.Append(l.TrimEnd('\r')).Append('\n');
        _logLineCount = lines.Count;
        _tblLog.Text = _logBuf.ToString();
        _logScroller.ScrollToEnd();
    }

    // ── Handlers ─────────────────────────────────────────────────────────────

    private void OnNoiseChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        bool en = _chkNoise.IsChecked == true;
        _engine?.SetNoiseSuppression(en);
        _tblNoiseMode.Text = en ? "(berekening...)" : "";
    }

    private async void OnConnectClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_connected) { StopAll(); return; }

        bool   isServer    = _rbServer.IsChecked == true;
        int    captureIdx  = (_cbCapture.SelectedItem  as DeviceItem)?.Index ?? -1;
        int    playbackIdx = (_cbPlayback.SelectedItem as DeviceItem)?.Index ?? -1;
        int    port        = (int)(_nudPort.Value ?? 5000);

        _engine?.Dispose();
        _engine = new AudioEngine();
        _engine.StatusChanged      += msg => { AppendLog(msg); SetStatus(msg); };
        _engine.Error              += msg => { AppendLog($"⚠  {msg}"); SetStatus(msg, true); };
        _engine.ClientDisconnected += OnClientDisconnected;
        _engine.ConfigReceived     += OnConfigReceived;
        _engine.LevelChanged       += OnLevelChanged;
        _engine.CaptureGain  = (float)_sldCapVol.Value  / 100f;
        _engine.PlaybackGain = (float)_sldPbVol.Value   / 100f;
        ApplyTone();

        if (isServer)
        {
            _engine.SerialConfig1  = GetSerialConfig(1);
            _engine.SerialConfig2  = GetSerialConfig(2);
            _serverPort            = port;
            _serverCaptureIdx      = captureIdx;
            _serverPlaybackIdx     = playbackIdx;
            _connected = true; UpdateUI();
            await _engine.StartServerAsync(port, captureIdx, playbackIdx);
        }
        else
        {
            var    preset      = (_cbPreset.SelectedItem as AudioPreset) ?? AudioPresets.Default;
            bool   noiseSup    = _chkNoise.IsChecked == true;
            string host        = _txtHost.Text ?? "127.0.0.1";

            // Virtuele COM poorten voor client (leeg = niet gebruiken / auto PTY op Linux)
            _engine.VirtualComPort1 = (_cbVCom1.SelectedItem as VComItem)?.Port ?? "";
            _engine.VirtualComPort2 = (_cbVCom2.SelectedItem as VComItem)?.Port ?? "";

            _connected = true; UpdateUI();
            await _engine.StartClientAsync(host, port, captureIdx, playbackIdx, preset, noiseSup);
        }
    }

    private async void OnShortcutClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        _btnShortcut.IsEnabled = false;
        var r = await Shortcuts.CreateAsync(desktop: true, menu: true);
        AppendLog(r.Success ? $"{r.Message}. Verplaats je de map, maak de snelkoppeling dan opnieuw." : $"⚠ {r.Message}");
        _btnShortcut.IsEnabled = true;
    }

    private void OnFirewallClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Audiopoort + TCP-poorten van ingeschakelde seriële bruggen (alleen relevant op de server)
        var ports = new List<int> { (int)(_nudPort.Value ?? 5000) };
        if (_chkPort1.IsChecked == true) ports.Add((int)(_nudPort1Tcp.Value ?? 5001));
        if (_chkPort2.IsChecked == true) ports.Add((int)(_nudPort2Tcp.Value ?? 5002));
        try   { FirewallHelper.OpenPorts(ports.ToArray()); AppendLog($"Firewall: TCP {string.Join(", ", ports)} geopend."); }
        catch (Exception ex) { AppendLog($"Firewall mislukt: {ex.Message}"); }
    }

    private void OnClientDisconnected()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!_restarting && _rbServer.IsChecked == true)
            {
                _restarting = true;
                AppendLog("Client verbroken — wachten op nieuwe verbinding...");
                _engine?.Dispose(); _engine = null;
                _connected = false;
                _ = RestartServerAsync();
            }
        });
    }

    private async Task RestartServerAsync()
    {
        await Task.Delay(500);

        // Lees audio-apparaten opnieuw uit de UI — gebruiker kan ze gewijzigd hebben
        int captureIdx  = (_cbCapture.SelectedItem  as DeviceItem)?.Index ?? _serverCaptureIdx;
        int playbackIdx = (_cbPlayback.SelectedItem as DeviceItem)?.Index ?? _serverPlaybackIdx;
        _serverCaptureIdx  = captureIdx;
        _serverPlaybackIdx = playbackIdx;

        _engine = new AudioEngine();
        _engine.StatusChanged      += msg => { AppendLog(msg); SetStatus(msg); };
        _engine.Error              += msg => { AppendLog($"⚠  {msg}"); SetStatus(msg, true); };
        _engine.ClientDisconnected += OnClientDisconnected;
        _engine.ConfigReceived     += OnConfigReceived;
        _engine.LevelChanged       += OnLevelChanged;
        _engine.CaptureGain  = (float)_sldCapVol.Value  / 100f;
        _engine.PlaybackGain = (float)_sldPbVol.Value   / 100f;
        _engine.SerialConfig1 = GetSerialConfig(1);
        _engine.SerialConfig2 = GetSerialConfig(2);
        _connected = true; _restarting = false; UpdateUI();
        ApplyTone();
        await _engine.StartServerAsync(_serverPort, captureIdx, playbackIdx);
    }

    private void OnConfigReceived(BridgeConfig cfg)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_rbClient.IsChecked == true)
            {
                if (cfg.Port1.Enabled) AppendLog($"Server poort 1: {cfg.Port1.ComPort} {cfg.Port1.Baud} baud → TCP {cfg.Port1.TcpPort}");
                if (cfg.Port2.Enabled) AppendLog($"Server poort 2: {cfg.Port2.ComPort} {cfg.Port2.Baud} baud → TCP {cfg.Port2.TcpPort}");

                // Virtuele poort namen worden gelogged door AudioEngine zodra ze aangemaakt zijn
            }
            _tblNoiseMode.Text = _chkNoise.IsChecked == true ? "(actief)" : "";
        });
    }

    // ── VU meter ─────────────────────────────────────────────────────────────

    // Vaste kleuren: niet bij elke update nieuwe brush-objecten maken
    private static readonly IBrush VuGreen  = new SolidColorBrush(Color.Parse("#4caf50"));
    private static readonly IBrush VuYellow = new SolidColorBrush(Color.Parse("#ffc107"));
    private static readonly IBrush VuRed    = new SolidColorBrush(Color.Parse("#f44336"));
    private int _vuUpdatePending;
    private volatile bool _chkVuOn = true;   // kopie van _chkVu, leesbaar vanaf de audio-thread
    private float _vuCap, _vuPb;

    private void OnLevelChanged(float capLevel, float pbLevel)
    {
        if (_uiPaused || _chkVuOn == false) return;
        _vuCap = capLevel; _vuPb = pbLevel;
        // Max één openstaande UI-update; tussenliggende waarden worden overgeslagen
        if (Interlocked.Exchange(ref _vuUpdatePending, 1) == 1) return;
        Dispatcher.UIThread.Post(() =>
        {
            Interlocked.Exchange(ref _vuUpdatePending, 0);
            SetVu(_vuCapBar, _vuCap);
            SetVu(_vuPbBar,  _vuPb);
        }, DispatcherPriority.Background);
    }

    private static void SetVu(Border bar, float lvl)
    {
        // Logaritmische weergave: -60..0 dB → 0..1
        double frac = lvl <= 0.001f ? 0.0 : Math.Max(0.0, (20.0 * Math.Log10(lvl) + 60.0) / 60.0);
        double w = Math.Round(frac * VuMaxWidth);
        if (Math.Abs(bar.Width - w) >= 2) bar.Width = w;   // kleine wijzigingen niet hertekenen

        // groen < -12dB, geel -12..-3dB, rood > -3dB
        var brush = lvl > 0.71f ? VuRed : lvl > 0.25f ? VuYellow : VuGreen;
        if (!ReferenceEquals(bar.Background, brush)) bar.Background = brush;
    }

    // ── Testtoon ──────────────────────────────────────────────────────────────

    private void OnToneChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        bool en = _chkTone.IsChecked == true;
        _spToneSliders.IsEnabled = en;
        ApplyTone();
    }

    private void ApplyTone()
    {
        if (_engine == null) return;
        bool  en   = _chkTone.IsChecked == true;
        float freq = (float)_sldToneFreq.Value;
        float vol  = (float)_sldToneVol.Value / 100f;
        _engine.SetTone(en, freq, vol);
    }

    // ── Virtuele COM (com0com / PTY) ──────────────────────────────────────────

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Interoperability", "CA1416")]
    private void OnDetectCom0Com(object? sender, Avalonia.Interactivity.RoutedEventArgs? e)
    {
        bool isWindows = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
            System.Runtime.InteropServices.OSPlatform.Windows);

        if (!isWindows)
        {
            // Linux: PTY wordt automatisch aangemaakt, geen detectie nodig
            _tblVirtualInfo.Text = "Linux: een PTY (/dev/pts/N) wordt automatisch aangemaakt zodra je verbindt. " +
                                   "Je hoeft hier niets in te stellen — de poort wordt in het logvenster weergegeven.";
            _cbVCom1.Items.Clear();
            _cbVCom2.Items.Clear();
            return;
        }

        // Windows: zoek com0com paren
        if (!VirtualSerialBridge.IsCom0ComInstalled())
        {
            _tblVirtualInfo.Text = "⚠  com0com is niet geïnstalleerd. Download via: https://sourceforge.net/projects/com0com/\n" +
                                   "Na installatie opnieuw detecteren.";
            return;
        }

        var pairs = VirtualSerialBridge.DetectCom0ComPairs();
        if (pairs.Count == 0)
        {
            _tblVirtualInfo.Text = "com0com is geïnstalleerd maar er zijn geen poortparen gevonden. " +
                                   "Open de com0com setup en maak een paar aan.";
            return;
        }

        // Vul dropdowns
        // PortA = "outside" = logger-kant, PortB = "inside" = RadioBridge-kant
        _cbVCom1.Items.Clear();
        _cbVCom2.Items.Clear();

        // Eerste optie: niet gebruiken
        _cbVCom1.Items.Add(new VComItem("", "— niet gebruiken —"));
        _cbVCom2.Items.Add(new VComItem("", "— niet gebruiken —"));

        foreach (var pair in pairs)
        {
            if (pair.PortA == "" || pair.PortB == "") continue;
            // RadioBridge gebruikt PortB (inside), logger verbindt op PortA (outside)
            string label = $"{pair.PortB}  ←→  logger op {pair.PortA}";
            _cbVCom1.Items.Add(new VComItem(pair.PortB, label));
            _cbVCom2.Items.Add(new VComItem(pair.PortB, label));
        }

        // Selecteer eerste paar voor poort 1, tweede voor poort 2
        _cbVCom1.SelectedIndex = pairs.Count > 0 ? 1 : 0;
        _cbVCom2.SelectedIndex = pairs.Count > 1 ? 2 : 0;

        // Controleer of we echte COM-namen hebben (niet CNCA0 stijl)
        bool hasRealNames = pairs.All(p =>
            (p.PortA.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || p.PortA == "") &&
            (p.PortB.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || p.PortB == ""));

        var sb = new System.Text.StringBuilder();
        if (hasRealNames)
        {
            sb.AppendLine($"✅  {pairs.Count} com0com paar(en) gevonden:");
            foreach (var pair in pairs)
                sb.AppendLine($"  Paar {pair.PairId}: logger → {pair.PortA}   RadioBridge → {pair.PortB}");
            sb.Append("Selecteer hieronder welk paar voor poort 1 en poort 2 gebruikt wordt.");
        }
        else
        {
            sb.AppendLine($"⚠  {pairs.Count} paar(en) gevonden maar COM-nummers onbekend.");
            sb.AppendLine("Voer de poortnamen handmatig in of open com0com Setup.");
            sb.AppendLine();
            sb.AppendLine("Registry dump (diagnose):");
            sb.Append(VirtualSerialBridge.DebugRegistryDump());
        }
        _tblVirtualInfo.Text = sb.ToString();
    }

    // ── Stop ─────────────────────────────────────────────────────────────────

    private void StopAll()
    {
        _engine?.Stop(); _engine?.Dispose(); _engine = null;
        _connected = false; _restarting = false;
        _vuCapBar.Width = 0;
        _vuPbBar.Width  = 0;
        UpdateUI(); SetStatus("Gestopt"); AppendLog("Verbinding beëindigd.");
    }

    protected override void OnClosing(WindowClosingEventArgs e) { SaveSettings(); StopAll(); base.OnClosing(e); }

    // ── Muiswiel op sliders ───────────────────────────────────────────────────

    private static void EnableMouseWheel(Slider slider, double step)
    {
        slider.PointerWheelChanged += (_, e) =>
        {
            if (!slider.IsEnabled) return;
            double s = (e.KeyModifiers & Avalonia.Input.KeyModifiers.Shift) != 0 ? step * 10 : step;
            double v = slider.Value + Math.Sign(e.Delta.Y) * s;
            slider.Value = Math.Clamp(v, slider.Minimum, slider.Maximum);
            e.Handled = true;   // niet ook de pagina laten scrollen
        };
    }

    // ── Instellingen bewaren / herstellen ────────────────────────────────────

    private void LoadSettings()
    {
        _loadingSettings = true;
        try
        {
            var st = _settings = AppSettings.Load();

            _rbServer.IsChecked = st.IsServer;
            _rbClient.IsChecked = !st.IsServer;
            _txtHost.Text       = st.Host;
            _nudPort.Value      = st.Port;

            SelectByText(_cbCapture,  st.CaptureDevice);
            SelectByText(_cbPlayback, st.PlaybackDevice);
            SelectByText(_cbPreset,   st.Preset);
            _sldCapVol.Value    = Math.Clamp(st.CaptureVolume,  _sldCapVol.Minimum, _sldCapVol.Maximum);
            _sldPbVol.Value     = Math.Clamp(st.PlaybackVolume, _sldPbVol.Minimum,  _sldPbVol.Maximum);
            _chkNoise.IsChecked = st.NoiseFilter;
            _chkVu.IsChecked    = st.ShowVuMeters;
            _cbTheme.SelectedItem = Themes.Find(st.Theme).Name;

            _chkPort1.IsChecked = st.Serial1.Enabled;
            SelectByText(_cbPort1Com, st.Serial1.ComPort);
            _nudPort1Baud.Value = st.Serial1.Baud;
            _nudPort1Tcp.Value  = st.Serial1.TcpPort;

            _chkPort2.IsChecked = st.Serial2.Enabled;
            SelectByText(_cbPort2Com, st.Serial2.ComPort);
            _nudPort2Baud.Value = st.Serial2.Baud;
            _nudPort2Tcp.Value  = st.Serial2.TcpPort;

            SelectVCom(_cbVCom1, st.VirtualCom1);
            SelectVCom(_cbVCom2, st.VirtualCom2);

            _sldToneFreq.Value = Math.Clamp(st.ToneFrequency, _sldToneFreq.Minimum, _sldToneFreq.Maximum);
            _sldToneVol.Value  = Math.Clamp(st.ToneVolume,    _sldToneVol.Minimum,  _sldToneVol.Maximum);
        }
        finally { _loadingSettings = false; }
    }

    private void SaveSettings()
    {
        if (_loadingSettings) return;
        var st = _settings;
        st.IsServer       = _rbServer.IsChecked == true;
        st.Host           = _txtHost.Text ?? "";
        st.Port           = (int)(_nudPort.Value ?? 5000);
        st.CaptureDevice  = _cbCapture.SelectedItem?.ToString()  ?? st.CaptureDevice;
        st.PlaybackDevice = _cbPlayback.SelectedItem?.ToString() ?? st.PlaybackDevice;
        st.Preset         = _cbPreset.SelectedItem?.ToString()   ?? st.Preset;
        st.CaptureVolume  = _sldCapVol.Value;
        st.PlaybackVolume = _sldPbVol.Value;
        st.NoiseFilter    = _chkNoise.IsChecked == true;
        st.ShowVuMeters   = _chkVu.IsChecked == true;
        st.Theme          = _cbTheme.SelectedItem as string ?? st.Theme;

        st.Serial1.Enabled = _chkPort1.IsChecked == true;
        st.Serial1.ComPort = _cbPort1Com.SelectedItem?.ToString() ?? st.Serial1.ComPort;
        st.Serial1.Baud    = (int)(_nudPort1Baud.Value ?? 9600);
        st.Serial1.TcpPort = (int)(_nudPort1Tcp.Value  ?? 5001);
        st.Serial2.Enabled = _chkPort2.IsChecked == true;
        st.Serial2.ComPort = _cbPort2Com.SelectedItem?.ToString() ?? st.Serial2.ComPort;
        st.Serial2.Baud    = (int)(_nudPort2Baud.Value ?? 9600);
        st.Serial2.TcpPort = (int)(_nudPort2Tcp.Value  ?? 5002);

        // com0com keuzes alleen bijwerken als de lijst gevuld is (anders verlies je ze op Linux)
        if (_cbVCom1.SelectedItem is VComItem v1) st.VirtualCom1 = v1.Port;
        if (_cbVCom2.SelectedItem is VComItem v2) st.VirtualCom2 = v2.Port;

        st.ToneFrequency = _sldToneFreq.Value;
        st.ToneVolume    = _sldToneVol.Value;
        st.Save();
    }

    /// <summary>Opslaan 1 s na de laatste wijziging, zodat slepen met een slider niet honderd keer schrijft.</summary>
    private void SaveSettingsSoon()
    {
        if (_loadingSettings) return;
        if (Interlocked.Exchange(ref _savePending, 1) == 1) return;
        Dispatcher.UIThread.Post(async () =>
        {
            await Task.Delay(1000);
            Interlocked.Exchange(ref _savePending, 0);
            SaveSettings();
        });
    }

    private void HookSettingsSave()
    {
        void Changed(object? s, EventArgs e) => SaveSettingsSoon();

        _rbServer.IsCheckedChanged += Changed;
        _chkNoise.IsCheckedChanged += Changed;
        _chkVu.IsCheckedChanged    += Changed;
        _chkPort1.IsCheckedChanged += Changed;
        _chkPort2.IsCheckedChanged += Changed;
        _txtHost.TextChanged       += Changed;
        foreach (var cb in new[] { _cbTheme, _cbCapture, _cbPlayback, _cbPreset, _cbPort1Com, _cbPort2Com, _cbVCom1, _cbVCom2 })
            cb.SelectionChanged += Changed;
        foreach (var nud in new[] { _nudPort, _nudPort1Baud, _nudPort1Tcp, _nudPort2Baud, _nudPort2Tcp })
            nud.ValueChanged += Changed;
        foreach (var sld in new[] { _sldCapVol, _sldPbVol, _sldToneFreq, _sldToneVol })
            sld.ValueChanged += Changed;
    }

    private static void SelectByText(ComboBox cb, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (var item in cb.Items)
            if (item?.ToString() == text) { cb.SelectedItem = item; return; }
    }

    private static void SelectVCom(ComboBox cb, string port)
    {
        foreach (var item in cb.Items)
            if (item is VComItem v && v.Port == port) { cb.SelectedItem = item; return; }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private SerialPortConfig GetSerialConfig(int port) => port == 1
        ? new SerialPortConfig { Enabled = _chkPort1.IsChecked == true, ComPort = _cbPort1Com.SelectedItem?.ToString() ?? "", Baud = (int)(_nudPort1Baud.Value ?? 9600), TcpPort = (int)(_nudPort1Tcp.Value ?? 5001) }
        : new SerialPortConfig { Enabled = _chkPort2.IsChecked == true, ComPort = _cbPort2Com.SelectedItem?.ToString() ?? "", Baud = (int)(_nudPort2Baud.Value ?? 9600), TcpPort = (int)(_nudPort2Tcp.Value ?? 5002) };
}

internal record DeviceItem(int Index, string Name) { public override string ToString() => Name; }
internal record VComItem(string Port, string Label)  { public override string ToString() => Label; }
