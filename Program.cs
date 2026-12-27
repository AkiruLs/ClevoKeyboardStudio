using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace ClevoKeyboardStudio
{
    internal enum EffectMode
    {
        Static = 0,
        Rainbow = 1,
        Gradient = 2,
        Breathing = 3,
        Ambilight = 4
    }

    internal sealed class KeyboardPreset
    {
        public string Name;
        public EffectMode Mode;
        public Color StaticColor;
        public List<Color> Palette;
        public int MaxBrightPct;
        public int MinBrightPct;
        public double FineSpeedPct;
        public int SmoothPct;
        public int AmbiMode;
        public int AmbiZone;
        public bool PressKb;
        public bool PressMouse;
        public bool PressHold;
        public int PressColorMode;
        public int PressMinBrightPct;
        public int KeyFallback;
        public Dictionary<int, Color> KeyColors;
        public bool AudioOn;
        public int AudioGainPct;
        public int AudioMinBrightPct;

        public string BuildSummary()
        {
            string[] mNames = Loc.IsEn
                ? new[] { "Static", "Rainbow", "Gradient", "Breathing", "Screen" }
                : new[] { "Один цвет", "Радуга", "Переливание", "Дыхание", "Экран" };
            string[] zNames = Loc.IsEn
                ? new[] { "Full", "Bottom", "Region" }
                : new[] { "Весь", "Низ", "Область" };
            var parts = new List<string>();
            string modeTxt = mNames[Math.Max(0, Math.Min(4, (int)Mode))];
            if (Mode == EffectMode.Ambilight) modeTxt += " (" + zNames[Math.Max(0, Math.Min(2, AmbiZone))] + ")";
            parts.Add(modeTxt);
            if (PressKb || PressMouse)
                parts.Add(PressColorMode == 3
                    ? (Loc.T("По клавишам", "Per-key") + " (" + (KeyColors != null ? KeyColors.Count : 0) + ")")
                    : Loc.T("Реакция", "Reaction"));
            if (AudioOn) parts.Add(Loc.T("Звук (EQ)", "Audio (EQ)"));
            return string.Join(" · ", parts.ToArray());
        }

        public static string SerializeKeyMap(IDictionary<int, Color> map)
        {
            if (map == null || map.Count == 0) return "";
            var parts = new List<string>(map.Count);
            foreach (var kv in map)
                parts.Add(kv.Key.ToString("X2", CultureInfo.InvariantCulture) + ":" + kv.Value.ToArgb().ToString("X8", CultureInfo.InvariantCulture));
            return string.Join(",", parts.ToArray());
        }

        public static Dictionary<int, Color> DeserializeKeyMap(string raw)
        {
            var dict = new Dictionary<int, Color>();
            if (string.IsNullOrWhiteSpace(raw)) return dict;
            foreach (string item in raw.Split(','))
            {
                int sep = item.IndexOf(':');
                if (sep <= 0) continue;
                int vk, argb;
                if (int.TryParse(item.Substring(0, sep), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out vk) &&
                    int.TryParse(item.Substring(sep + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out argb))
                {
                    if (vk > 0 && vk < 256) dict[vk] = Color.FromArgb(argb);
                }
            }
            return dict;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append((Name ?? "Preset").Replace("|", " ").Replace(";", " ")).Append('|');
            sb.Append((int)Mode).Append('|');
            sb.Append(StaticColor.ToArgb().ToString("X8", CultureInfo.InvariantCulture)).Append('|');
            sb.Append(MaxBrightPct).Append('|').Append(MinBrightPct).Append('|');
            sb.Append(FineSpeedPct.ToString("0.#", CultureInfo.InvariantCulture)).Append('|').Append(SmoothPct).Append('|');
            sb.Append(AmbiMode).Append('|').Append(AmbiZone).Append('|');
            sb.Append(PressKb ? 1 : 0).Append('|').Append(PressMouse ? 1 : 0).Append('|').Append(PressHold ? 1 : 0).Append('|');
            sb.Append(PressColorMode).Append('|').Append(PressMinBrightPct).Append('|');
            sb.Append(AudioOn ? 1 : 0).Append('|').Append(AudioGainPct).Append('|').Append(AudioMinBrightPct).Append('|');
            if (Palette != null && Palette.Count > 0)
            {
                for (int i = 0; i < Palette.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(Palette[i].ToArgb().ToString("X8", CultureInfo.InvariantCulture));
                }
            }
            sb.Append('|').Append(KeyFallback).Append('|').Append(SerializeKeyMap(KeyColors));
            return sb.ToString();
        }

        public static KeyboardPreset Deserialize(string raw, KeyboardPreset fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            try
            {
                string[] p = raw.Split('|');
                if (p.Length < 17) return fallback;
                var pr = new KeyboardPreset
                {
                    Name = p[0],
                    Mode = (EffectMode)Math.Max(0, Math.Min(4, int.Parse(p[1], CultureInfo.InvariantCulture))),
                    StaticColor = Color.FromArgb(int.Parse(p[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture)),
                    MaxBrightPct = Math.Max(10, Math.Min(100, int.Parse(p[3], CultureInfo.InvariantCulture))),
                    MinBrightPct = Math.Max(0, Math.Min(100, int.Parse(p[4], CultureInfo.InvariantCulture))),
                    FineSpeedPct = Math.Max(1.0, Math.Min(100.0, double.Parse(p[5], CultureInfo.InvariantCulture))),
                    SmoothPct = Math.Max(0, Math.Min(100, int.Parse(p[6], CultureInfo.InvariantCulture))),
                    AmbiMode = Math.Max(0, Math.Min(1, int.Parse(p[7], CultureInfo.InvariantCulture))),
                    AmbiZone = Math.Max(0, Math.Min(2, int.Parse(p[8], CultureInfo.InvariantCulture))),
                    PressKb = int.Parse(p[9], CultureInfo.InvariantCulture) != 0,
                    PressMouse = int.Parse(p[10], CultureInfo.InvariantCulture) != 0,
                    PressHold = int.Parse(p[11], CultureInfo.InvariantCulture) != 0,
                    PressColorMode = Math.Max(0, Math.Min(3, int.Parse(p[12], CultureInfo.InvariantCulture))),
                    PressMinBrightPct = Math.Max(0, Math.Min(100, int.Parse(p[13], CultureInfo.InvariantCulture))),
                    AudioOn = int.Parse(p[14], CultureInfo.InvariantCulture) != 0,
                    AudioGainPct = Math.Max(100, Math.Min(400, int.Parse(p[15], CultureInfo.InvariantCulture))),
                    AudioMinBrightPct = Math.Max(0, Math.Min(100, int.Parse(p[16], CultureInfo.InvariantCulture))),
                    Palette = new List<Color>(),
                    KeyFallback = 0,
                    KeyColors = new Dictionary<int, Color>()
                };
                if (p.Length > 17 && !string.IsNullOrWhiteSpace(p[17]))
                {
                    foreach (string hex in p[17].Split(','))
                    {
                        int argb;
                        if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out argb))
                            pr.Palette.Add(Color.FromArgb(argb));
                    }
                }
                if (pr.Palette.Count == 0) pr.Palette.Add(pr.StaticColor);
                if (p.Length > 18)
                {
                    int kf;
                    if (int.TryParse(p[18], NumberStyles.Integer, CultureInfo.InvariantCulture, out kf))
                        pr.KeyFallback = Math.Max(0, Math.Min(2, kf));
                }
                if (p.Length > 19) pr.KeyColors = DeserializeKeyMap(p[19]);
                return pr;
            }
            catch { return fallback; }
        }
    }

    internal sealed class MainForm : Form
    {
        private const int WinW = 884;
        private const int WinH = 622;
        private const int SideW = 218;
        private const int HeaderH = 48;
        private const int ContentX = SideW + 20;
        private const int ContentY = HeaderH + 14;
        private const int ContentW = WinW - SideW - 40; // 626
        private const int ContentH = WinH - ContentY - 16; // 544

        private const int InnerX = 18;
        private const int InnerW = ContentW - InnerX * 2; // 590
        private const int LabelW = 122;
        private const int CtrlX = InnerX + 126; // 144
        private const int ValW = 54;
        private const int ValX = ContentW - InnerX - ValW; // 554
        private const int FullSliderW = ValX - CtrlX - 8; // 402
        private const int MaxGradientColors = 16;

        private static readonly Color[] QuickStaticSwatches =
        {
            Color.FromArgb(255, 255, 255), Color.FromArgb(255, 212, 162), Color.FromArgb(56, 216, 224), Color.FromArgb(56, 163, 241),
            Color.FromArgb(148, 108, 255), Color.FromArgb(245, 72, 108), Color.FromArgb(255, 158, 56), Color.FromArgb(72, 224, 138)
        };

        private readonly KeyboardController _kb = new KeyboardController();
        private readonly AudioSpectrumMonitor _audio = new AudioSpectrumMonitor();
        private readonly FastScreenSampler _screenSampler = new FastScreenSampler();
        private readonly Timer _effectTimer = new Timer();
        private readonly Timer _toastTimer = new Timer();
        private readonly Timer _resumeTimer = new Timer();
        private readonly Timer _startupUpdateTimer = new Timer();
        private readonly ToolTip _tip = new ToolTip();
        private readonly NotifyIcon _trayIcon;
        private readonly string _settingsPath;
        private bool _suppressEvents = false;
        private bool _hasSavedMode = false;
        private bool _applyOnFirstShow = false;
        private bool _bypassUnsavedPrompt = false;
        private bool _skipRestoreForUpdate = false;
        private int _resumeStep = 0;

        // Single-instance wakeup
        private EventWaitHandle _activateEvent;
        private RegisteredWaitHandle _activateWaitReg;

        // Update state
        private bool _checkUpdatesOnStartup = true;
        private bool _checkingUpdate = false;
        private UpdateCheckResult _latestUpdate = null;

        // Save / Preview state
        private bool _autoSave = true;
        private bool _hasUnsavedChanges = false;
        private bool _previewCalibrated = false;

        // Chrome & Navigation
        private Panel _sidebar, _topBar, _liveStrip;
        private Label _lblPageTitle, _lblToast;
        private StudioButton _btnLang, _btnSaveNow, _btnPreviewCalMode, _btnUpdateBanner, _btnResetAll, _btnToTray;
        private StudioToggle _tglAutoSave;
        private KeyboardStagePreview _kbPreview;
        private StudioNavItem _navLight, _navReact, _navCal, _navPresets;
        private ToolStripMenuItem _miOpen, _miResetExit, _miExit;
        private int _activeTab = 0;

        // 4 Workspace Pages
        private Panel _pageLight, _pageReact, _pageCal, _pagePresets;

        // Page 0: Lighting
        private StudioCard _cardMode, _cardTune, _cardQuickLayers;
        private Label _lblModeHeading, _lblTuneHeading, _lblQuickLayersHeading;
        private StudioSegmented _segMode;
        private StudioButton _btnPickMainColor, _btnOpenPalette, _btnJumpReact;
        private Label _lblQuickColorsTitle;
        private Panel _pnlQuickSwatches;
        private GradientPreviewBar _rainbowBar, _gradBar;
        private Label _lblPaletteTitle;
        private StudioButton _btnAddColor;
        private FlowLayoutPanel _flpColors;
        private Label _lblAmbiModeTitle, _lblAmbiZoneTitle, _lblAmbiRectInfo;
        private StudioSegmented _segAmbiMode, _segAmbiZone;
        private StudioButton _btnSelectRegion;
        private Label _lblBrightTitle, _lblMaxBrightTitle, _lblMinBrightTitle, _lblSpeedTitle, _lblSmoothTitle;
        private StudioSlider _sldBrightness, _sldMaxBright, _sldMinBright, _sldSpeed, _sldSmooth;
        private Label _lblBrightnessVal, _lblMaxBrightVal, _lblMinBrightVal, _lblSpeedVal, _lblSmoothVal;
        private StudioButton _btnPauseResume, _btnSpeedMinus, _btnSpeedPlus;
        private Panel _divTuneMotion;
        private StudioToggle _tglQuickPressKb, _tglQuickPressMouse, _tglQuickAudio;

        // Page 1: Reaction & Audio
        private Label _lblPressHeading, _lblAttackTitle, _lblDecayTitle, _lblPressMinTitle, _lblPressColorTitle;
        private StudioToggle _tglPressKb, _tglPressMouse, _tglPressHold;
        private StudioSlider _sldAttack, _sldDecay, _sldPressMinBright;
        private Label _lblAttackVal, _lblDecayVal, _lblPressMinVal;
        private StudioSegmented _segPressColorMode;
        private Panel _pnlNextPressColor;
        private StudioButton _btnStepPressColor, _btnEditKeyColors;
        private LevelMeterBar _pressMeter;
        private Label _lblAudioHeading, _lblEqHint, _lblAudioGainTitle, _lblAudioMinTitle;
        private StudioToggle _tglAudio;
        private StudioSegmented _segEqPreset;
        private StudioSlider _sldAudioGain, _sldAudioMinBright;
        private Label _lblAudioGainVal, _lblAudioMinVal, _lblAudioStatus;
        private EqualizerCurveControl _eqControl;

        // Page 2: Calibration & Updates
        private Label _lblCalHeading, _lblCalSub, _lblCalBaseInfo, _lblCalSrcTitle, _lblCalOutTitle;
        private Panel _pnlCalSrc, _pnlCalOut;
        private StudioSlider _sldKbCalR, _sldKbCalG, _sldKbCalB;
        private Label _lblKbCalR, _lblKbCalG, _lblKbCalB;
        private StudioButton _btnTestWhite, _btnResetCal;
        private Label _lblBehHeading, _lblUpdateStatus;
        private StudioToggle _tglRestoreOnExit, _tglMinToTray, _tglAutoUpdateCheck;
        private StudioButton _btnCheckUpdates, _btnOpenSettingsDir;

        // Page 3: Presets
        private Label _lblPresetsHeading, _lblPresetsSub, _lblFilePresetsHeading, _lblFilePresetsSub;
        private readonly KeyboardPreset[] _presets = new KeyboardPreset[4];
        private readonly Panel[] _presetColorBar = new Panel[4];
        private readonly Label[] _presetNameLbl = new Label[4];
        private readonly Label[] _presetSubLbl = new Label[4];
        private readonly StudioButton[] _presetLoadBtn = new StudioButton[4];
        private readonly StudioButton[] _presetSaveBtn = new StudioButton[4];
        private readonly StudioButton[] _presetRenBtn = new StudioButton[4];
        private StudioButton _btnExportPreset, _btnImportPreset;
        private int _activePresetIdx = -1;

        // Runtime State
        private EffectMode _activeMode = EffectMode.Static;
        private readonly List<Color> _gradientColors = new List<Color>();
        private readonly Dictionary<int, Color> _keyColorMap = new Dictionary<int, Color>();
        private int _keyUnmappedFallback = 0;
        private Color _staticColor = Color.FromArgb(0, 127, 200);
        private Color _currentUnscaledColor = Color.FromArgb(0, 127, 200);
        private Color _currentRenderedColor = Color.FromArgb(0, 127, 200);
        private double _phase = 0.0;
        private double _fineSpeedPct = 35.0;
        private int _smoothPct = 20;
        private int _maxBrightPct = 100;
        private int _minBrightPct = 0;
        private bool _isPaused = false;
        private bool _restoreOnExit = true;
        private bool _minimizeToTray = true;

        // Screen sampling state
        private int _ambiColorMode = 0;
        private int _ambiZone = 0;
        private RectangleF _ambiCustomNorm = new RectangleF(0.0f, 0.66f, 1.0f, 0.34f);
        private bool _ambiInitialized = false;
        private double _ambiR = 0, _ambiG = 127, _ambiB = 200;

        // Press state
        private bool _pressKb = false, _pressMouse = false, _pressHold = false;
        private int _pressAttackPct = 10, _pressDecayPct = 42, _pressMinBrightPct = 0, _pressColorMode = 0, _pressColorIndex = 0;
        private readonly Random _rng = new Random();
        private double _lastRandomHue = -100.0;
        private Color _nextRandomColor = Color.FromArgb(255, 64, 128);
        private Color _activePressColor = Color.FromArgb(56, 163, 241);
        private double _pressLevel = 0.0, _pressTarget = 0.0;

        // Audio state
        private bool _overlayAudio = false;
        private int _audioGainPct = 200, _audioMinBrightPct = 0;
        private double _audioLevel = 0.0;
        private readonly float[] _eqBandsLive = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _eqWeightsLoaded = new float[AudioSpectrumMonitor.BandCount];
        private DateTime _lastTick = DateTime.UtcNow;

        // White test state
        private bool _whiteTestActive = false;
        private Color _preWhiteStaticColor = Color.FromArgb(0, 127, 200);
        private EffectMode _preWhiteMode = EffectMode.Static;
        private bool _preWhitePaused = false;

        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.Style |= 0x20000 | 0x80000; return cp; }
        }

        internal void AttachSingleInstanceEvent(EventWaitHandle activateEvent)
        {
            _activateEvent = activateEvent;
            _activateWaitReg = ThreadPool.RegisterWaitForSingleObject(activateEvent, (state, timedOut) =>
            {
                if (IsDisposed) return;
                try { BeginInvoke((Action)ShowFromTray); } catch { }
            }, null, Timeout.Infinite, false);
        }

        public MainForm()
        {
            Loc.IsEn = !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);
            GitHubUpdater.CleanupLeftoverStagedFiles(Application.ExecutablePath);

            Text = "Clevo Keyboard Studio";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(WinW, WinH);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            BackColor = StudioTheme.Bg;
            ForeColor = StudioTheme.TextPrimary;
            Font = StudioTheme.BodyFont;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            for (int i = 0; i < _eqWeightsLoaded.Length; i++) _eqWeightsLoaded[i] = 1.0f;
            _settingsPath = ResolveSettingsPath("ClevoKeyboardStudio");

            _kb.Initialize();
            if (_kb.IsAvailable) _staticColor = _kb.InitialColor;
            _currentUnscaledColor = _staticColor;
            _currentRenderedColor = _staticColor;
            _activePressColor = _staticColor;

            _gradientColors.Add(_staticColor);
            _gradientColors.Add(Color.FromArgb(245, 72, 108));
            _gradientColors.Add(Color.FromArgb(56, 210, 178));

            InitDefaultPresets();
            LoadSettings();
            _nextRandomColor = PickNextRandomColor();

            BuildUi();

            var trayMenu = new ContextMenuStrip();
            _miOpen = new ToolStripMenuItem("", null, (s, e) => ShowFromTray());
            _miResetExit = new ToolStripMenuItem("", null, (s, e) => { _bypassUnsavedPrompt = true; StopEffect(); _kb.RestoreInitial(); Close(); });
            _miExit = new ToolStripMenuItem("", null, (s, e) => Close());
            trayMenu.Items.AddRange(new ToolStripItem[] { _miOpen, _miResetExit, _miExit });

            _trayIcon = new NotifyIcon { Text = "Clevo Keyboard Studio", Icon = this.Icon ?? SystemIcons.Application, ContextMenuStrip = trayMenu, Visible = true };
            _trayIcon.DoubleClick += (s, e) => ShowFromTray();

            _effectTimer.Interval = 50; _effectTimer.Tick += EffectTimer_Tick;
            _toastTimer.Interval = 2400; _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); if (_lblToast != null) _lblToast.Text = ""; };
            _resumeTimer.Interval = 800; _resumeTimer.Tick += ResumeTimer_Tick;
            _startupUpdateTimer.Interval = 1600;
            _startupUpdateTimer.Tick += (s, e) => { _startupUpdateTimer.Stop(); if (_checkUpdatesOnStartup) CheckForUpdatesAsync(userInitiated: false); };

            try
            {
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
                SystemEvents.SessionSwitch += OnSessionSwitch;
            }
            catch { }

            ApplyLanguage();
            RebuildColorChips();
            UpdatePressColorUi();
            UpdateCalibrationPreview();
            RefreshPresetRowsUi();
            UpdateSaveControlsUi();
            UpdateKbStagePreview();
            SelectTab(0);

            _applyOnFirstShow = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_applyOnFirstShow)
            {
                _applyOnFirstShow = false;
                if (_overlayAudio) _audio.Start();
                if (_hasSavedMode && (_activeMode != EffectMode.Static || AnyReactiveOverlay()))
                    SetMode(_activeMode, applyImmediately: true);
                else if (AnyReactiveOverlay())
                    EnsureTimerState();
                UpdateAudioStatusText();
                if (_checkUpdatesOnStartup) _startupUpdateTimer.Start();
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_POWERBROADCAST = 0x0218;
            if (m.Msg == WM_POWERBROADCAST)
            {
                int wp = m.WParam.ToInt32();
                if (wp == 0x0007 || wp == 0x0012) ScheduleResumeReapply();
            }
            base.WndProc(ref m);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)ScheduleResumeReapply); } catch { } }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect)
            { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)ScheduleResumeReapply); } catch { } }
        }

        private void ScheduleResumeReapply()
        {
            if (IsDisposed) return;
            _resumeStep = 0; _resumeTimer.Stop(); _resumeTimer.Interval = 800; _resumeTimer.Start();
        }

        private void ResumeTimer_Tick(object sender, EventArgs e)
        {
            _resumeStep++;
            ReapplyHardwareAfterWake();
            if (_resumeStep == 1) _resumeTimer.Interval = 1500;
            else if (_resumeStep == 2) _resumeTimer.Interval = 2000;
            else _resumeTimer.Stop();
        }

        private void ReapplyHardwareAfterWake()
        {
            if (IsDisposed) return;
            if (_kb.IsAvailable)
            {
                if (_sldBrightness != null) _kb.SetBrightnessLevel(_sldBrightness.Value);
                Color logical = _whiteTestActive ? Color.White : GetCurrentLogicalColor();
                Color final = ColorUtils.ApplyMaxBrightness(logical, _maxBrightPct);
                _currentRenderedColor = final;
                _kb.BeginSetAllColor(final, true);
            }
            if ((_activeMode != EffectMode.Static || AnyReactiveOverlay()) && !_isPaused && !_whiteTestActive && !_effectTimer.Enabled)
                EnsureTimerState();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1);
        }

        private void BeginWindowDrag(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { DwmNative.ReleaseCapture(); DwmNative.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); }
        }

        private void ShowToast(string msg) { if (_lblToast == null) return; _lblToast.Text = msg; _toastTimer.Stop(); _toastTimer.Start(); }

        // === GITHUB AUTO-UPDATER ===
        private void CheckForUpdatesAsync(bool userInitiated)
        {
            if (_checkingUpdate) return;
            _checkingUpdate = true;
            if (userInitiated && _lblUpdateStatus != null)
            {
                _lblUpdateStatus.Text = Loc.T("Проверка GitHub...", "Checking GitHub...");
                _lblUpdateStatus.ForeColor = StudioTheme.Accent;
            }
            if (_btnCheckUpdates != null) _btnCheckUpdates.Enabled = false;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                UpdateCheckResult res = GitHubUpdater.CheckLatest();
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _checkingUpdate = false;
                        if (_btnCheckUpdates != null) _btnCheckUpdates.Enabled = true;

                        if (!res.Success)
                        {
                            if (userInitiated && _lblUpdateStatus != null)
                            {
                                _lblUpdateStatus.Text = Loc.T("Нет связи с GitHub", "Could not reach GitHub");
                                _lblUpdateStatus.ForeColor = StudioTheme.TextMuted;
                            }
                            return;
                        }

                        if (res.UpdateAvailable)
                        {
                            _latestUpdate = res;
                            if (_btnUpdateBanner != null)
                            {
                                _btnUpdateBanner.Text = Loc.T("Обновить до ", "Update ") + res.LatestTag;
                                _btnUpdateBanner.Visible = true;
                                _btnUpdateBanner.Invalidate();
                            }
                            if (_lblUpdateStatus != null)
                            {
                                _lblUpdateStatus.Text = Loc.T("Доступна версия ", "Available: ") + res.LatestTag;
                                _lblUpdateStatus.ForeColor = StudioTheme.Accent;
                            }
                            if (userInitiated) OpenUpdateDialog();
                        }
                        else
                        {
                            _latestUpdate = null;
                            if (_btnUpdateBanner != null) _btnUpdateBanner.Visible = false;
                            if (_lblUpdateStatus != null)
                            {
                                _lblUpdateStatus.Text = Loc.T("Актуальная версия (v", "Up to date (v") + AppInfo.CurrentVersion + ")";
                                _lblUpdateStatus.ForeColor = StudioTheme.StatusOk;
                            }
                            if (userInitiated) ShowToast(Loc.T("Последняя версия", "Up to date"));
                        }
                    }));
                }
                catch { }
            });
        }

        private void OpenUpdateDialog()
        {
            if (_latestUpdate == null || !_latestUpdate.UpdateAvailable) return;
            using (var dlg = new UpdateDialog(_latestUpdate))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ReadyToRestart && !string.IsNullOrEmpty(dlg.StagedExePath))
                {
                    SaveSettingsToDisk();
                    _hasUnsavedChanges = false;
                    string err;
                    if (GitHubUpdater.LaunchReplaceAndRestart(dlg.StagedExePath, Application.ExecutablePath, out err))
                    {
                        _bypassUnsavedPrompt = true;
                        _skipRestoreForUpdate = true;
                        Close();
                    }
                    else
                    {
                        MessageBox.Show(this, Loc.T("Не удалось запустить замену файла:\n", "Failed to start updater:\n") + err, "Clevo Keyboard Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }

        // === SAVE / AUTOSAVE ===
        private void OnSettingChanged()
        {
            if (_autoSave) { SaveSettingsToDisk(); _hasUnsavedChanges = false; }
            else _hasUnsavedChanges = true;
            UpdateSaveControlsUi();
        }

        private void ManualSaveNow()
        {
            SaveSettingsToDisk(); _hasUnsavedChanges = false; UpdateSaveControlsUi();
            ShowToast(Loc.T("Сохранено", "Saved"));
        }

        private void UpdateSaveControlsUi()
        {
            if (_btnSaveNow == null) return;
            _btnSaveNow.Text = Loc.T("Сохранить", "Save");
            _btnSaveNow.Primary = _hasUnsavedChanges;
            _btnSaveNow.Subtle = !_hasUnsavedChanges;
            _btnSaveNow.Invalidate();
        }

        private void PersistAutoSaveFlagOnly(bool val)
        {
            try
            {
                if (!File.Exists(_settingsPath)) { SaveSettingsToDisk(); return; }
                var lines = new List<string>(File.ReadAllLines(_settingsPath, Encoding.UTF8));
                bool replaced = false;
                for (int i = 0; i < lines.Count; i++)
                    if (lines[i].StartsWith("AutoSave=", StringComparison.Ordinal)) { lines[i] = "AutoSave=" + (val ? 1 : 0); replaced = true; break; }
                if (!replaced) lines.Add("AutoSave=" + (val ? 1 : 0));
                File.WriteAllLines(_settingsPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void InitDefaultPresets()
        {
            _presets[0] = new KeyboardPreset
            {
                Name = Loc.T("Спокойный цвет", "Clean Static"), Mode = EffectMode.Static, StaticColor = _staticColor,
                Palette = new List<Color> { _staticColor, Color.FromArgb(245, 72, 108), Color.FromArgb(56, 210, 178) },
                MaxBrightPct = 100, MinBrightPct = 0, FineSpeedPct = 35, SmoothPct = 20, AmbiMode = 0, AmbiZone = 1,
                PressKb = false, PressMouse = false, PressHold = false, PressColorMode = 0, PressMinBrightPct = 0, KeyFallback = 0, KeyColors = new Dictionary<int, Color>(),
                AudioOn = false, AudioGainPct = 200, AudioMinBrightPct = 0
            };
            _presets[1] = new KeyboardPreset
            {
                Name = Loc.T("Атмосфера экрана", "Screen Ambilight"), Mode = EffectMode.Ambilight, StaticColor = Color.FromArgb(56, 163, 241),
                Palette = new List<Color> { Color.FromArgb(56, 163, 241), Color.FromArgb(245, 72, 108) },
                MaxBrightPct = 100, MinBrightPct = 18, FineSpeedPct = 35, SmoothPct = 35, AmbiMode = 0, AmbiZone = 1,
                PressKb = false, PressMouse = false, PressHold = false, PressColorMode = 0, PressMinBrightPct = 0, KeyFallback = 0, KeyColors = new Dictionary<int, Color>(),
                AudioOn = false, AudioGainPct = 200, AudioMinBrightPct = 0
            };
            _presets[2] = new KeyboardPreset
            {
                Name = Loc.T("Музыка и эквалайзер", "Audio Equalizer"), Mode = EffectMode.Gradient, StaticColor = Color.FromArgb(148, 108, 255),
                Palette = new List<Color> { Color.FromArgb(56, 163, 241), Color.FromArgb(148, 108, 255), Color.FromArgb(245, 72, 108) },
                MaxBrightPct = 100, MinBrightPct = 0, FineSpeedPct = 24, SmoothPct = 45, AmbiMode = 0, AmbiZone = 0,
                PressKb = false, PressMouse = false, PressHold = false, PressColorMode = 0, PressMinBrightPct = 0, KeyFallback = 0, KeyColors = new Dictionary<int, Color>(),
                AudioOn = true, AudioGainPct = 240, AudioMinBrightPct = 12
            };
            _presets[3] = new KeyboardPreset
            {
                Name = Loc.T("Игровой отклик", "Gaming WASD"), Mode = EffectMode.Rainbow, StaticColor = Color.FromArgb(72, 224, 138),
                Palette = new List<Color> { Color.FromArgb(245, 72, 108), Color.FromArgb(255, 162, 56), Color.FromArgb(56, 216, 224) },
                MaxBrightPct = 100, MinBrightPct = 0, FineSpeedPct = 30, SmoothPct = 65, AmbiMode = 0, AmbiZone = 0,
                PressKb = true, PressMouse = false, PressHold = true, PressColorMode = 3, PressMinBrightPct = 15, KeyFallback = 0,
                KeyColors = new Dictionary<int, Color>
                {
                    { 0x57, Color.FromArgb(72, 224, 138) }, { 0x41, Color.FromArgb(56, 216, 224) }, { 0x53, Color.FromArgb(56, 163, 241) },
                    { 0x44, Color.FromArgb(56, 216, 224) }, { 0x20, Color.FromArgb(255, 255, 255) }, { 0x52, Color.FromArgb(255, 158, 56) }
                },
                AudioOn = false, AudioGainPct = 200, AudioMinBrightPct = 0
            };
        }

        private KeyboardPreset CaptureCurrentPreset(string name)
        {
            return new KeyboardPreset
            {
                Name = name, Mode = _activeMode, StaticColor = _staticColor, Palette = new List<Color>(_gradientColors),
                MaxBrightPct = _maxBrightPct, MinBrightPct = _minBrightPct, FineSpeedPct = _fineSpeedPct, SmoothPct = _smoothPct,
                AmbiMode = _ambiColorMode, AmbiZone = _ambiZone, PressKb = _pressKb, PressMouse = _pressMouse, PressHold = _pressHold,
                PressColorMode = _pressColorMode, PressMinBrightPct = _pressMinBrightPct, KeyFallback = _keyUnmappedFallback,
                KeyColors = new Dictionary<int, Color>(_keyColorMap), AudioOn = _overlayAudio, AudioGainPct = _audioGainPct, AudioMinBrightPct = _audioMinBrightPct
            };
        }

        private void ApplyPresetObject(KeyboardPreset p, int slotIdx, string toast)
        {
            if (p == null) return;
            ClearWhiteTestState();
            _activePresetIdx = slotIdx;

            _suppressEvents = true;
            _activeMode = p.Mode; _staticColor = p.StaticColor; _currentUnscaledColor = _staticColor;
            _gradientColors.Clear();
            if (p.Palette != null && p.Palette.Count > 0) _gradientColors.AddRange(p.Palette); else _gradientColors.Add(_staticColor);
            _maxBrightPct = p.MaxBrightPct; _minBrightPct = p.MinBrightPct; _fineSpeedPct = p.FineSpeedPct; _smoothPct = p.SmoothPct;
            _ambiColorMode = p.AmbiMode; _ambiZone = p.AmbiZone;
            _pressKb = p.PressKb; _pressMouse = p.PressMouse; _pressHold = p.PressHold;
            _pressColorMode = Math.Max(0, Math.Min(3, p.PressColorMode)); _pressMinBrightPct = p.PressMinBrightPct;
            _keyUnmappedFallback = Math.Max(0, Math.Min(2, p.KeyFallback));
            _keyColorMap.Clear(); if (p.KeyColors != null) foreach (var kv in p.KeyColors) _keyColorMap[kv.Key] = kv.Value;
            _overlayAudio = p.AudioOn; _audioGainPct = p.AudioGainPct; _audioMinBrightPct = p.AudioMinBrightPct;

            _segMode.SelectedIndex = (int)_activeMode;
            _btnPickMainColor.CustomFill = _staticColor; _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor); _btnPickMainColor.Invalidate();
            _segAmbiMode.SelectedIndex = _ambiColorMode; _segAmbiZone.SelectedIndex = _ambiZone;
            _sldMaxBright.Value = _maxBrightPct; _lblMaxBrightVal.Text = _maxBrightPct + "%";
            _sldMinBright.Value = _minBrightPct; _lblMinBrightVal.Text = _minBrightPct + "%";
            _sldSpeed.Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct))); _lblSpeedVal.Text = FormatSpeed(_fineSpeedPct);
            _sldSmooth.Value = _smoothPct; _lblSmoothVal.Text = _smoothPct + "%";
            _tglPressKb.Checked = _pressKb; _tglQuickPressKb.Checked = _pressKb;
            _tglPressMouse.Checked = _pressMouse; _tglQuickPressMouse.Checked = _pressMouse;
            _tglPressHold.Checked = _pressHold;
            _sldPressMinBright.Value = _pressMinBrightPct; _lblPressMinVal.Text = _pressMinBrightPct + "%";
            _segPressColorMode.SelectedIndex = _pressColorMode;
            _tglAudio.Checked = _overlayAudio; _tglQuickAudio.Checked = _overlayAudio;
            _sldAudioGain.Value = _audioGainPct; _lblAudioGainVal.Text = _audioGainPct + "%";
            _sldAudioMinBright.Value = _audioMinBrightPct; _lblAudioMinVal.Text = _audioMinBrightPct + "%";
            _suppressEvents = false;

            if (_overlayAudio) _audio.Start(); else { _audio.Stop(); _eqControl.ClearSpectrum(); }
            RebuildColorChips(); UpdatePressColorUi(); UpdateAudioStatusText(); UpdateCalibrationPreview(); ReflowLightPage();
            SetMode(_activeMode, applyImmediately: true); RefreshPresetRowsUi(); UpdateNavIndicators(); OnSettingChanged();
            ShowToast(toast);
        }

        private void BuildUi()
        {
            // === Left Sidebar ===
            _sidebar = new BufferedPanel { Location = new Point(1, 1), Size = new Size(SideW - 1, WinH - 2), BackColor = StudioTheme.SidebarBg };
            _sidebar.Paint += Sidebar_Paint;
            _sidebar.MouseDown += BeginWindowDrag;

            var lblBrand = new Label { Text = "Clevo Studio", Location = new Point(44, 14), Size = new Size(160, 28), Font = StudioTheme.WordmarkFont, ForeColor = StudioTheme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft };
            lblBrand.MouseDown += BeginWindowDrag;
            _sidebar.Controls.Add(lblBrand);

            _kbPreview = new KeyboardStagePreview { Location = new Point(14, 54), Size = new Size(190, 138) };
            _kbPreview.KeyboardClicked += (s, e) =>
            {
                if (_activeMode == EffectMode.Static) OpenMainColorPicker();
                else if (_activeMode != EffectMode.Ambilight) TogglePause();
                else SelectTab(0);
            };
            _sidebar.Controls.Add(_kbPreview);

            _btnPreviewCalMode = new StudioButton { Text = "", Location = new Point(14, 198), Size = new Size(190, 24), CornerRadius = 5, Subtle = true, Font = StudioTheme.SmallFont };
            _btnPreviewCalMode.Click += (s, e) => { _previewCalibrated = !_previewCalibrated; UpdatePreviewModeBtnText(); UpdateKbStagePreview(); OnSettingChanged(); };
            _sidebar.Controls.Add(_btnPreviewCalMode);

            _navLight = MakeNav(StudioGlyph.Keyboard, 236, 0);
            _navReact = MakeNav(StudioGlyph.Wave, 278, 1);
            _navCal = MakeNav(StudioGlyph.Balance, 320, 2);
            _navPresets = MakeNav(StudioGlyph.Layers, 362, 3);
            _sidebar.Controls.AddRange(new Control[] { _navLight, _navReact, _navCal, _navPresets });

            // GitHub update banner (visible only when a newer release exists on GitHub!)
            _btnUpdateBanner = new StudioButton { Text = "", Glyph = StudioGlyph.Download, Location = new Point(14, 434), Size = new Size(190, 32), Primary = true, Visible = false, Font = StudioTheme.SmallSemiFont };
            _btnUpdateBanner.Click += (s, e) => OpenUpdateDialog();
            _sidebar.Controls.Add(_btnUpdateBanner);

            _sidebar.Controls.Add(new Panel { Location = new Point(16, 482), Size = new Size(186, 1), BackColor = StudioTheme.Hairline });

            _btnResetAll = new StudioButton { Text = "", Location = new Point(14, 568), Size = new Size(106, 32), Subtle = true, Font = StudioTheme.SmallSemiFont };
            _btnResetAll.Click += (s, e) => ResetEverything();
            _btnToTray = new StudioButton { Text = "", Location = new Point(126, 568), Size = new Size(78, 32), Subtle = true, Font = StudioTheme.SmallSemiFont };
            _btnToTray.Click += (s, e) => Hide();
            _sidebar.Controls.AddRange(new Control[] { _btnResetAll, _btnToTray });
            Controls.Add(_sidebar);

            // === Top Workspace Bar ===
            _topBar = new BufferedPanel { Location = new Point(SideW, 1), Size = new Size(WinW - SideW - 1, HeaderH - 1), BackColor = StudioTheme.Bg };
            _topBar.MouseDown += BeginWindowDrag;

            _lblPageTitle = new Label { Location = new Point(20, 9), Size = new Size(216, 28), Font = StudioTheme.PageTitleFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            _lblPageTitle.MouseDown += BeginWindowDrag;
            _lblToast = new Label { Text = "", Location = new Point(236, 12), Size = new Size(92, 22), Font = StudioTheme.SmallSemiFont, ForeColor = StudioTheme.Accent, TextAlign = ContentAlignment.MiddleRight };

            _btnLang = new StudioButton { Text = "RU", Location = new Point(332, 10), Size = new Size(34, 26), Subtle = true, Font = StudioTheme.SmallSemiFont };
            _btnLang.Click += (s, e) => { Loc.IsEn = !Loc.IsEn; ApplyLanguage(); OnSettingChanged(); };

            _suppressEvents = true;
            _tglAutoSave = new StudioToggle { Text = "", Location = new Point(372, 10), Size = new Size(106, 26), Checked = _autoSave, Font = StudioTheme.SmallSemiFont };
            _suppressEvents = false;
            _tglAutoSave.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _autoSave = _tglAutoSave.Checked;
                if (_autoSave) { SaveSettingsToDisk(); _hasUnsavedChanges = false; UpdateSaveControlsUi(); ShowToast(Loc.T("Автосохр. вкл.", "Auto-save on")); }
                else { PersistAutoSaveFlagOnly(false); ShowToast(Loc.T("Автосохр. выкл.", "Auto-save off")); }
            };

            _btnSaveNow = new StudioButton { Text = "", Glyph = StudioGlyph.Save, Location = new Point(482, 9), Size = new Size(102, 28), Subtle = true, Font = StudioTheme.SmallSemiFont };
            _btnSaveNow.Click += (s, e) => ManualSaveNow();

            var btnMin = new StudioButton { Text = "", Glyph = StudioGlyph.Minimize, Location = new Point(590, 9), Size = new Size(32, 28), Subtle = true, CornerRadius = 6 };
            btnMin.Click += (s, e) => { if (_minimizeToTray) Hide(); else WindowState = FormWindowState.Minimized; };
            var btnClose = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(624, 9), Size = new Size(32, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnClose.Click += (s, e) => Close();

            _topBar.Controls.AddRange(new Control[] { _lblPageTitle, _lblToast, _btnLang, _tglAutoSave, _btnSaveNow, btnMin, btnClose });
            Controls.Add(_topBar);

            _liveStrip = new Panel { Location = new Point(SideW, HeaderH), Size = new Size(WinW - SideW - 1, 2), BackColor = _staticColor };
            Controls.Add(_liveStrip);

            // === 4 Pages ===
            _pageLight = new BufferedPanel { Location = new Point(ContentX, ContentY), Size = new Size(ContentW, ContentH), BackColor = StudioTheme.Bg };
            _pageReact = new BufferedPanel { Location = new Point(ContentX, ContentY), Size = new Size(ContentW, ContentH), BackColor = StudioTheme.Bg };
            _pageCal = new BufferedPanel { Location = new Point(ContentX, ContentY), Size = new Size(ContentW, ContentH), BackColor = StudioTheme.Bg };
            _pagePresets = new BufferedPanel { Location = new Point(ContentX, ContentY), Size = new Size(ContentW, ContentH), BackColor = StudioTheme.Bg };

            BuildPageLight(_pageLight);
            BuildPageReact(_pageReact);
            BuildPageCal(_pageCal);
            BuildPagePresets(_pagePresets);
            Controls.AddRange(new Control[] { _pageLight, _pageReact, _pageCal, _pagePresets });
        }

        private void Sidebar_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawLine(StudioTheme.HairlinePen, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);

            RectangleF mark = new RectangleF(16f, 17f, 21f, 21f);
            using (var gp = StudioTheme.RoundRect(mark, 5f))
            using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(mark, StudioTheme.Accent, Color.FromArgb(88, 120, 245), 45f))
                g.FillPath(bg, gp);
            using (var inner = StudioTheme.RoundRect(new RectangleF(20.5f, 21.5f, 12f, 12f), 2.5f))
            using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 1.4f))
                g.DrawPath(pen, inner);

            Color dotCol = _kb.IsAvailable ? StudioTheme.StatusOk : StudioTheme.TextDim;
            using (var br = new SolidBrush(dotCol)) g.FillEllipse(br, 18, 504, 6, 6);
            string hwTxt = _kb.IsAvailable ? Loc.T("Контроллер Clevo готов", "Clevo RGB ready") : Loc.T("Контроллер не найден", "Controller not found");
            TextRenderer.DrawText(g, hwTxt, StudioTheme.SmallFont, new Rectangle(30, 498, 172, 18), _kb.IsAvailable ? StudioTheme.TextMuted : StudioTheme.TextDim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, "v" + AppInfo.CurrentVersion + " · GitHub", StudioTheme.SmallFont, new Rectangle(18, 522, 184, 18), StudioTheme.TextDim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private StudioNavItem MakeNav(StudioGlyph glyph, int y, int tabIdx)
        {
            var nav = new StudioNavItem { Glyph = glyph, Location = new Point(14, y), Size = new Size(190, 38) };
            nav.Click += (s, e) => SelectTab(tabIdx);
            return nav;
        }

        private void SelectTab(int idx)
        {
            _activeTab = idx;
            _pageLight.Visible = (idx == 0); _pageReact.Visible = (idx == 1); _pageCal.Visible = (idx == 2); _pagePresets.Visible = (idx == 3);
            _navLight.Active = (idx == 0); _navReact.Active = (idx == 1); _navCal.Active = (idx == 2); _navPresets.Active = (idx == 3);
            UpdatePageTitle();
            if (idx == 0) ReflowLightPage();
            else if (idx == 2) UpdateCalibrationPreview();
            else if (idx == 3) RefreshPresetRowsUi();
            UpdateNavIndicators();
        }

        private void UpdatePageTitle()
        {
            if (_lblPageTitle == null) return;
            string[] titles = {
                Loc.T("Подсветка клавиатуры", "Keyboard lighting"),
                Loc.T("Реакция и звук", "Reaction & Audio"),
                Loc.T("Калибровка и настройки", "Calibration & Settings"),
                Loc.T("Пресеты настроек", "Lighting presets")
            };
            _lblPageTitle.Text = titles[Math.Max(0, Math.Min(titles.Length - 1, _activeTab))];
        }

        private void UpdateNavIndicators()
        {
            if (_navReact != null) _navReact.IndicatorActive = AnyReactiveOverlay();
            if (_navCal != null) { _navCal.IndicatorActive = _whiteTestActive; _navCal.IndicatorColor = Color.White; }
        }

        private void UpdatePreviewModeBtnText()
        {
            if (_btnPreviewCalMode == null) return;
            _btnPreviewCalMode.Text = _previewCalibrated ? Loc.T("Превью: с калибр.", "Preview: calibrated") : Loc.T("Превью: без калибр.", "Preview: raw color");
            _btnPreviewCalMode.Invalidate();
        }

        private Label MakeRowLabel(Control parent, int y, string text, int h = 22)
        {
            var lbl = new Label { Text = text, Location = new Point(InnerX, y), Size = new Size(LabelW, h), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private Label MakeRowValue(Control parent, int y, string text)
        {
            var lbl = new Label { Text = text, Location = new Point(ValX, y), Size = new Size(ValW, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallSemiFont, TextAlign = ContentAlignment.MiddleRight };
            parent.Controls.Add(lbl);
            return lbl;
        }

        // === PAGE 0: LIGHTING ===
        private void BuildPageLight(Panel p)
        {
            _suppressEvents = true;

            _cardMode = new StudioCard { Location = new Point(0, 0), Size = new Size(ContentW, 176) };
            _lblModeHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(260, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _cardMode.Controls.Add(_lblModeHeading);

            _btnPickMainColor = new StudioButton { Text = ColorUtils.ToHex(_staticColor), Location = new Point(ContentW - InnerX - 132, 12), Size = new Size(132, 28), CustomFill = _staticColor, CornerRadius = 6 };
            _btnPickMainColor.Click += (s, e) => OpenMainColorPicker();
            _cardMode.Controls.Add(_btnPickMainColor);

            _segMode = new StudioSegmented { Location = new Point(InnerX, 48), Size = new Size(InnerW, 34), SelectedIndex = (int)_activeMode };
            _segMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                ClearWhiteTestState(); _activePresetIdx = -1; RefreshPresetRowsUi();
                SetMode((EffectMode)_segMode.SelectedIndex, applyImmediately: true);
                OnSettingChanged(); ReflowLightPage();
            };
            _cardMode.Controls.Add(_segMode);

            _lblQuickColorsTitle = MakeRowLabel(_cardMode, 96, "", 28);
            _pnlQuickSwatches = new BufferedPanel { Location = new Point(CtrlX, 96), Size = new Size(348, 28), BackColor = StudioTheme.Surface };
            for (int i = 0; i < QuickStaticSwatches.Length; i++)
            {
                Color sw = QuickStaticSwatches[i];
                var b = new StudioButton { Text = "", Location = new Point(i * 44, 2), Size = new Size(38, 24), CustomFill = sw, CornerRadius = 5 };
                b.Click += (s, e) => ApplyStaticColorQuick(sw);
                _pnlQuickSwatches.Controls.Add(b);
            }
            _btnOpenPalette = new StudioButton { Glyph = StudioGlyph.Dropper, Location = new Point(ContentW - InnerX - 102, 96), Size = new Size(102, 28), Font = StudioTheme.SmallSemiFont, CornerRadius = 6 };
            _btnOpenPalette.Click += (s, e) => OpenMainColorPicker();
            _cardMode.Controls.AddRange(new Control[] { _pnlQuickSwatches, _btnOpenPalette });

            _rainbowBar = new GradientPreviewBar { Location = new Point(InnerX, 94), Size = new Size(InnerW, 10) };
            _rainbowBar.SetColors(new[] { Color.FromArgb(255, 64, 64), Color.FromArgb(255, 210, 56), Color.FromArgb(64, 232, 128), Color.FromArgb(56, 186, 255), Color.FromArgb(172, 86, 255), Color.FromArgb(255, 64, 130) });
            _cardMode.Controls.Add(_rainbowBar);

            _gradBar = new GradientPreviewBar { Location = new Point(InnerX, 92), Size = new Size(InnerW, 10) };
            _lblPaletteTitle = MakeRowLabel(_cardMode, 112, "", 28);
            _btnAddColor = new StudioButton { Location = new Point(CtrlX, 112), Size = new Size(68, 28), CornerRadius = 6, Font = StudioTheme.SmallSemiFont };
            _btnAddColor.Click += (s, e) => AddPaletteColor();
            _flpColors = new FlowLayoutPanel { Location = new Point(CtrlX + 74, 110), Size = new Size(ContentW - InnerX - (CtrlX + 74), 32), BackColor = Color.Transparent, WrapContents = false, AutoScroll = true };
            _flpColors.HandleCreated += (s, e) => DwmNative.ApplyDarkScrollbars(_flpColors.Handle);
            _cardMode.Controls.AddRange(new Control[] { _gradBar, _btnAddColor, _flpColors });

            _lblAmbiModeTitle = MakeRowLabel(_cardMode, 94, "", 28);
            _segAmbiMode = new StudioSegmented { Location = new Point(CtrlX, 93), Size = new Size(ContentW - InnerX - CtrlX, 30), SelectedIndex = _ambiColorMode };
            _segAmbiMode.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) { _ambiColorMode = _segAmbiMode.SelectedIndex; OnSettingChanged(); } };

            _lblAmbiZoneTitle = MakeRowLabel(_cardMode, 132, "", 28);
            _segAmbiZone = new StudioSegmented { Location = new Point(CtrlX, 131), Size = new Size(286, 30), SelectedIndex = _ambiZone };
            _segAmbiZone.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) { _ambiZone = _segAmbiZone.SelectedIndex; OnSettingChanged(); UpdateAmbiRegionUi(); UpdateKbStagePreview(); } };

            _btnSelectRegion = new StudioButton { Location = new Point(CtrlX + 294, 132), Size = new Size(88, 28), CornerRadius = 6, Font = StudioTheme.SmallSemiFont };
            _btnSelectRegion.Click += (s, e) => OpenRegionSelector();
            _lblAmbiRectInfo = new Label { Location = new Point(CtrlX + 388, 132), Size = new Size(ContentW - InnerX - (CtrlX + 388), 28), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _cardMode.Controls.AddRange(new Control[] { _segAmbiMode, _segAmbiZone, _btnSelectRegion, _lblAmbiRectInfo });
            p.Controls.Add(_cardMode);

            // Card 2: Brightness & Motion
            _cardTune = new StudioCard { Location = new Point(0, 188), Size = new Size(ContentW, 196) };
            _lblTuneHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(260, 22), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, UseMnemonic = false };
            _cardTune.Controls.Add(_lblTuneHeading);

            int brInit = _kb.IsAvailable ? _kb.InitialBrightnessLevel : 4;
            _lblBrightTitle = MakeRowLabel(_cardTune, 46, "");
            _sldBrightness = new StudioSlider { Location = new Point(CtrlX, 45), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 4, Value = brInit, ShowTicks = true };
            _lblBrightnessVal = MakeRowValue(_cardTune, 46, (brInit * 25) + "%");
            _sldBrightness.ValueChanged += (s, e) => { _lblBrightnessVal.Text = (_sldBrightness.Value * 25) + "%"; if (!_suppressEvents) _kb.SetBrightnessLevel(_sldBrightness.Value); };

            _lblMaxBrightTitle = MakeRowLabel(_cardTune, 76, "");
            _sldMaxBright = new StudioSlider { Location = new Point(CtrlX, 75), Size = new Size(FullSliderW, 24), Minimum = 10, Maximum = 100, Value = _maxBrightPct };
            _lblMaxBrightVal = MakeRowValue(_cardTune, 76, _maxBrightPct + "%");
            _sldMaxBright.ValueChanged += (s, e) =>
            {
                _maxBrightPct = _sldMaxBright.Value; _lblMaxBrightVal.Text = _maxBrightPct + "%";
                if (!_suppressEvents) { if (_activeMode == EffectMode.Static && !AnyReactiveOverlay()) ApplyFinalColor(_staticColor); OnSettingChanged(); }
            };

            _divTuneMotion = new Panel { Location = new Point(InnerX, 108), Size = new Size(InnerW, 1), BackColor = StudioTheme.Hairline };

            _lblMinBrightTitle = MakeRowLabel(_cardTune, 120, "");
            _sldMinBright = new StudioSlider { Location = new Point(CtrlX, 119), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _minBrightPct };
            _lblMinBrightVal = MakeRowValue(_cardTune, 120, _minBrightPct + "%");
            _sldMinBright.ValueChanged += (s, e) => { _minBrightPct = _sldMinBright.Value; _lblMinBrightVal.Text = _minBrightPct + "%"; if (!_suppressEvents) OnSettingChanged(); };

            _lblSpeedTitle = MakeRowLabel(_cardTune, 150, "");
            _sldSpeed = new StudioSlider { Location = new Point(CtrlX, 149), Size = new Size(FullSliderW - 170, 24), Minimum = 1, Maximum = 100, Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct))) };
            _lblSpeedVal = new Label { Text = FormatSpeed(_fineSpeedPct), Location = new Point(CtrlX + FullSliderW - 166, 150), Size = new Size(46, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallSemiFont, TextAlign = ContentAlignment.MiddleRight };
            _btnSpeedMinus = new StudioButton { Text = "−0.5", Location = new Point(ValX - 114, 148), Size = new Size(44, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _btnPauseResume = new StudioButton { Location = new Point(ValX - 64, 148), Size = new Size(64, 24), CornerRadius = 5, Font = StudioTheme.SmallSemiFont };
            _btnSpeedPlus = new StudioButton { Text = "+0.5", Location = new Point(ValX + 6, 148), Size = new Size(48, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _sldSpeed.ValueChanged += (s, e) => { if (!_suppressEvents) { _fineSpeedPct = _sldSpeed.Value; _lblSpeedVal.Text = FormatSpeed(_fineSpeedPct); OnSettingChanged(); } };
            _btnSpeedMinus.Click += (s, e) => NudgeFineSpeed(-0.5);
            _btnSpeedPlus.Click += (s, e) => NudgeFineSpeed(0.5);
            _btnPauseResume.Click += (s, e) => TogglePause();

            _lblSmoothTitle = MakeRowLabel(_cardTune, 180, "");
            _sldSmooth = new StudioSlider { Location = new Point(CtrlX, 179), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _smoothPct };
            _lblSmoothVal = MakeRowValue(_cardTune, 180, _smoothPct + "%");
            _sldSmooth.ValueChanged += (s, e) =>
            {
                _smoothPct = _sldSmooth.Value; _lblSmoothVal.Text = _smoothPct + "%";
                if (!_suppressEvents) { if (_effectTimer.Enabled && _activeMode != EffectMode.Ambilight && !AnyReactiveOverlay()) _effectTimer.Interval = GetAnimIntervalMs(); OnSettingChanged(); }
            };

            _cardTune.Controls.AddRange(new Control[] { _sldBrightness, _sldMaxBright, _divTuneMotion, _sldMinBright, _sldSpeed, _lblSpeedVal, _btnSpeedMinus, _btnPauseResume, _btnSpeedPlus, _sldSmooth });
            p.Controls.Add(_cardTune);

            // Card 3: Quick Layers Strip
            _cardQuickLayers = new StudioCard { Location = new Point(0, 396), Size = new Size(ContentW, 92) };
            _lblQuickLayersHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(280, 22), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _btnJumpReact = new StudioButton { Location = new Point(ContentW - InnerX - 118, 11), Size = new Size(118, 26), Subtle = true, Font = StudioTheme.SmallSemiFont };
            _btnJumpReact.Click += (s, e) => SelectTab(1);

            _tglQuickPressKb = new StudioToggle { Location = new Point(InnerX, 50), Size = new Size(134, 26), Checked = _pressKb };
            _tglQuickPressMouse = new StudioToggle { Location = new Point(164, 50), Size = new Size(146, 26), Checked = _pressMouse };
            _tglQuickAudio = new StudioToggle { Location = new Point(322, 50), Size = new Size(164, 26), Checked = _overlayAudio };
            _tglQuickPressKb.CheckedChanged += (s, e) => { if (!_suppressEvents) SetPressFlags(_tglQuickPressKb.Checked, _pressMouse); };
            _tglQuickPressMouse.CheckedChanged += (s, e) => { if (!_suppressEvents) SetPressFlags(_pressKb, _tglQuickPressMouse.Checked); };
            _tglQuickAudio.CheckedChanged += (s, e) => { if (!_suppressEvents) SetAudioEnabled(_tglQuickAudio.Checked); };

            _cardQuickLayers.Controls.AddRange(new Control[] { _lblQuickLayersHeading, _btnJumpReact, _tglQuickPressKb, _tglQuickPressMouse, _tglQuickAudio });
            p.Controls.Add(_cardQuickLayers);

            _suppressEvents = false;
        }

        // === PAGE 1: REACTION & AUDIO ===
        private void BuildPageReact(Panel p)
        {
            _suppressEvents = true;

            var cardPress = new StudioCard { Location = new Point(0, 0), Size = new Size(ContentW, 214) };
            _lblPressHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(230, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, UseMnemonic = false };
            cardPress.Controls.Add(_lblPressHeading);

            _tglPressKb = new StudioToggle { Location = new Point(ContentW - InnerX - 236, 13), Size = new Size(114, 26), Checked = _pressKb };
            _tglPressMouse = new StudioToggle { Location = new Point(ContentW - InnerX - 110, 13), Size = new Size(110, 26), Checked = _pressMouse };
            _tglPressKb.CheckedChanged += (s, e) => { if (!_suppressEvents) SetPressFlags(_tglPressKb.Checked, _pressMouse); };
            _tglPressMouse.CheckedChanged += (s, e) => { if (!_suppressEvents) SetPressFlags(_pressKb, _tglPressMouse.Checked); };

            _lblAttackTitle = MakeRowLabel(cardPress, 48, "");
            _sldAttack = new StudioSlider { Location = new Point(CtrlX, 47), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _pressAttackPct };
            _lblAttackVal = MakeRowValue(cardPress, 48, FormatAttackLabel(_pressAttackPct));
            _sldAttack.ValueChanged += (s, e) => { _pressAttackPct = _sldAttack.Value; _lblAttackVal.Text = FormatAttackLabel(_pressAttackPct); if (!_suppressEvents) OnSettingChanged(); };

            _lblDecayTitle = MakeRowLabel(cardPress, 78, "");
            _sldDecay = new StudioSlider { Location = new Point(CtrlX, 77), Size = new Size(FullSliderW, 24), Minimum = 5, Maximum = 100, Value = _pressDecayPct };
            _lblDecayVal = MakeRowValue(cardPress, 78, FormatDecayLabel(_pressDecayPct));
            _sldDecay.ValueChanged += (s, e) => { _pressDecayPct = _sldDecay.Value; _lblDecayVal.Text = FormatDecayLabel(_pressDecayPct); if (!_suppressEvents) OnSettingChanged(); };

            _lblPressMinTitle = MakeRowLabel(cardPress, 108, "");
            _sldPressMinBright = new StudioSlider { Location = new Point(CtrlX, 107), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _pressMinBrightPct };
            _lblPressMinVal = MakeRowValue(cardPress, 108, _pressMinBrightPct + "%");
            _sldPressMinBright.ValueChanged += (s, e) => { _pressMinBrightPct = _sldPressMinBright.Value; _lblPressMinVal.Text = _pressMinBrightPct + "%"; if (!_suppressEvents) OnSettingChanged(); };

            _tglPressHold = new StudioToggle { Location = new Point(CtrlX, 137), Size = new Size(288, 24), Checked = _pressHold };
            _tglPressHold.CheckedChanged += (s, e) => { _pressHold = _tglPressHold.Checked; if (!_suppressEvents) OnSettingChanged(); };
            _pressMeter = new LevelMeterBar { Location = new Point(ContentW - InnerX - 154, 145), Size = new Size(154, 8) };

            _lblPressColorTitle = MakeRowLabel(cardPress, 171, "", 28);
            _segPressColorMode = new StudioSegmented { Location = new Point(CtrlX, 169), Size = new Size(ContentW - InnerX - CtrlX - 122, 30), SelectedIndex = _pressColorMode };
            _segPressColorMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _pressColorMode = _segPressColorMode.SelectedIndex; _pressColorIndex = 0;
                if (_pressColorMode == 2) _nextRandomColor = PickNextRandomColor();
                if (_pressColorMode == 3 && !_pressKb) SetPressFlags(true, _pressMouse);
                UpdatePressColorUi(); OnSettingChanged();
            };

            _pnlNextPressColor = new Panel { Location = new Point(ContentW - InnerX - 114, 173), Size = new Size(22, 22), BackColor = StudioTheme.Accent };
            _pnlNextPressColor.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlNextPressColor.Width - 1, _pnlNextPressColor.Height - 1);
            _btnStepPressColor = new StudioButton { Location = new Point(ContentW - InnerX - 84, 170), Size = new Size(84, 28), Font = StudioTheme.SmallSemiFont, CornerRadius = 6 };
            _btnStepPressColor.Click += (s, e) => AdvancePressColor(triggerFlash: true);

            _btnEditKeyColors = new StudioButton { Location = new Point(ContentW - InnerX - 114, 170), Size = new Size(114, 28), Primary = true, Font = StudioTheme.SmallSemiFont, CornerRadius = 6 };
            _btnEditKeyColors.Click += (s, e) => OpenKeyColorMapEditor();

            cardPress.Controls.AddRange(new Control[] { _tglPressKb, _tglPressMouse, _sldAttack, _sldDecay, _sldPressMinBright, _tglPressHold, _pressMeter, _segPressColorMode, _pnlNextPressColor, _btnStepPressColor, _btnEditKeyColors });
            p.Controls.Add(cardPress);

            // Card 2: Audio Equalizer
            var cardAudio = new StudioCard { Location = new Point(0, 226), Size = new Size(ContentW, 318) };
            _lblAudioHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(210, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _lblAudioStatus = new Label { Location = new Point(ContentW - InnerX - 284, 16), Size = new Size(190, 20), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _tglAudio = new StudioToggle { Location = new Point(ContentW - InnerX - 84, 13), Size = new Size(84, 26), Checked = _overlayAudio };
            _tglAudio.CheckedChanged += (s, e) => { if (!_suppressEvents) SetAudioEnabled(_tglAudio.Checked); };

            _segEqPreset = new StudioSegmented { Location = new Point(InnerX, 45), Size = new Size(276, 28), SelectedIndex = 0 };
            _segEqPreset.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                switch (_segEqPreset.SelectedIndex)
                {
                    case 0: _eqControl.SetWeights(new[] { 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f }, true); break;
                    case 1: _eqControl.SetWeights(new[] { 1.85f, 1.75f, 1.25f, 0.7f, 0.35f, 0.25f, 0.2f, 0.15f }, true); break;
                    case 2: _eqControl.SetWeights(new[] { 0.35f, 0.6f, 1.35f, 1.75f, 1.65f, 1.15f, 0.55f, 0.3f }, true); break;
                    case 3: _eqControl.SetWeights(new[] { 0.15f, 0.2f, 0.35f, 0.65f, 1.15f, 1.6f, 1.85f, 1.95f }, true); break;
                }
            };
            _lblEqHint = new Label { Location = new Point(304, 48), Size = new Size(ContentW - InnerX - 304, 22), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };

            _lblAudioGainTitle = MakeRowLabel(cardAudio, 80, "");
            _sldAudioGain = new StudioSlider { Location = new Point(CtrlX, 79), Size = new Size(FullSliderW, 24), Minimum = 100, Maximum = 400, Value = _audioGainPct };
            _lblAudioGainVal = MakeRowValue(cardAudio, 80, _audioGainPct + "%");
            _sldAudioGain.ValueChanged += (s, e) => { _audioGainPct = _sldAudioGain.Value; _lblAudioGainVal.Text = _audioGainPct + "%"; if (!_suppressEvents) OnSettingChanged(); };

            _lblAudioMinTitle = MakeRowLabel(cardAudio, 108, "");
            _sldAudioMinBright = new StudioSlider { Location = new Point(CtrlX, 107), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _audioMinBrightPct };
            _lblAudioMinVal = MakeRowValue(cardAudio, 108, _audioMinBrightPct + "%");
            _sldAudioMinBright.ValueChanged += (s, e) => { _audioMinBrightPct = _sldAudioMinBright.Value; _lblAudioMinVal.Text = _audioMinBrightPct + "%"; if (!_suppressEvents) OnSettingChanged(); };

            _eqControl = new EqualizerCurveControl { Location = new Point(InnerX, 138), Size = new Size(InnerW, 166) };
            _eqControl.SetWeights(_eqWeightsLoaded, false);
            _eqControl.CurveChanged += (s, e) => OnSettingChanged();

            cardAudio.Controls.AddRange(new Control[] { _lblAudioHeading, _lblAudioStatus, _tglAudio, _segEqPreset, _lblEqHint, _sldAudioGain, _sldAudioMinBright, _eqControl });
            p.Controls.Add(cardAudio);

            _suppressEvents = false;
        }

        // === PAGE 2: CALIBRATION, BEHAVIOR & GITHUB UPDATES ===
        private void BuildPageCal(Panel p)
        {
            _suppressEvents = true;

            var cardRgb = new StudioCard { Location = new Point(0, 0), Size = new Size(ContentW, 336) };
            _lblCalHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(280, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _lblCalBaseInfo = new Label { Location = new Point(304, 16), Size = new Size(ContentW - InnerX - 304, 20), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallSemiFont, TextAlign = ContentAlignment.MiddleRight };
            _lblCalSub = new Label { Location = new Point(InnerX, 40), Size = new Size(InnerW, 20), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont };
            cardRgb.Controls.AddRange(new Control[] { _lblCalHeading, _lblCalBaseInfo, _lblCalSub });

            int colGap = 20, colW = (InnerW - colGap) / 2;
            _lblCalSrcTitle = new Label { Location = new Point(InnerX, 70), Size = new Size(colW, 18), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont };
            _lblCalOutTitle = new Label { Location = new Point(InnerX + colW + colGap, 70), Size = new Size(colW, 18), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont };
            _pnlCalSrc = new Panel { Location = new Point(InnerX, 92), Size = new Size(colW, 44), BackColor = _staticColor };
            _pnlCalSrc.Paint += (s, e) => PaintSwatchBox(e.Graphics, _pnlCalSrc);
            _pnlCalOut = new Panel { Location = new Point(InnerX + colW + colGap, 92), Size = new Size(colW, 44), BackColor = _kb.ApplyCalibration(_staticColor) };
            _pnlCalOut.Paint += (s, e) => PaintSwatchBox(e.Graphics, _pnlCalOut);
            cardRgb.Controls.AddRange(new Control[] { _lblCalSrcTitle, _lblCalOutTitle, _pnlCalSrc, _pnlCalOut });

            int sy = 152;
            _sldKbCalR = MakeKbCalSlider(cardRgb, ref sy, "R", _kb.CalR, Color.FromArgb(245, 118, 122), out _lblKbCalR);
            _sldKbCalG = MakeKbCalSlider(cardRgb, ref sy, "G", _kb.CalG, Color.FromArgb(120, 224, 148), out _lblKbCalG);
            _sldKbCalB = MakeKbCalSlider(cardRgb, ref sy, "B", _kb.CalB, Color.FromArgb(112, 182, 250), out _lblKbCalB);

            cardRgb.Controls.Add(new Panel { Location = new Point(InnerX, 262), Size = new Size(InnerW, 1), BackColor = StudioTheme.Hairline });

            _btnTestWhite = new StudioButton { Location = new Point(InnerX, 280), Size = new Size(310, 36), Primary = true, Enabled = _kb.IsAvailable };
            _btnTestWhite.Click += (s, e) => ToggleWhiteComparison();
            _btnResetCal = new StudioButton { Location = new Point(InnerX + 322, 280), Size = new Size(InnerW - 322, 36), Enabled = _kb.IsAvailable };
            _btnResetCal.Click += (s, e) =>
            {
                _suppressEvents = true;
                _sldKbCalR.Value = 100; _sldKbCalG.Value = 100; _sldKbCalB.Value = 100;
                _kb.CalR = 100; _kb.CalG = 100; _kb.CalB = 100;
                _lblKbCalR.Text = "100%"; _lblKbCalG.Text = "100%"; _lblKbCalB.Text = "100%";
                _suppressEvents = false;
                UpdateCalibrationPreview(); OnSettingChanged(); ApplyKbCalibrationNow(); ShowToast("100%");
            };
            cardRgb.Controls.AddRange(new Control[] { _btnTestWhite, _btnResetCal });
            p.Controls.Add(cardRgb);

            // Card 2: App Behavior & GitHub Updates
            var cardBeh = new StudioCard { Location = new Point(0, 348), Size = new Size(ContentW, 196) };
            _lblBehHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(360, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, UseMnemonic = false };
            cardBeh.Controls.Add(_lblBehHeading);

            _tglRestoreOnExit = new StudioToggle { Location = new Point(InnerX, 46), Size = new Size(440, 26), Checked = _restoreOnExit };
            _tglRestoreOnExit.CheckedChanged += (s, e) => { if (!_suppressEvents) { _restoreOnExit = _tglRestoreOnExit.Checked; OnSettingChanged(); } };

            _tglMinToTray = new StudioToggle { Location = new Point(InnerX, 76), Size = new Size(440, 26), Checked = _minimizeToTray };
            _tglMinToTray.CheckedChanged += (s, e) => { if (!_suppressEvents) { _minimizeToTray = _tglMinToTray.Checked; OnSettingChanged(); } };

            _tglAutoUpdateCheck = new StudioToggle { Location = new Point(InnerX, 106), Size = new Size(440, 26), Checked = _checkUpdatesOnStartup };
            _tglAutoUpdateCheck.CheckedChanged += (s, e) => { if (!_suppressEvents) { _checkUpdatesOnStartup = _tglAutoUpdateCheck.Checked; OnSettingChanged(); } };

            _btnCheckUpdates = new StudioButton { Glyph = StudioGlyph.Download, Location = new Point(InnerX, 148), Size = new Size(192, 32), Font = StudioTheme.SmallSemiFont };
            _btnCheckUpdates.Click += (s, e) => { if (_latestUpdate != null && _latestUpdate.UpdateAvailable) OpenUpdateDialog(); else CheckForUpdatesAsync(userInitiated: true); };

            _lblUpdateStatus = new Label { Text = "v" + AppInfo.CurrentVersion, Location = new Point(220, 152), Size = new Size(236, 24), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };

            _btnOpenSettingsDir = new StudioButton { Glyph = StudioGlyph.Folder, Location = new Point(ContentW - InnerX - 144, 148), Size = new Size(144, 32), Font = StudioTheme.SmallSemiFont };
            _btnOpenSettingsDir.Click += (s, e) => OpenSettingsFolder();

            cardBeh.Controls.AddRange(new Control[] { _tglRestoreOnExit, _tglMinToTray, _tglAutoUpdateCheck, _btnCheckUpdates, _lblUpdateStatus, _btnOpenSettingsDir });
            p.Controls.Add(cardBeh);

            _suppressEvents = false;
        }

        // === PAGE 3: PRESETS ===
        private void BuildPagePresets(Panel p)
        {
            var cardList = new StudioCard { Location = new Point(0, 0), Size = new Size(ContentW, 422) };
            _lblPresetsHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(340, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _lblPresetsSub = new Label { Location = new Point(InnerX, 39), Size = new Size(InnerW, 20), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont };
            cardList.Controls.AddRange(new Control[] { _lblPresetsHeading, _lblPresetsSub });

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int ry = 70 + i * 84;
                var row = new BufferedPanel { Location = new Point(InnerX, ry), Size = new Size(InnerW, 72), BackColor = StudioTheme.RecessedBg };
                row.Paint += (s, e) => { using (var gp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, row.Width - 1f, row.Height - 1f), 8f)) e.Graphics.DrawPath(StudioTheme.HairlinePen, gp); };

                var bar = new Panel { Location = new Point(10, 13), Size = new Size(6, 46), BackColor = _presets[i].StaticColor };
                var lblName = new Label { Location = new Point(26, 11), Size = new Size(262, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
                var lblSub = new Label { Location = new Point(26, 37), Size = new Size(262, 22), Font = StudioTheme.SmallFont, ForeColor = StudioTheme.TextMuted, TextAlign = ContentAlignment.MiddleLeft };

                var btnLoad = new StudioButton { Location = new Point(296, 20), Size = new Size(92, 32), Font = StudioTheme.SmallSemiFont };
                btnLoad.Click += (s, e) => ApplyPresetObject(_presets[idx], idx, Loc.T("Загружен: ", "Loaded: ") + _presets[idx].Name);

                var btnSaveHere = new StudioButton { Location = new Point(396, 20), Size = new Size(124, 32), Font = StudioTheme.SmallSemiFont };
                btnSaveHere.Click += (s, e) =>
                {
                    _presets[idx] = CaptureCurrentPreset(_presets[idx].Name);
                    _activePresetIdx = idx; RefreshPresetRowsUi(); OnSettingChanged();
                    ShowToast(Loc.T("Записано", "Saved slot"));
                };

                var btnRen = new StudioButton { Location = new Point(528, 20), Size = new Size(52, 32), Subtle = true, Font = StudioTheme.SmallFont };
                btnRen.Click += (s, e) =>
                {
                    using (var dlg = new RenameDialog(Loc.T("Переименовать пресет", "Rename preset"), _presets[idx].Name))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK) { _presets[idx].Name = dlg.ResultText; RefreshPresetRowsUi(); OnSettingChanged(); }
                    }
                };

                _presetColorBar[i] = bar; _presetNameLbl[i] = lblName; _presetSubLbl[i] = lblSub;
                _presetLoadBtn[i] = btnLoad; _presetSaveBtn[i] = btnSaveHere; _presetRenBtn[i] = btnRen;
                row.Controls.AddRange(new Control[] { bar, lblName, lblSub, btnLoad, btnSaveHere, btnRen });
                cardList.Controls.Add(row);
            }
            p.Controls.Add(cardList);

            var cardFile = new StudioCard { Location = new Point(0, 434), Size = new Size(ContentW, 110) };
            _lblFilePresetsHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(380, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, UseMnemonic = false };
            _lblFilePresetsSub = new Label { Location = new Point(InnerX, 38), Size = new Size(InnerW, 18), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont };

            _btnExportPreset = new StudioButton { Glyph = StudioGlyph.Save, Location = new Point(InnerX, 64), Size = new Size(288, 34), Primary = true };
            _btnExportPreset.Click += (s, e) => ExportPresetToFile();
            _btnImportPreset = new StudioButton { Glyph = StudioGlyph.Folder, Location = new Point(InnerX + 300, 64), Size = new Size(290, 34) };
            _btnImportPreset.Click += (s, e) => ImportPresetFromFile();
            cardFile.Controls.AddRange(new Control[] { _lblFilePresetsHeading, _lblFilePresetsSub, _btnExportPreset, _btnImportPreset });
            p.Controls.Add(cardFile);
        }

        private void ApplyLanguage()
        {
            _suppressEvents = true;
            _btnLang.Text = Loc.IsEn ? "RU" : "EN";
            _tglAutoSave.Text = Loc.T("Автосохр.", "Auto-save");
            UpdateSaveControlsUi();
            UpdatePreviewModeBtnText();

            _navLight.Text = Loc.T("Подсветка", "Lighting");
            _navReact.Text = Loc.T("Реакция и звук", "Reaction & Audio");
            _navCal.Text = Loc.T("Калибровка", "Calibration");
            _navPresets.Text = Loc.T("Пресеты", "Presets");
            _btnResetAll.Text = Loc.T("Сбросить", "Reset");
            _btnToTray.Text = Loc.T("В трей", "Tray");
            if (_latestUpdate != null && _latestUpdate.UpdateAvailable)
                _btnUpdateBanner.Text = Loc.T("Обновить до ", "Update ") + _latestUpdate.LatestTag;

            // Page 0
            _lblModeHeading.Text = Loc.T("Режим подсветки", "Lighting mode");
            _segMode.Items = new[] { Loc.T("Один цвет", "Static"), Loc.T("Радуга", "Rainbow"), Loc.T("Переливание", "Gradient"), Loc.T("Дыхание", "Breathing"), Loc.T("Экран", "Screen") };
            _lblQuickColorsTitle.Text = Loc.T("Быстрый цвет", "Quick colors");
            _btnOpenPalette.Text = Loc.T("Палитра", "Palette");
            _lblPaletteTitle.Text = Loc.T("Палитра", "Palette");
            _btnAddColor.Text = Loc.T("+ Цвет", "+ Color");
            _lblAmbiModeTitle.Text = Loc.T("Метод цвета", "Color sampling");
            _segAmbiMode.Items = new[] { Loc.T("Преобладающий", "Dominant"), Loc.T("Общий", "Average") };
            _lblAmbiZoneTitle.Text = Loc.T("Область экрана", "Screen region");
            _segAmbiZone.Items = new[] { Loc.T("Весь экран", "Full screen"), Loc.T("Низ экрана", "Bottom"), Loc.T("Область", "Region") };
            _btnSelectRegion.Text = Loc.T("Выбрать", "Select");

            _lblTuneHeading.Text = Loc.T("Яркость и движение", "Brightness & Motion");
            _lblBrightTitle.Text = Loc.T("Уровень", "Level");
            _lblMaxBrightTitle.Text = Loc.T("Макс. яркость", "Max brightness");
            _lblMinBrightTitle.Text = Loc.T("Мин. яркость", "Min brightness");
            _lblSpeedTitle.Text = Loc.T("Скорость", "Speed");
            _lblSmoothTitle.Text = Loc.T("Плавность", "Smoothness");

            _lblQuickLayersHeading.Text = Loc.T("Слои поверх подсветки", "Reactive overlays");
            _btnJumpReact.Text = Loc.T("Настроить →", "Configure →");
            _tglQuickPressKb.Text = Loc.T("Клавиши", "Keyboard");
            _tglQuickPressMouse.Text = Loc.T("Клики мыши", "Mouse clicks");
            _tglQuickAudio.Text = Loc.T("Звук (EQ)", "Audio (EQ)");

            // Page 1
            _lblPressHeading.Text = Loc.T("Реакция на нажатия", "Key & click reaction");
            _tglPressKb.Text = Loc.T("Клавиши", "Keyboard");
            _tglPressMouse.Text = Loc.T("Мышь", "Mouse");
            _lblAttackTitle.Text = Loc.T("Появление", "Attack");
            _lblDecayTitle.Text = Loc.T("Угасание", "Decay");
            _lblPressMinTitle.Text = Loc.T("Мин. яркость", "Min brightness");
            _tglPressHold.Text = Loc.T("Не угасать, пока клавиша зажата", "Stay lit while key is held");
            _lblPressColorTitle.Text = Loc.T("Цвет вспышки", "Flash color");
            _segPressColorMode.Items = new[] { Loc.T("Режим", "Mode"), Loc.T("Свои", "Custom"), Loc.T("Случайно", "Random"), Loc.T("Клавиши", "Per-key") };
            _lblAttackVal.Text = FormatAttackLabel(_pressAttackPct);
            _lblDecayVal.Text = FormatDecayLabel(_pressDecayPct);

            _lblAudioHeading.Text = Loc.T("Звук и эквалайзер", "Audio equalizer");
            _tglAudio.Text = Loc.T("Вкл.", "On");
            _segEqPreset.Items = new[] { Loc.T("Ровный", "Flat"), Loc.T("Басы", "Bass"), Loc.T("Вокал", "Vocal"), Loc.T("Верха", "Treble") };
            _lblEqHint.Text = Loc.T("ПКМ или 2× клик — сброс в 1×", "Right / double click resets to 1×");
            _lblAudioGainTitle.Text = Loc.T("Чувствительность", "Sensitivity");
            _lblAudioMinTitle.Text = Loc.T("Мин. яркость", "Min brightness");

            // Page 2
            _lblCalHeading.Text = Loc.T("Калибровка оттенка RGB", "Keyboard RGB calibration");
            _lblCalSub.Text = Loc.T("Скорректируйте баланс каналов R/G/B, если светодиоды клавиатуры отдают в оттенок.", "Adjust R/G/B balance if your keyboard LEDs have a color tint.");
            _lblCalSrcTitle.Text = Loc.T("Исходный цвет", "Source color");
            _lblCalOutTitle.Text = Loc.T("На клавиатуру (после калибр.)", "Keyboard output (calibrated)");
            _btnTestWhite.Text = _whiteTestActive ? Loc.T("Выключить белый (вернуть цвет)", "Stop white test (restore)") : Loc.T("Включить белый для проверки", "Test pure white");
            _btnResetCal.Text = Loc.T("Сбросить в 100%", "Reset to 100%");

            _lblBehHeading.Text = Loc.T("Поведение программы и обновления", "Behavior & GitHub updates");
            _tglRestoreOnExit.Text = Loc.T("Вернуть исходную подсветку при выходе", "Restore original backlight on exit");
            _tglMinToTray.Text = Loc.T("Скрывать в трей при нажатии «Свернуть»", "Minimize to system tray");
            _tglAutoUpdateCheck.Text = Loc.T("Проверять обновления на GitHub при запуске", "Check for GitHub updates on startup");
            _btnCheckUpdates.Text = Loc.T("Проверить обновления", "Check for updates");
            _btnOpenSettingsDir.Text = Loc.T("Папка настроек", "Settings folder");

            // Page 3
            _lblPresetsHeading.Text = Loc.T("Сохранённые пресеты", "Saved presets");
            _lblPresetsSub.Text = Loc.T("Пресет сохраняет весь набор: режим, цвета, палитру, звук и раскладку клавиш.", "Each preset saves mode, colors, palette, audio EQ, and per-key map.");
            _lblFilePresetsHeading.Text = Loc.T("Файлы пресетов (экспорт и импорт)", "Preset files (Export & Import)");
            _lblFilePresetsSub.Text = Loc.T("Сохраняйте пресеты в файлы .clevopreset, чтобы делиться ими или делать резервные копии.", "Save presets to .clevopreset files for backup or sharing.");
            _btnExportPreset.Text = Loc.T("Сохранить пресет в файл...", "Save preset to file...");
            _btnImportPreset.Text = Loc.T("Загрузить пресет из файла...", "Load preset from file...");

            if (_miOpen != null) { _miOpen.Text = Loc.T("Открыть", "Open"); _miResetExit.Text = Loc.T("Сбросить и выйти", "Reset and exit"); _miExit.Text = Loc.T("Выход", "Exit"); }

            _tip.SetToolTip(_tglAutoSave, Loc.T("Сохранять все изменения автоматически. Если выкл. — сохранение только по кнопке «Сохранить».", "Save every change automatically. When off, use the Save button."));
            _tip.SetToolTip(_btnOpenSettingsDir, _settingsPath);
            _suppressEvents = false;

            UpdatePageTitle(); UpdatePauseButtonUi(); UpdatePressColorUi(); UpdateAudioStatusText(); UpdateCalibrationPreview(); RefreshPresetRowsUi(); UpdateKbStagePreview();
            _sidebar.Invalidate();
        }

        private StudioSlider MakeKbCalSlider(Panel parent, ref int y, string title, int val, Color col, out Label lblVal)
        {
            parent.Controls.Add(new Label { Text = title, Location = new Point(InnerX, y + 2), Size = new Size(24, 22), ForeColor = col, Font = StudioTheme.BodySemiFont });
            var sld = new StudioSlider { Location = new Point(InnerX + 28, y + 1), Size = new Size(InnerW - 90, 24), Minimum = 0, Maximum = 100, Value = Math.Max(0, Math.Min(100, val)), Enabled = _kb.IsAvailable, AccentColor = col };
            var vLbl = new Label { Text = sld.Value + "%", Location = new Point(ContentW - InnerX - 54, y + 2), Size = new Size(54, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallSemiFont, TextAlign = ContentAlignment.MiddleRight };
            lblVal = vLbl;
            sld.ValueChanged += (s, e) =>
            {
                vLbl.Text = sld.Value + "%";
                if (_sldKbCalR != null) _kb.CalR = _sldKbCalR.Value;
                if (_sldKbCalG != null) _kb.CalG = _sldKbCalG.Value;
                if (_sldKbCalB != null) _kb.CalB = _sldKbCalB.Value;
                UpdateCalibrationPreview();
                if (!_suppressEvents) { OnSettingChanged(); ApplyKbCalibrationNow(); }
            };
            parent.Controls.Add(sld); parent.Controls.Add(vLbl); y += 34;
            return sld;
        }

        private static void PaintSwatchBox(Graphics g, Panel pnl)
        {
            g.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, pnl.Width - 1, pnl.Height - 1);
            TextRenderer.DrawText(g, ColorUtils.ToHex(pnl.BackColor), StudioTheme.SmallSemiFont, new Rectangle(0, 0, pnl.Width, pnl.Height), ColorUtils.IdealTextColor(pnl.BackColor), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void RefreshPresetRowsUi()
        {
            for (int i = 0; i < _presets.Length; i++)
            {
                KeyboardPreset pr = _presets[i];
                if (pr == null || _presetNameLbl[i] == null) continue;
                _presetColorBar[i].BackColor = pr.StaticColor; _presetColorBar[i].Invalidate();
                _presetNameLbl[i].Text = pr.Name;
                _presetSubLbl[i].Text = pr.BuildSummary();
                _presetLoadBtn[i].Primary = (i == _activePresetIdx);
                _presetLoadBtn[i].Text = (i == _activePresetIdx) ? Loc.T("Активен", "Active") : Loc.T("Загрузить", "Load");
                _presetSaveBtn[i].Text = Loc.T("Сохранить сюда", "Save here");
                _presetRenBtn[i].Text = Loc.T("Имя", "Name");
                _presetLoadBtn[i].Invalidate(); _presetSaveBtn[i].Invalidate(); _presetRenBtn[i].Invalidate();
            }
        }

        private void ExportPresetToFile()
        {
            using (var sfd = new SaveFileDialog { Title = Loc.T("Сохранить пресет в файл", "Save preset to file"), Filter = "Clevo Studio Preset (*.clevopreset)|*.clevopreset|All files (*.*)|*.*", FileName = "keyboard_preset.clevopreset" })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try { File.WriteAllText(sfd.FileName, "ClevoKbPresetV2=" + CaptureCurrentPreset(Path.GetFileNameWithoutExtension(sfd.FileName)).Serialize(), Encoding.UTF8); ShowToast(Loc.T("Сохранено", "Exported")); }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                }
            }
        }

        private void ImportPresetFromFile()
        {
            using (var ofd = new OpenFileDialog { Title = Loc.T("Загрузить пресет из файла", "Load preset from file"), Filter = "Clevo Studio Preset (*.clevopreset;*.ini)|*.clevopreset;*.ini|All files (*.*)|*.*" })
            {
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        string content = File.ReadAllText(ofd.FileName, Encoding.UTF8).Trim();
                        if (content.StartsWith("ClevoKbPresetV2=", StringComparison.Ordinal)) content = content.Substring("ClevoKbPresetV2=".Length);
                        KeyboardPreset loaded = KeyboardPreset.Deserialize(content, null);
                        if (loaded == null) { MessageBox.Show(this, Loc.T("Неверный формат файла пресета.", "Invalid preset file."), "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                        ApplyPresetObject(loaded, -1, Loc.T("Файл загружен", "Preset loaded"));
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                }
            }
        }

        private void ReflowLightPage()
        {
            if (_cardMode == null || _cardTune == null || _cardQuickLayers == null) return;
            bool isStatic = (_activeMode == EffectMode.Static), isRainbow = (_activeMode == EffectMode.Rainbow);
            bool isGradOrBreath = (_activeMode == EffectMode.Gradient || _activeMode == EffectMode.Breathing), isScreen = (_activeMode == EffectMode.Ambilight);
            bool showMainColor = isStatic || _activeMode == EffectMode.Breathing;
            bool showMinBright = isScreen || _activeMode == EffectMode.Breathing;
            bool showSpeed = isRainbow || isGradOrBreath;
            bool showSmooth = !isStatic;

            _btnPickMainColor.Visible = showMainColor; _lblQuickColorsTitle.Visible = isStatic; _pnlQuickSwatches.Visible = isStatic; _btnOpenPalette.Visible = isStatic;
            _rainbowBar.Visible = isRainbow; _gradBar.Visible = isGradOrBreath; _lblPaletteTitle.Visible = isGradOrBreath; _btnAddColor.Visible = isGradOrBreath; _flpColors.Visible = isGradOrBreath;
            _lblAmbiModeTitle.Visible = isScreen; _segAmbiMode.Visible = isScreen; _lblAmbiZoneTitle.Visible = isScreen; _segAmbiZone.Visible = isScreen;
            UpdateAmbiRegionUi();

            bool paletteScroll = isGradOrBreath && _gradientColors.Count > 4;
            _flpColors.Height = paletteScroll ? 48 : 32;
            _cardMode.Height = isStatic ? 140 : (isRainbow ? 120 : (isGradOrBreath ? (paletteScroll ? 172 : 156) : 176));

            bool anyMotion = showMinBright || showSpeed || showSmooth;
            _divTuneMotion.Visible = anyMotion;
            int ty = 120;
            _lblMinBrightTitle.Visible = showMinBright; _sldMinBright.Visible = showMinBright; _lblMinBrightVal.Visible = showMinBright;
            if (showMinBright) { _lblMinBrightTitle.Top = ty + 1; _sldMinBright.Top = ty; _lblMinBrightVal.Top = ty + 1; ty += 30; }
            _lblSpeedTitle.Visible = showSpeed; _sldSpeed.Visible = showSpeed; _lblSpeedVal.Visible = showSpeed;
            _btnSpeedMinus.Visible = showSpeed; _btnPauseResume.Visible = showSpeed; _btnSpeedPlus.Visible = showSpeed;
            if (showSpeed) { _lblSpeedTitle.Top = ty + 1; _sldSpeed.Top = ty; _lblSpeedVal.Top = ty + 1; _btnSpeedMinus.Top = ty; _btnPauseResume.Top = ty; _btnSpeedPlus.Top = ty; ty += 30; }
            _lblSmoothTitle.Visible = showSmooth; _sldSmooth.Visible = showSmooth; _lblSmoothVal.Visible = showSmooth;
            if (showSmooth) { _lblSmoothTitle.Top = ty + 1; _sldSmooth.Top = ty; _lblSmoothVal.Top = ty + 1; ty += 30; }

            _cardTune.Location = new Point(0, _cardMode.Bottom + 12);
            _cardTune.Height = anyMotion ? (ty + 12) : 112;
            _cardQuickLayers.Location = new Point(0, _cardTune.Bottom + 12);
            UpdatePauseButtonUi();
        }

        private void UpdateAmbiRegionUi()
        {
            if (_btnSelectRegion == null || _lblAmbiRectInfo == null) return;
            bool isCustom = (_activeMode == EffectMode.Ambilight && _ambiZone == 2);
            _btnSelectRegion.Visible = isCustom; _lblAmbiRectInfo.Visible = isCustom;
            if (isCustom)
            {
                Rectangle sb = Screen.PrimaryScreen.Bounds;
                _lblAmbiRectInfo.Text = Math.Max(16, (int)Math.Round(_ambiCustomNorm.Width * sb.Width)) + "×" + Math.Max(16, (int)Math.Round(_ambiCustomNorm.Height * sb.Height));
                _segAmbiZone.Width = 286;
            }
            else _segAmbiZone.Width = ContentW - InnerX - CtrlX;
        }

        private void SetPressFlags(bool kb, bool mouse)
        {
            _pressKb = kb; _pressMouse = mouse;
            _suppressEvents = true;
            if (_tglPressKb != null) _tglPressKb.Checked = kb; if (_tglQuickPressKb != null) _tglQuickPressKb.Checked = kb;
            if (_tglPressMouse != null) _tglPressMouse.Checked = mouse; if (_tglQuickPressMouse != null) _tglQuickPressMouse.Checked = mouse;
            _suppressEvents = false;
            if (!kb && !mouse && _pressMeter != null) _pressMeter.SetLevel(0f, StudioTheme.Accent);
            UpdatePressColorUi(); UpdateNavIndicators(); EnsureTimerState(); UpdateCalibrationPreview(); UpdateKbStagePreview(); OnSettingChanged();
        }

        private void SetAudioEnabled(bool on)
        {
            _overlayAudio = on;
            _suppressEvents = true;
            if (_tglAudio != null) _tglAudio.Checked = on; if (_tglQuickAudio != null) _tglQuickAudio.Checked = on;
            _suppressEvents = false;
            if (_overlayAudio) _audio.Start(); else { _audio.Stop(); _eqControl.ClearSpectrum(); }
            UpdateAudioStatusText(); UpdateNavIndicators(); EnsureTimerState(); UpdateCalibrationPreview(); UpdateKbStagePreview(); OnSettingChanged();
        }

        private void OpenKeyColorMapEditor()
        {
            bool wasRunning = _effectTimer.Enabled; _effectTimer.Stop();
            using (var dlg = new KeyColorMapForm(_keyColorMap, _keyUnmappedFallback, (c) => _kb.BeginSetAllColor(ColorUtils.ApplyMaxBrightness(c, _maxBrightPct))))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _keyColorMap.Clear(); foreach (var kv in dlg.ResultMap) _keyColorMap[kv.Key] = kv.Value;
                    _keyUnmappedFallback = dlg.UnmappedFallbackMode;
                    UpdatePressColorUi(); OnSettingChanged();
                }
            }
            if (wasRunning) EnsureTimerState();
            else if (_activeMode == EffectMode.Static && !AnyReactiveOverlay()) _kb.BeginSetAllColor(ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct), true);
        }

        private void ApplyStaticColorQuick(Color c)
        {
            ClearWhiteTestState(); _activePresetIdx = -1; RefreshPresetRowsUi();
            _staticColor = c; _currentUnscaledColor = c;
            _btnPickMainColor.CustomFill = c; _btnPickMainColor.Text = ColorUtils.ToHex(c); _btnPickMainColor.Invalidate();
            if (_gradientColors.Count > 0) { _gradientColors[0] = c; RebuildColorChips(); }
            if (_activeMode == EffectMode.Static) SetMode(EffectMode.Static, applyImmediately: true); else UpdateCalibrationPreview();
            OnSettingChanged();
        }

        private void OpenMainColorPicker()
        {
            bool wasRunning = _effectTimer.Enabled; _effectTimer.Stop();
            Color? picked = OpenLivePicker(_staticColor, Loc.T("Основной цвет", "Primary color"), true);
            if (picked.HasValue) ApplyStaticColorQuick(picked.Value);
            if (wasRunning) EnsureTimerState();
        }

        private void AddPaletteColor()
        {
            if (_gradientColors.Count >= MaxGradientColors) return;
            bool wasRunning = _effectTimer.Enabled; _effectTimer.Stop();
            Color? picked = OpenLivePicker(ColorUtils.HsvToColor((_gradientColors.Count * 58) % 360, 0.9, 1.0), Loc.T("Новый цвет", "New color"), false);
            if (picked.HasValue) { _gradientColors.Add(picked.Value); RebuildColorChips(); UpdatePressColorUi(); OnSettingChanged(); }
            if (wasRunning) EnsureTimerState();
        }

        private void OpenRegionSelector()
        {
            Hide(); Application.DoEvents(); Thread.Sleep(110);
            try
            {
                using (var sel = new ScreenRegionSelectorForm(_ambiCustomNorm))
                    if (sel.ShowDialog() == DialogResult.OK)
                    {
                        _ambiCustomNorm = sel.SelectedNormalized; _ambiZone = 2;
                        _suppressEvents = true; _segAmbiZone.SelectedIndex = 2; _suppressEvents = false;
                        OnSettingChanged(); ShowToast(Loc.T("Область выбрана", "Region updated"));
                    }
            }
            finally { ShowFromTray(); UpdateAmbiRegionUi(); UpdateKbStagePreview(); }
        }

        private void ResetEverything()
        {
            _suppressEvents = true;
            _pressKb = false; _pressMouse = false; _overlayAudio = false;
            _tglPressKb.Checked = false; _tglPressMouse.Checked = false; _tglAudio.Checked = false;
            _tglQuickPressKb.Checked = false; _tglQuickPressMouse.Checked = false; _tglQuickAudio.Checked = false;
            _audio.Stop(); _eqControl.ClearSpectrum();
            _suppressEvents = false;
            ClearWhiteTestState(); _activePresetIdx = -1; RefreshPresetRowsUi();
            StopEffect(); _kb.RestoreInitial();
            if (_kb.IsAvailable)
            {
                _staticColor = _kb.InitialColor; _currentUnscaledColor = _staticColor; _currentRenderedColor = _staticColor;
                _btnPickMainColor.CustomFill = _staticColor; _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor); _btnPickMainColor.Invalidate();
            }
            _ambiInitialized = false;
            UpdateAudioStatusText(); UpdateNavIndicators(); UpdateLiveAccentStrip(_staticColor); UpdateCalibrationPreview(); UpdateKbStagePreview();
            ShowToast(Loc.T("Сброшено", "Reset"));
        }

        private bool AnyReactiveOverlay() { return _pressKb || _pressMouse || _overlayAudio; }
        private Color GetCurrentLogicalColor() { if (_whiteTestActive) return Color.White; return (_activeMode == EffectMode.Static && !AnyReactiveOverlay()) ? _staticColor : _currentUnscaledColor; }

        private void ApplyFinalColor(Color unscaled)
        {
            _currentUnscaledColor = unscaled;
            Color final = ColorUtils.ApplyMaxBrightness(unscaled, _maxBrightPct);
            _currentRenderedColor = final;
            _kb.BeginSetAllColor(final);
            if (Visible && WindowState != FormWindowState.Minimized)
            {
                UpdateLiveAccentStrip(final);
                UpdateKbStagePreview();
                if (_activeTab == 2) UpdateCalibrationPreview();
            }
        }

        private void SetMode(EffectMode mode, bool applyImmediately)
        {
            _activeMode = mode; _isPaused = false; UpdatePauseButtonUi();
            if (_segMode != null && _segMode.SelectedIndex != (int)mode)
            {
                bool prevSup = _suppressEvents; _suppressEvents = true;
                _segMode.SelectedIndex = (int)mode;
                _suppressEvents = prevSup;
            }
            ReflowLightPage();
            if (!applyImmediately) { StopEffect(); UpdateKbStagePreview(); return; }
            if (mode == EffectMode.Static)
            {
                _currentUnscaledColor = _staticColor;
                if (!AnyReactiveOverlay()) { _effectTimer.Stop(); Color final = ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct); _currentRenderedColor = final; _kb.BeginSetAllColor(final, true); UpdateLiveAccentStrip(final); }
                else EnsureTimerState();
            }
            else { if (mode == EffectMode.Ambilight) _ambiInitialized = false; EnsureTimerState(); }
            UpdateCalibrationPreview(); UpdateKbStagePreview();
        }

        private void EnsureTimerState()
        {
            bool needTimer = (_activeMode != EffectMode.Static) || AnyReactiveOverlay();
            if (needTimer && !_isPaused)
            {
                _effectTimer.Interval = _activeMode == EffectMode.Ambilight ? 85 : (AnyReactiveOverlay() ? 33 : GetAnimIntervalMs());
                _lastTick = DateTime.UtcNow; _effectTimer.Start();
            }
            else
            {
                _effectTimer.Stop();
                if (_activeMode == EffectMode.Static && !AnyReactiveOverlay())
                {
                    _currentUnscaledColor = _staticColor;
                    Color final = ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct);
                    _currentRenderedColor = final; _kb.BeginSetAllColor(final, true);
                    UpdateLiveAccentStrip(final); UpdateCalibrationPreview(); UpdateKbStagePreview();
                }
            }
        }

        private void StopEffect() { _effectTimer.Stop(); _isPaused = false; UpdatePauseButtonUi(); }
        private void TogglePause() { if (_activeMode == EffectMode.Static) return; if (_isPaused) { _isPaused = false; EnsureTimerState(); } else { _isPaused = true; _effectTimer.Stop(); } UpdatePauseButtonUi(); }
        private void UpdatePauseButtonUi() { if (_btnPauseResume == null) return; bool isAnim = (_activeMode != EffectMode.Static && _activeMode != EffectMode.Ambilight); _btnPauseResume.Enabled = isAnim; _btnPauseResume.Text = _isPaused ? Loc.T("Пуск", "Play") : Loc.T("Пауза", "Pause"); _btnPauseResume.Primary = _isPaused; _btnPauseResume.Invalidate(); }

        private void NudgeFineSpeed(double delta)
        {
            _fineSpeedPct = Math.Max(1.0, Math.Min(100.0, Math.Round((_fineSpeedPct + delta) * 2.0) / 2.0));
            _suppressEvents = true; _sldSpeed.Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct))); _suppressEvents = false;
            _lblSpeedVal.Text = FormatSpeed(_fineSpeedPct); OnSettingChanged();
        }

        private int GetAnimIntervalMs() { return (int)Math.Round(96.0 - (_smoothPct / 100.0) * 63.0); }
        private static string FormatSpeed(double pct) { return pct.ToString("0.#", CultureInfo.InvariantCulture) + "%"; }
        private static string FormatAttackLabel(int pct) { return pct <= 1 ? Loc.T("Мгнов.", "Instant") : ((int)Math.Round(pct * 4.5)) + Loc.T(" мс", " ms"); }
        private static string FormatDecayLabel(int pct) { int ms = (int)Math.Round(150 + ((pct - 5) / 95.0) * 2250.0); return ms >= 1000 ? (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + Loc.T(" с", " s") : ms + Loc.T(" мс", " ms"); }

        private void UpdateAudioStatusText()
        {
            if (_lblAudioStatus == null) return;
            if (!_overlayAudio) { _lblAudioStatus.Text = Loc.T("Выключено", "Off"); _lblAudioStatus.ForeColor = StudioTheme.TextDim; }
            else if (_audio.IsLoopbackActive) { _lblAudioStatus.Text = Loc.T("WASAPI FFT · 8 полос", "WASAPI FFT · 8 bands"); _lblAudioStatus.ForeColor = StudioTheme.Accent; }
            else { _lblAudioStatus.Text = Loc.T("Инициализация...", "Initializing..."); _lblAudioStatus.ForeColor = StudioTheme.TextMuted; }
        }

        private void ApplyKbCalibrationNow()
        {
            if (!_kb.IsAvailable) return;
            Color src = _whiteTestActive ? Color.White : GetCurrentLogicalColor();
            _kb.BeginSetAllColor(ColorUtils.ApplyMaxBrightness(src, _maxBrightPct), true);
            UpdateKbStagePreview();
        }

        private void ClearWhiteTestState()
        {
            if (!_whiteTestActive) return;
            _whiteTestActive = false;
            if (_btnTestWhite != null) { _btnTestWhite.Text = Loc.T("Включить белый для проверки", "Test pure white"); _btnTestWhite.Primary = true; _btnTestWhite.CustomFill = null; _btnTestWhite.Invalidate(); }
            UpdateNavIndicators();
        }

        private void ToggleWhiteComparison()
        {
            if (!_whiteTestActive)
            {
                _preWhiteStaticColor = _staticColor; _preWhiteMode = _activeMode; _preWhitePaused = _isPaused; _whiteTestActive = true;
                _effectTimer.Stop();
                Color ws = ColorUtils.ApplyMaxBrightness(Color.White, _maxBrightPct);
                _currentUnscaledColor = Color.White; _currentRenderedColor = ws; _kb.BeginSetAllColor(ws, true);
                UpdateLiveAccentStrip(ws); UpdateCalibrationPreview(); UpdateKbStagePreview(); UpdateNavIndicators();
                _btnTestWhite.Text = Loc.T("Выключить белый (вернуть цвет)", "Stop white test (restore)");
                _btnTestWhite.Primary = false; _btnTestWhite.CustomFill = Color.FromArgb(62, 69, 86); _btnTestWhite.Invalidate();
            }
            else
            {
                _whiteTestActive = false; _staticColor = _preWhiteStaticColor; _activeMode = _preWhiteMode; _isPaused = _preWhitePaused;
                _suppressEvents = true; _segMode.SelectedIndex = (int)_preWhiteMode; _suppressEvents = false;
                _btnPickMainColor.CustomFill = _staticColor; _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor); _btnPickMainColor.Invalidate();
                _btnTestWhite.Text = Loc.T("Включить белый для проверки", "Test pure white"); _btnTestWhite.Primary = true; _btnTestWhite.CustomFill = null; _btnTestWhite.Invalidate();
                SetMode(_preWhiteMode, applyImmediately: true);
                if (_preWhitePaused && _activeMode != EffectMode.Static) { _isPaused = true; _effectTimer.Stop(); UpdatePauseButtonUi(); }
                UpdateCalibrationPreview(); UpdateKbStagePreview(); UpdateNavIndicators();
            }
        }

        private Color PickNextRandomColor()
        {
            double hue = 0.0;
            for (int a = 0; a < 12; a++) { hue = _rng.NextDouble() * 360.0; double d = Math.Abs(hue - _lastRandomHue); if (d > 180.0) d = 360.0 - d; if (d >= 45.0) break; }
            _lastRandomHue = hue; return ColorUtils.HsvToColor(hue, 1.0, 1.0);
        }

        private Color GetNextCycleColor() { if (_pressColorMode == 1 && _gradientColors.Count > 0) return _gradientColors[_pressColorIndex % _gradientColors.Count]; if (_pressColorMode == 2) return _nextRandomColor; return _staticColor; }

        private void AdvancePressColor(bool triggerFlash)
        {
            if (_pressColorMode == 2) { _activePressColor = _nextRandomColor; _nextRandomColor = PickNextRandomColor(); }
            else { int len = Math.Max(1, _gradientColors.Count); _activePressColor = GetNextCycleColor(); _pressColorIndex = (_pressColorIndex + 1) % len; }
            UpdatePressColorUi();
            if (triggerFlash) { _pressTarget = 1.0; if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = 0.0; } EnsureTimerState(); }
        }

        private void UpdatePressColorUi()
        {
            if (_pnlNextPressColor == null || _btnStepPressColor == null || _segPressColorMode == null || _btnEditKeyColors == null) return;
            bool cycling = (_pressColorMode == 1 || _pressColorMode == 2), perKey = (_pressColorMode == 3);
            _pnlNextPressColor.Visible = cycling; _btnStepPressColor.Visible = cycling; _btnEditKeyColors.Visible = perKey;
            _segPressColorMode.Width = (cycling || perKey) ? (ContentW - InnerX - CtrlX - 122) : (ContentW - InnerX - CtrlX);
            if (cycling) { _btnStepPressColor.Text = (_pressColorMode == 2) ? Loc.T("Тест", "Test") : Loc.T("Сдвиг", "Next"); _pnlNextPressColor.BackColor = GetNextCycleColor(); _btnStepPressColor.Invalidate(); }
            if (perKey) { _btnEditKeyColors.Text = Loc.T("Настроить (", "Edit (") + _keyColorMap.Count + ")"; _btnEditKeyColors.Invalidate(); }
        }

        private void UpdateLiveAccentStrip(Color c) { if (_liveStrip != null && _liveStrip.BackColor != c) _liveStrip.BackColor = c; }

        private void UpdateKbStagePreview()
        {
            if (_kbPreview == null || !Visible || WindowState == FormWindowState.Minimized) return;
            Color logicalKb = _whiteTestActive ? ColorUtils.ApplyMaxBrightness(Color.White, _maxBrightPct) : _currentRenderedColor;
            Color kbPreview = _previewCalibrated ? _kb.ApplyCalibration(logicalKb) : logicalKb;
            string cap;
            if (_whiteTestActive) cap = Loc.T("Проверка белого", "White test");
            else
            {
                switch (_activeMode)
                {
                    case EffectMode.Static: cap = Loc.T("Один цвет · ", "Static · ") + ColorUtils.ToHex(_staticColor); break;
                    case EffectMode.Rainbow: cap = Loc.T("Радуга · ", "Rainbow · ") + FormatSpeed(_fineSpeedPct); break;
                    case EffectMode.Gradient: cap = Loc.T("Переливание · ", "Gradient · ") + _gradientColors.Count; break;
                    case EffectMode.Breathing: cap = Loc.T("Дыхание · ", "Breathing · ") + FormatSpeed(_fineSpeedPct); break;
                    default:
                        string[] z = Loc.IsEn ? new[] { "Full", "Bottom", "Region" } : new[] { "Весь экран", "Низ", "Область" };
                        cap = Loc.T("Экран · ", "Screen · ") + z[Math.Max(0, Math.Min(2, _ambiZone))]; break;
                }
            }
            _kbPreview.UpdateState(kbPreview, cap);
        }

        private Color? OpenLivePicker(Color initial, string hint, bool updateStaticPreview)
        {
            using (var dlg = new LiveColorPickerForm(initial, hint, (previewColor) =>
            {
                Color scaled = ColorUtils.ApplyMaxBrightness(previewColor, _maxBrightPct);
                _kb.BeginSetAllColor(scaled);
                if (updateStaticPreview) { _staticColor = previewColor; _currentUnscaledColor = previewColor; _currentRenderedColor = scaled; }
                UpdateLiveAccentStrip(scaled); UpdateCalibrationPreview(); UpdateKbStagePreview();
            }))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) return dlg.SelectedColor;
                if (updateStaticPreview) { _staticColor = initial; _currentUnscaledColor = initial; }
                Color scaledInit = ColorUtils.ApplyMaxBrightness(initial, _maxBrightPct);
                if (updateStaticPreview) _currentRenderedColor = scaledInit;
                _kb.BeginSetAllColor(scaledInit, true);
                UpdateLiveAccentStrip(scaledInit); UpdateCalibrationPreview(); UpdateKbStagePreview();
                return null;
            }
        }

        private void RebuildColorChips()
        {
            if (_flpColors == null) return;
            _flpColors.SuspendLayout();
            while (_flpColors.Controls.Count > 0) { var ctrl = _flpColors.Controls[0]; _flpColors.Controls.RemoveAt(0); ctrl.Dispose(); }
            for (int i = 0; i < _gradientColors.Count; i++)
            {
                int idx = i; Color c = _gradientColors[idx];
                var chip = new Panel { Size = new Size(_gradientColors.Count > 1 ? 88 : 70, 26), Margin = new Padding(0, 2, 4, 0), BackColor = StudioTheme.ControlBg };
                var btnColor = new StudioButton { Text = ColorUtils.ToHex(c), Location = new Point(0, 0), Size = new Size(_gradientColors.Count > 1 ? 66 : 70, 26), CustomFill = c, CornerRadius = 5, Font = StudioTheme.SmallFont };
                btnColor.Click += (s, e) =>
                {
                    bool wasRunning = _effectTimer.Enabled; _effectTimer.Stop();
                    Color? picked = OpenLivePicker(_gradientColors[idx], Loc.T("Цвет ", "Color ") + (idx + 1), false);
                    if (picked.HasValue) { _gradientColors[idx] = picked.Value; RebuildColorChips(); UpdatePressColorUi(); OnSettingChanged(); }
                    if (wasRunning) EnsureTimerState();
                };
                chip.Controls.Add(btnColor);
                if (_gradientColors.Count > 1)
                {
                    var btnRem = new StudioButton { Text = "×", Location = new Point(66, 0), Size = new Size(22, 26), Subtle = true, CornerRadius = 4, Font = StudioTheme.BodySemiFont };
                    btnRem.Click += (s, e) => { if (_gradientColors.Count > 1) { _gradientColors.RemoveAt(idx); RebuildColorChips(); UpdatePressColorUi(); OnSettingChanged(); } };
                    chip.Controls.Add(btnRem);
                }
                _flpColors.Controls.Add(chip);
            }
            _btnAddColor.Enabled = (_gradientColors.Count < MaxGradientColors);
            _flpColors.ResumeLayout();
            if (_gradBar != null) _gradBar.SetColors(_gradientColors);
            ReflowLightPage();
        }

        private void EffectTimer_Tick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.25, (now - _lastTick).TotalSeconds);
            _lastTick = now;

            double speedFactor = _fineSpeedPct / 100.0;
            _phase = (_phase + dt * (0.12 + speedFactor * 1.15)) % 1.0;

            Color baseColor = _staticColor;
            if (!_isPaused)
            {
                switch (_activeMode)
                {
                    case EffectMode.Static: baseColor = _staticColor; break;
                    case EffectMode.Rainbow: baseColor = ColorUtils.HsvToColor(_phase * 360.0, 1.0, 1.0); break;
                    case EffectMode.Gradient: baseColor = ColorUtils.SampleGradientList(_gradientColors, _phase); break;
                    case EffectMode.Breathing:
                    {
                        double minF = _minBrightPct / 100.0;
                        double wave = minF + (1.0 - minF) * (0.5 - 0.5 * Math.Cos(_phase * 2.0 * Math.PI));
                        Color col = _gradientColors.Count > 1 ? ColorUtils.SampleGradientList(_gradientColors, ((now - DateTime.Today).TotalSeconds * (0.05 + speedFactor * 0.25)) % 1.0) : _staticColor;
                        baseColor = Color.FromArgb((int)Math.Round(col.R * wave), (int)Math.Round(col.G * wave), (int)Math.Round(col.B * wave));
                        break;
                    }
                    case EffectMode.Ambilight:
                    {
                        Color sampled = SampleScreenColor();
                        if (!_ambiInitialized) { _ambiR = sampled.R; _ambiG = sampled.G; _ambiB = sampled.B; _ambiInitialized = true; }
                        else { double alpha = 1.0 - (_smoothPct / 100.0) * 0.92; _ambiR += (sampled.R - _ambiR) * alpha; _ambiG += (sampled.G - _ambiG) * alpha; _ambiB += (sampled.B - _ambiB) * alpha; }
                        baseColor = ColorUtils.ApplyMinBrightness(Color.FromArgb(ColorUtils.ClampByte(_ambiR), ColorUtils.ClampByte(_ambiG), ColorUtils.ClampByte(_ambiB)), _minBrightPct);
                        break;
                    }
                }
            }

            Color outColor = baseColor;
            bool uiVisible = Visible && WindowState != FormWindowState.Minimized;

            if (AnyReactiveOverlay())
            {
                bool pressOn = _pressKb || _pressMouse;
                if (pressOn)
                {
                    bool mouseHit, kbHit, mouseHeld, kbHeld; int pressedVk, heldVk;
                    InputWatcher.PollPressState(out mouseHit, out kbHit, out mouseHeld, out kbHeld, out pressedVk, out heldVk, _pressColorMode == 3 ? _keyColorMap : null);
                    bool triggered = (_pressKb && kbHit) || (_pressMouse && mouseHit);
                    bool held = _pressHold && ((_pressKb && kbHeld) || (_pressMouse && mouseHeld));

                    if (_pressColorMode == 3)
                    {
                        bool hasMappedPress = _pressKb && kbHit && pressedVk > 0 && _keyColorMap.ContainsKey(pressedVk);
                        bool hasMappedHold = _pressHold && _pressKb && kbHeld && heldVk > 0 && _keyColorMap.ContainsKey(heldVk);
                        if (hasMappedPress) { _activePressColor = _keyColorMap[pressedVk]; _pressTarget = 1.0; if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = held ? 1.0 : 0.0; } }
                        else if (triggered)
                        {
                            if (_keyUnmappedFallback == 0) { _activePressColor = baseColor; _pressTarget = 1.0; if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = held ? 1.0 : 0.0; } }
                            else if (_keyUnmappedFallback == 2) { _activePressColor = PickNextRandomColor(); _pressTarget = 1.0; if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = held ? 1.0 : 0.0; } }
                        }
                        if (hasMappedHold) { if (!hasMappedPress) _activePressColor = _keyColorMap[heldVk]; _pressTarget = 1.0; if (_pressAttackPct <= 1) _pressLevel = 1.0; }
                        else if (held && _keyUnmappedFallback != 1) { _pressTarget = 1.0; if (_pressAttackPct <= 1) _pressLevel = 1.0; }
                        else if (held && _keyUnmappedFallback == 1) held = false;
                    }
                    else
                    {
                        if (triggered)
                        {
                            if (_pressColorMode == 1 || _pressColorMode == 2) AdvancePressColor(triggerFlash: false); else _activePressColor = baseColor;
                            _pressTarget = 1.0; if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = held ? 1.0 : 0.0; }
                        }
                        if (held) { _pressTarget = 1.0; if (_pressAttackPct <= 1) _pressLevel = 1.0; }
                    }

                    if (_pressTarget > _pressLevel) { _pressLevel = Math.Min(1.0, _pressLevel + dt / Math.Max(0.015, _pressAttackPct * 0.0045)); if (_pressLevel >= 0.99 && !held) _pressTarget = 0.0; }
                    else if (!held) { _pressTarget = 0.0; _pressLevel = Math.Max(0.0, _pressLevel - dt / (0.15 + ((_pressDecayPct - 5) / 95.0) * 2.25)); }
                    if (uiVisible && _activeTab == 1 && _pressMeter != null) _pressMeter.SetLevel((float)_pressLevel, _pressColorMode == 0 ? baseColor : _activePressColor);
                }
                else { _pressLevel = 0.0; _pressTarget = 0.0; }

                if (_overlayAudio)
                {
                    float weighted = _audio.ReadWeightedLevel(_eqControl.Weights, _eqBandsLive);
                    if (uiVisible && _activeTab == 1) { _eqControl.SetSpectrum(_eqBandsLive); UpdateAudioStatusText(); }
                    double target = Math.Min(1.0, weighted * (_audioGainPct / 100.0));
                    if (target > _audioLevel) _audioLevel += (target - _audioLevel) * 0.68; else _audioLevel = Math.Max(0.0, _audioLevel - dt * 2.6);
                }
                else _audioLevel = 0.0;

                double pressFloor = pressOn ? (_pressMinBrightPct / 100.0) : 0.0;
                double audioFloor = _overlayAudio ? (_audioMinBrightPct / 100.0) : 0.0;
                double pressMult = pressOn ? (pressFloor + (1.0 - pressFloor) * _pressLevel) : 0.0;
                double audioMult = _overlayAudio ? (audioFloor + (1.0 - audioFloor) * _audioLevel) : 0.0;

                if (_pressColorMode == 1 || _pressColorMode == 2 || _pressColorMode == 3)
                {
                    double bgMult = Math.Max(Math.Max(pressFloor, audioFloor), audioMult);
                    Color bgCol = Color.FromArgb(ColorUtils.ClampByte(baseColor.R * bgMult), ColorUtils.ClampByte(baseColor.G * bgMult), ColorUtils.ClampByte(baseColor.B * bgMult));
                    Color pressCol = Color.FromArgb(ColorUtils.ClampByte(_activePressColor.R * _pressLevel), ColorUtils.ClampByte(_activePressColor.G * _pressLevel), ColorUtils.ClampByte(_activePressColor.B * _pressLevel));
                    outColor = Color.FromArgb(Math.Max(bgCol.R, pressCol.R), Math.Max(bgCol.G, pressCol.G), Math.Max(bgCol.B, pressCol.B));
                }
                else
                {
                    double mult = Math.Max(pressMult, audioMult);
                    outColor = Color.FromArgb(ColorUtils.ClampByte(baseColor.R * mult), ColorUtils.ClampByte(baseColor.G * mult), ColorUtils.ClampByte(baseColor.B * mult));
                }
            }

            ApplyFinalColor(outColor);
        }

        private Rectangle GetCaptureRect()
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            if (_ambiZone == 1) { int h = Math.Max(16, b.Height / 3); return new Rectangle(b.Left, b.Bottom - h, b.Width, h); }
            if (_ambiZone == 2)
            {
                int x = b.Left + (int)Math.Round(Math.Max(0f, Math.Min(0.95f, _ambiCustomNorm.X)) * b.Width);
                int y = b.Top + (int)Math.Round(Math.Max(0f, Math.Min(0.95f, _ambiCustomNorm.Y)) * b.Height);
                int w = Math.Max(16, (int)Math.Round(Math.Max(0.02f, _ambiCustomNorm.Width) * b.Width));
                int h = Math.Max(16, (int)Math.Round(Math.Max(0.02f, _ambiCustomNorm.Height) * b.Height));
                if (x + w > b.Right) w = Math.Max(16, b.Right - x);
                if (y + h > b.Bottom) h = Math.Max(16, b.Bottom - y);
                return new Rectangle(x, y, w, h);
            }
            return b;
        }

        private Color SampleScreenColor()
        {
            Color fallback = Color.FromArgb(ColorUtils.ClampByte(_ambiR), ColorUtils.ClampByte(_ambiG), ColorUtils.ClampByte(_ambiB));
            return _screenSampler.Sample(GetCaptureRect(), _ambiColorMode == 1, fallback);
        }

        private void UpdateCalibrationPreview()
        {
            Color src = GetCurrentLogicalColor();
            if (_lblCalBaseInfo != null) _lblCalBaseInfo.Text = (_whiteTestActive ? Loc.T("Проверка: ", "Testing: ") : Loc.T("Исходный цвет: ", "Source: ")) + ColorUtils.ToHex(src);
            if (_pnlCalSrc != null) { _pnlCalSrc.BackColor = src; _pnlCalSrc.Invalidate(); }
            if (_pnlCalOut != null) { _pnlCalOut.BackColor = _kb.ApplyCalibration(src); _pnlCalOut.Invalidate(); }
        }

        private static string ResolveSettingsPath(string appFolderName)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appFolderName);
            string target = Path.Combine(dir, "settings.ini");
            try
            {
                Directory.CreateDirectory(dir);
                string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
                if (!File.Exists(target) && File.Exists(legacy)) File.Copy(legacy, target, false);
            }
            catch { }
            return target;
        }

        private void OpenSettingsFolder()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                    if (File.Exists(_settingsPath)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + _settingsPath + "\"");
                    else System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch (Exception ex) { MessageBox.Show(this, _settingsPath + "\n\n" + ex.Message, "Settings", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath)) return;
                foreach (string line in File.ReadAllLines(_settingsPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    int iv; double dv;
                    if (k == "Lang") Loc.IsEn = !v.Equals("ru", StringComparison.OrdinalIgnoreCase);
                    else if (k == "AutoSave" && int.TryParse(v, out iv)) _autoSave = (iv != 0);
                    else if (k == "CheckUpdates" && int.TryParse(v, out iv)) _checkUpdatesOnStartup = (iv != 0);
                    else if (k == "PreviewCalibrated" && int.TryParse(v, out iv)) _previewCalibrated = (iv != 0);
                    else if (k == "KbCalR" && int.TryParse(v, out iv)) _kb.CalR = Math.Max(0, Math.Min(100, iv));
                    else if (k == "KbCalG" && int.TryParse(v, out iv)) _kb.CalG = Math.Max(0, Math.Min(100, iv));
                    else if (k == "KbCalB" && int.TryParse(v, out iv)) _kb.CalB = Math.Max(0, Math.Min(100, iv));
                    else if (k == "Mode" && int.TryParse(v, out iv)) { _activeMode = (EffectMode)Math.Max(0, Math.Min(4, iv)); _hasSavedMode = true; }
                    else if (k == "StaticColor" && int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) { _staticColor = Color.FromArgb(iv); _currentUnscaledColor = _staticColor; _currentRenderedColor = _staticColor; }
                    else if (k == "Palette")
                    {
                        var loaded = new List<Color>();
                        foreach (string h in v.Split(',')) { int argb; if (int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out argb)) loaded.Add(Color.FromArgb(argb)); }
                        if (loaded.Count > 0) { _gradientColors.Clear(); _gradientColors.AddRange(loaded); }
                    }
                    else if (k == "KeyColors") { _keyColorMap.Clear(); foreach (var kv in KeyboardPreset.DeserializeKeyMap(v)) _keyColorMap[kv.Key] = kv.Value; }
                    else if (k == "KeyFallback" && int.TryParse(v, out iv)) _keyUnmappedFallback = Math.Max(0, Math.Min(2, iv));
                    else if (k == "FineSpeed" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out dv)) _fineSpeedPct = Math.Max(1.0, Math.Min(100.0, dv));
                    else if (k == "SmoothPct" && int.TryParse(v, out iv)) _smoothPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "MaxBrightPct" && int.TryParse(v, out iv)) _maxBrightPct = Math.Max(10, Math.Min(100, iv));
                    else if (k == "MinBrightPct" && int.TryParse(v, out iv)) _minBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "PressMinBrightPct" && int.TryParse(v, out iv)) _pressMinBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "AudioMinBrightPct" && int.TryParse(v, out iv)) _audioMinBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "AudioGainPct" && int.TryParse(v, out iv)) _audioGainPct = Math.Max(100, Math.Min(400, iv));
                    else if (k == "AudioOn" && int.TryParse(v, out iv)) _overlayAudio = (iv != 0);
                    else if (k == "PressKb" && int.TryParse(v, out iv)) _pressKb = (iv != 0);
                    else if (k == "PressMouse" && int.TryParse(v, out iv)) _pressMouse = (iv != 0);
                    else if (k == "PressHold" && int.TryParse(v, out iv)) _pressHold = (iv != 0);
                    else if (k == "PressAttackPct" && int.TryParse(v, out iv)) _pressAttackPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "PressDecayPct" && int.TryParse(v, out iv)) _pressDecayPct = Math.Max(5, Math.Min(100, iv));
                    else if (k == "PressColorMode" && int.TryParse(v, out iv)) _pressColorMode = Math.Max(0, Math.Min(3, iv));
                    else if (k == "AmbiMode" && int.TryParse(v, out iv)) _ambiColorMode = Math.Max(0, Math.Min(1, iv));
                    else if (k == "AmbiZone" && int.TryParse(v, out iv)) _ambiZone = Math.Max(0, Math.Min(2, iv));
                    else if (k == "RestoreOnExit" && int.TryParse(v, out iv)) _restoreOnExit = (iv != 0);
                    else if (k == "MinToTray" && int.TryParse(v, out iv)) _minimizeToTray = (iv != 0);
                    else if (k == "AmbiRect")
                    {
                        string[] parts = v.Split(','); float fx, fy, fw, fh;
                        if (parts.Length == 4 &&
                            float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out fx) &&
                            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out fy) &&
                            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out fw) &&
                            float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out fh))
                            _ambiCustomNorm = new RectangleF(fx, fy, fw, fh);
                    }
                    else if (k == "EqBands")
                    {
                        string[] parts = v.Split(',');
                        for (int i = 0; i < _eqWeightsLoaded.Length && i < parts.Length; i++)
                            if (int.TryParse(parts[i], out iv)) _eqWeightsLoaded[i] = Math.Max(0f, Math.Min(2.0f, iv / 100.0f));
                    }
                    else if (k.StartsWith("Preset", StringComparison.Ordinal) && k.Length == 7)
                    {
                        int pi = k[6] - '0';
                        if (pi >= 0 && pi < _presets.Length) _presets[pi] = KeyboardPreset.Deserialize(v, _presets[pi]);
                    }
                }
            }
            catch { }
        }

        private void SaveSettingsToDisk()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var eqParts = new string[AudioSpectrumMonitor.BandCount];
                for (int i = 0; i < eqParts.Length; i++) { float w = (_eqControl != null) ? _eqControl.Weights[i] : _eqWeightsLoaded[i]; eqParts[i] = ((int)Math.Round(w * 100)).ToString(CultureInfo.InvariantCulture); }
                var palParts = new string[_gradientColors.Count];
                for (int i = 0; i < _gradientColors.Count; i++) palParts[i] = _gradientColors[i].ToArgb().ToString("X8", CultureInfo.InvariantCulture);
                string rectStr = string.Format(CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000},{3:0.000}", _ambiCustomNorm.X, _ambiCustomNorm.Y, _ambiCustomNorm.Width, _ambiCustomNorm.Height);

                var lines = new List<string>
                {
                    "Lang=" + (Loc.IsEn ? "en" : "ru"),
                    "AutoSave=" + (_autoSave ? 1 : 0),
                    "CheckUpdates=" + (_checkUpdatesOnStartup ? 1 : 0),
                    "PreviewCalibrated=" + (_previewCalibrated ? 1 : 0),
                    "KbCalR=" + _kb.CalR, "KbCalG=" + _kb.CalG, "KbCalB=" + _kb.CalB,
                    "Mode=" + (int)_activeMode,
                    "StaticColor=" + _staticColor.ToArgb().ToString("X8", CultureInfo.InvariantCulture),
                    "Palette=" + string.Join(",", palParts),
                    "KeyColors=" + KeyboardPreset.SerializeKeyMap(_keyColorMap),
                    "KeyFallback=" + _keyUnmappedFallback,
                    "FineSpeed=" + _fineSpeedPct.ToString("0.#", CultureInfo.InvariantCulture),
                    "SmoothPct=" + _smoothPct, "MaxBrightPct=" + _maxBrightPct, "MinBrightPct=" + _minBrightPct,
                    "PressMinBrightPct=" + _pressMinBrightPct, "AudioMinBrightPct=" + _audioMinBrightPct,
                    "AudioGainPct=" + _audioGainPct, "AudioOn=" + (_overlayAudio ? 1 : 0),
                    "PressKb=" + (_pressKb ? 1 : 0), "PressMouse=" + (_pressMouse ? 1 : 0), "PressHold=" + (_pressHold ? 1 : 0),
                    "PressAttackPct=" + _pressAttackPct, "PressDecayPct=" + _pressDecayPct, "PressColorMode=" + _pressColorMode,
                    "AmbiMode=" + _ambiColorMode, "AmbiZone=" + _ambiZone, "AmbiRect=" + rectStr,
                    "EqBands=" + string.Join(",", eqParts),
                    "RestoreOnExit=" + (_restoreOnExit ? 1 : 0), "MinToTray=" + (_minimizeToTray ? 1 : 0)
                };
                for (int i = 0; i < _presets.Length; i++)
                    if (_presets[i] != null) lines.Add("Preset" + i + "=" + _presets[i].Serialize());

                File.WriteAllLines(_settingsPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void ShowFromTray()
        {
            if (IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) { WindowState = FormWindowState.Normal; if (IsHandleCreated) ShowWindow(Handle, 9); }
            bool wasTop = TopMost; TopMost = true; BringToFront(); Activate(); TopMost = wasTop;
            if (IsHandleCreated) SetForegroundWindow(Handle);
            UpdateKbStagePreview();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && (_minimizeToTray || _effectTimer.Enabled)) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_bypassUnsavedPrompt && !_autoSave && _hasUnsavedChanges && e.CloseReason == CloseReason.UserClosing)
            {
                ShowFromTray();
                using (var dlg = new UnsavedChangesDialog())
                {
                    dlg.ShowDialog(this);
                    if (dlg.Choice == UnsavedChoice.Cancel) { e.Cancel = true; return; }
                    if (dlg.Choice == UnsavedChoice.SaveAndExit) { SaveSettingsToDisk(); _hasUnsavedChanges = false; }
                }
            }
            else if (_autoSave) SaveSettingsToDisk();

            try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
            if (_activateWaitReg != null) { try { _activateWaitReg.Unregister(null); } catch { } _activateWaitReg = null; }
            _startupUpdateTimer.Stop(); _startupUpdateTimer.Dispose();
            _resumeTimer.Stop(); _resumeTimer.Dispose();
            _toastTimer.Stop(); _toastTimer.Dispose();
            StopEffect(); _audio.Dispose();
            if (_restoreOnExit && !_skipRestoreForUpdate) _kb.RestoreInitial();
            _kb.Dispose(); _screenSampler.Dispose();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        private const string MutexName = @"Local\ClevoKeyboardStudio_SingleInstance";
        private const string ActivateEventName = @"Local\ClevoKeyboardStudio_Activate_Event";
        private const int ASFW_ANY = -1;

        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool AllowSetForegroundWindow(int dwProcessId);

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try { AllowSetForegroundWindow(ASFW_ANY); } catch { }
                    try { using (var ev = EventWaitHandle.OpenExisting(ActivateEventName)) ev.Set(); } catch { }
                    return;
                }

                bool evCreated;
                using (var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName, out evCreated))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    var form = new MainForm();
                    form.AttachSingleInstanceEvent(activateEvent);
                    Application.Run(form);
                }
                GC.KeepAlive(mutex);
            }
        }
    }
}
