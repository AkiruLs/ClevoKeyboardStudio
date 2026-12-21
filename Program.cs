using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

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

    internal sealed class MainForm : Form
    {
        private const int MaxGradientColors = 16;
        private const int Pad = 20;
        private const int ContentW = 680;
        private const int InnerX = 18;
        private const int InnerW = ContentW - InnerX * 2;
        // Unified studio alignment grid across every card
        private const int LabelW = 122;
        private const int CtrlX = InnerX + 128;
        private const int ValW = 54;
        private const int ValX = ContentW - InnerX - ValW;
        private const int FullSliderW = ValX - CtrlX - 8;

        private readonly KeyboardController _kb = new KeyboardController();
        private readonly AudioSpectrumMonitor _audio = new AudioSpectrumMonitor();
        private readonly Timer _effectTimer = new Timer();
        private readonly NotifyIcon _trayIcon;
        private readonly ToolTip _toolTip = new ToolTip();
        private readonly string _settingsPath;
        private bool _suppressEvents = false;

        // Chrome
        private Panel _headerBar;
        private Panel _liveStrip;
        private Panel _workspace;
        private Panel _footerRow;
        private StudioButton _btnLang, _btnSettingsDir, _btnReset;
        private StudioToggle _tglRestoreOnExit;
        private Label _lblStatus;

        // Tray menu items
        private ToolStripMenuItem _miOpen, _miResetExit, _miExit;

        // Section panels
        private Panel _secMode, _secTune, _secPress, _secAudio;

        // Section 1: Mode, Palette & Screen Capture
        private Label _lblModeHeading;
        private StudioSegmented _segMode;
        private StudioButton _btnPickMainColor;
        private Label _lblPaletteTitle;
        private StudioButton _btnAddColor;
        private FlowLayoutPanel _flpColors;
        private Label _lblAmbiModeTitle, _lblAmbiZoneTitle, _lblAmbiRectInfo;
        private StudioSegmented _segAmbiMode, _segAmbiZone;
        private StudioButton _btnSelectRegion;

        // Section 2: Brightness & Motion
        private Label _lblTuneHeading;
        private StudioSlider _sldBrightness, _sldMaxBright, _sldMinBright, _sldSpeed, _sldSmooth;
        private Label _lblBrightnessTitle, _lblBrightnessVal;
        private Label _lblMaxBrightTitle, _lblMaxBrightVal;
        private Label _lblMinBrightTitle, _lblMinBrightVal;
        private Label _lblSpeedTitle, _lblSpeedVal;
        private Label _lblSmoothTitle, _lblSmoothVal;
        private StudioButton _btnPauseResume, _btnSpeedMinus, _btnSpeedPlus;
        private Panel _divTuneMotion;

        // Section 3: Press reaction (collapsible)
        private Label _lblPressHeading;
        private StudioToggle _tglPressKb, _tglPressMouse, _tglPressHold;
        private StudioSlider _sldAttack, _sldDecay, _sldPressMinBright;
        private Label _lblAttackTitle, _lblAttackVal, _lblDecayTitle, _lblDecayVal;
        private Label _lblPressMinTitle, _lblPressMinVal;
        private Label _lblPressColorTitle;
        private StudioSegmented _segPressColorMode;
        private Panel _pnlNextPressColor;
        private StudioButton _btnStepPressColor;

        // Section 4: Audio equalizer (collapsible)
        private Label _lblAudioHeading;
        private StudioToggle _tglAudio;
        private StudioSegmented _segEqPreset;
        private StudioSlider _sldAudioGain, _sldAudioMinBright;
        private Label _lblAudioGainTitle, _lblAudioGainVal, _lblAudioStatus;
        private Label _lblAudioMinTitle, _lblAudioMinVal;
        private EqualizerCurveControl _eqControl;

        // State
        private EffectMode _activeMode = EffectMode.Static;
        private readonly List<Color> _gradientColors = new List<Color>();
        private Color _staticColor = Color.FromArgb(0, 127, 200);
        private Color _currentRenderedColor = Color.FromArgb(0, 127, 200);
        private double _phase = 0.0;
        private double _fineSpeedPct = 35.0;
        private int _smoothPct = 20;
        private int _maxBrightPct = 100;
        private int _minBrightPct = 0;
        private bool _isPaused = false;

        // Screen sampling state
        private int _ambiColorMode = 0; // 0 = Dominant, 1 = Average
        private int _ambiZone = 0;      // 0 = Full, 1 = Bottom 33%, 2 = Custom region
        private RectangleF _ambiCustomNorm = new RectangleF(0.0f, 0.66f, 1.0f, 0.34f);

        // Press state
        private bool _pressKb = false;
        private bool _pressMouse = false;
        private bool _pressHold = false;
        private int _pressAttackPct = 10;
        private int _pressDecayPct = 42;
        private int _pressMinBrightPct = 0;
        private int _pressColorMode = 0;
        private int _pressColorIndex = 0;
        private readonly Random _rng = new Random();
        private double _lastRandomHue = -100.0;
        private Color _nextRandomColor = Color.FromArgb(255, 64, 128);
        private Color _activePressColor = Color.FromArgb(56, 163, 241);
        private double _pressLevel = 0.0;
        private double _pressTarget = 0.0;

        // Audio state
        private bool _overlayAudio = false;
        private int _audioGainPct = 200;
        private int _audioMinBrightPct = 0;
        private double _audioLevel = 0.0;
        private readonly float[] _eqBandsLive = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _eqWeightsLoaded = new float[AudioSpectrumMonitor.BandCount];
        private DateTime _lastTick = DateTime.UtcNow;

        // Ambilight buffers
        private double _ambiR = 0, _ambiG = 127, _ambiB = 200;
        private Bitmap _ambiSmall;
        private readonly byte[] _ambiPixelBuf = new byte[32 * 4 * 18];
        private readonly int[] _histCount = new int[4096];
        private readonly int[] _histSumR = new int[4096];
        private readonly int[] _histSumG = new int[4096];
        private readonly int[] _histSumB = new int[4096];

        public MainForm()
        {
            Loc.IsEn = !string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ru", StringComparison.OrdinalIgnoreCase);

            Text = "Clevo Keyboard Studio";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Pad * 2 + ContentW, 460);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BackColor = StudioTheme.Bg;
            ForeColor = StudioTheme.TextPrimary;
            Font = StudioTheme.BodyFont;

            for (int i = 0; i < _eqWeightsLoaded.Length; i++) _eqWeightsLoaded[i] = 1.0f;
            _settingsPath = ResolveSettingsPath("ClevoKeyboardStudio");

            _kb.Initialize();
            if (_kb.IsAvailable) _staticColor = _kb.InitialColor;
            _currentRenderedColor = _staticColor;
            _activePressColor = _staticColor;

            _gradientColors.Add(_staticColor);
            _gradientColors.Add(Color.FromArgb(245, 72, 108));
            _gradientColors.Add(Color.FromArgb(56, 210, 178));

            LoadSettings();
            _nextRandomColor = PickNextRandomColor();
            BuildUi();

            var trayMenu = new ContextMenuStrip();
            _miOpen = new ToolStripMenuItem("", null, (s, e) => ShowFromTray());
            _miResetExit = new ToolStripMenuItem("", null, (s, e) =>
            {
                StopEffect();
                _kb.RestoreInitial();
                Close();
            });
            _miExit = new ToolStripMenuItem("", null, (s, e) => Close());
            trayMenu.Items.AddRange(new ToolStripItem[] { _miOpen, _miResetExit, _miExit });

            _trayIcon = new NotifyIcon
            {
                Text = "Clevo Keyboard Studio",
                Icon = this.Icon ?? SystemIcons.Application,
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ShowFromTray();

            _effectTimer.Interval = 50;
            _effectTimer.Tick += EffectTimer_Tick;

            RebuildColorChips();
            ApplyLanguage();
            UpdateLiveAccentStrip(_staticColor);
            ReflowLayout();
        }

        private void BuildUi()
        {
            _headerBar = new BufferedPanel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 52),
                BackColor = Color.FromArgb(14, 16, 20)
            };

            _headerBar.Controls.Add(new Label
            {
                Text = "Clevo Keyboard Studio",
                Location = new Point(Pad, 11),
                Size = new Size(280, 30),
                Font = StudioTheme.WordmarkFont,
                ForeColor = StudioTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            });

            _btnLang = new StudioButton
            {
                Text = Loc.IsEn ? "RU" : "EN",
                Location = new Point(ClientSize.Width - Pad - 270, 11),
                Size = new Size(42, 30),
                Subtle = true,
                Font = StudioTheme.SmallFont
            };
            _btnLang.Click += (s, e) =>
            {
                Loc.IsEn = !Loc.IsEn;
                ApplyLanguage();
                SaveSettings();
                ReflowLayout();
            };

            _btnSettingsDir = new StudioButton
            {
                Text = "",
                Location = new Point(ClientSize.Width - Pad - 224, 11),
                Size = new Size(124, 30),
                Subtle = true
            };
            _toolTip.SetToolTip(_btnSettingsDir, _settingsPath);
            _btnSettingsDir.Click += (s, e) => OpenSettingsFolder();

            _btnReset = new StudioButton
            {
                Text = "",
                Location = new Point(ClientSize.Width - Pad - 94, 11),
                Size = new Size(94, 30),
                Subtle = true
            };
            _btnReset.Click += (s, e) =>
            {
                _suppressEvents = true;
                _tglPressKb.Checked = false;
                _tglPressMouse.Checked = false;
                _tglAudio.Checked = false;
                _pressKb = false;
                _pressMouse = false;
                _overlayAudio = false;
                _audio.Stop();
                _eqControl.ClearSpectrum();
                _suppressEvents = false;

                StopEffect();
                _kb.RestoreInitial();
                if (_kb.IsAvailable)
                {
                    _staticColor = _kb.InitialColor;
                    _btnPickMainColor.CustomFill = _staticColor;
                    _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor);
                    _btnPickMainColor.Invalidate();
                }
                UpdateAudioStatusText();
                UpdateLiveAccentStrip(_staticColor);
                ReflowLayout();
            };

            _headerBar.Controls.AddRange(new Control[] { _btnLang, _btnSettingsDir, _btnReset });
            Controls.Add(_headerBar);

            _liveStrip = new Panel { Location = new Point(0, 52), Size = new Size(ClientSize.Width, 2), BackColor = _staticColor };
            Controls.Add(_liveStrip);

            _workspace = new Panel { Location = new Point(Pad, 64), Size = new Size(ContentW, 350), BackColor = StudioTheme.Bg };
            BuildModeSection();
            BuildTuneSection();
            BuildPressSection();
            BuildAudioSection();
            BuildFooter();

            _workspace.Controls.AddRange(new Control[] { _secMode, _secTune, _secPress, _secAudio, _footerRow });
            Controls.Add(_workspace);
        }

        private Panel MakeSurface()
        {
            var pnl = new BufferedPanel { Location = new Point(0, 0), Size = new Size(ContentW, 56), BackColor = StudioTheme.Surface };
            pnl.Paint += (s, e) =>
            {
                using (var pen = new Pen(StudioTheme.Hairline, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };
            return pnl;
        }

        private void BuildModeSection()
        {
            _secMode = MakeSurface();
            _lblModeHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(220, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };

            _btnPickMainColor = new StudioButton
            {
                Text = ColorUtils.ToHex(_staticColor),
                Location = new Point(ContentW - InnerX - 132, 12),
                Size = new Size(132, 28),
                CustomFill = _staticColor,
                CornerRadius = 6
            };
            _btnPickMainColor.Click += (s, e) =>
            {
                bool wasRunning = _effectTimer.Enabled;
                _effectTimer.Stop();
                Color? picked = OpenLivePicker(_staticColor, Loc.T("Основной цвет", "Primary color"));
                if (picked.HasValue)
                {
                    _staticColor = picked.Value;
                    _btnPickMainColor.CustomFill = _staticColor;
                    _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor);
                    _btnPickMainColor.Invalidate();
                    UpdateLiveAccentStrip(ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct));
                    if (_gradientColors.Count > 0) { _gradientColors[0] = _staticColor; RebuildColorChips(); }
                    if (_activeMode == EffectMode.Static) SetMode(EffectMode.Static, applyImmediately: true);
                }
                if (wasRunning) EnsureTimerState();
            };

            _segMode = new StudioSegmented
            {
                Location = new Point(InnerX, 50),
                Size = new Size(InnerW, 34),
                Items = new[] { "", "", "", "", "" },
                SelectedIndex = (int)_activeMode
            };
            _segMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                SetMode((EffectMode)_segMode.SelectedIndex, applyImmediately: true);
                ReflowLayout();
            };

            // Palette row (aligned to unified CtrlX rail)
            _lblPaletteTitle = new Label { Location = new Point(InnerX, 100), Size = new Size(LabelW, 28), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _btnAddColor = new StudioButton { Location = new Point(CtrlX, 100), Size = new Size(76, 28), CornerRadius = 6 };
            _btnAddColor.Click += (s, e) =>
            {
                if (_gradientColors.Count >= MaxGradientColors) return;
                Color next = ColorUtils.HsvToColor((_gradientColors.Count * 58) % 360, 0.9, 1.0);
                bool wasRunning = _effectTimer.Enabled;
                _effectTimer.Stop();
                Color? picked = OpenLivePicker(next, Loc.T("Новый цвет", "New color"));
                if (picked.HasValue) { _gradientColors.Add(picked.Value); RebuildColorChips(); UpdatePressColorUi(); }
                if (wasRunning) EnsureTimerState();
            };
            _flpColors = new FlowLayoutPanel
            {
                Location = new Point(CtrlX + 84, 98),
                Size = new Size(InnerW - 128 - 84, 32),
                BackColor = Color.Transparent,
                WrapContents = false,
                AutoScroll = true
            };

            // Screen sampling options (contextual — Screen mode only!)
            _lblAmbiModeTitle = new Label { Location = new Point(InnerX, 100), Size = new Size(LabelW, 28), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _segAmbiMode = new StudioSegmented
            {
                Location = new Point(CtrlX, 99),
                Size = new Size(InnerW - 128, 30),
                Items = new[] { "", "" },
                SelectedIndex = _ambiColorMode
            };
            _segAmbiMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _ambiColorMode = _segAmbiMode.SelectedIndex;
                SaveSettings();
            };

            _lblAmbiZoneTitle = new Label { Location = new Point(InnerX, 138), Size = new Size(LabelW, 28), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _segAmbiZone = new StudioSegmented
            {
                Location = new Point(CtrlX, 137),
                Size = new Size(320, 30),
                Items = new[] { "", "", "" },
                SelectedIndex = _ambiZone
            };
            _segAmbiZone.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _ambiZone = _segAmbiZone.SelectedIndex;
                SaveSettings();
                UpdateAmbiRegionUi();
                ReflowLayout();
            };

            _btnSelectRegion = new StudioButton { Location = new Point(CtrlX + 328, 138), Size = new Size(92, 28), CornerRadius = 6, Font = StudioTheme.SmallFont };
            _btnSelectRegion.Click += (s, e) => OpenRegionSelector();

            _lblAmbiRectInfo = new Label
            {
                Location = new Point(CtrlX + 426, 138),
                Size = new Size(ContentW - InnerX - (CtrlX + 426), 28),
                ForeColor = StudioTheme.TextDim,
                Font = StudioTheme.SmallFont,
                TextAlign = ContentAlignment.MiddleRight
            };

            _secMode.Controls.AddRange(new Control[]
            {
                _lblModeHeading, _btnPickMainColor, _segMode,
                _lblPaletteTitle, _btnAddColor, _flpColors,
                _lblAmbiModeTitle, _segAmbiMode,
                _lblAmbiZoneTitle, _segAmbiZone, _btnSelectRegion, _lblAmbiRectInfo
            });
        }

        private void BuildTuneSection()
        {
            _secTune = MakeSurface();
            _suppressEvents = true;

            _lblTuneHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(220, 22), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _secTune.Controls.Add(_lblTuneHeading);

            int brInit = _kb.IsAvailable ? _kb.InitialBrightnessLevel : 4;
            _lblBrightnessTitle = MakeRowLabel(_secTune, 42);
            _sldBrightness = new StudioSlider { Location = new Point(CtrlX, 41), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 4, Value = brInit };
            _lblBrightnessVal = MakeRowValue(_secTune, 42, (brInit * 25) + "%");
            _sldBrightness.ValueChanged += (s, e) =>
            {
                _lblBrightnessVal.Text = (_sldBrightness.Value * 25) + "%";
                if (!_suppressEvents) _kb.SetBrightnessLevel(_sldBrightness.Value);
            };

            _lblMaxBrightTitle = MakeRowLabel(_secTune, 70);
            _sldMaxBright = new StudioSlider { Location = new Point(CtrlX, 69), Size = new Size(FullSliderW, 24), Minimum = 10, Maximum = 100, Value = _maxBrightPct };
            _lblMaxBrightVal = MakeRowValue(_secTune, 70, _maxBrightPct + "%");
            _sldMaxBright.ValueChanged += (s, e) =>
            {
                _maxBrightPct = _sldMaxBright.Value;
                _lblMaxBrightVal.Text = _maxBrightPct + "%";
                if (!_suppressEvents)
                {
                    if (_activeMode == EffectMode.Static && !AnyReactiveOverlay())
                        ApplyFinalColor(_staticColor);
                    SaveSettings();
                }
            };

            _divTuneMotion = new Panel { Location = new Point(InnerX, 100), Size = new Size(InnerW, 1), BackColor = StudioTheme.Hairline };

            _lblMinBrightTitle = MakeRowLabel(_secTune, 126);
            _sldMinBright = new StudioSlider { Location = new Point(CtrlX, 125), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _minBrightPct };
            _lblMinBrightVal = MakeRowValue(_secTune, 126, _minBrightPct + "%");
            _sldMinBright.ValueChanged += (s, e) =>
            {
                _minBrightPct = _sldMinBright.Value;
                _lblMinBrightVal.Text = _minBrightPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            _lblSpeedTitle = MakeRowLabel(_secTune, 158);
            _sldSpeed = new StudioSlider { Location = new Point(CtrlX, 157), Size = new Size(FullSliderW - 170, 24), Minimum = 1, Maximum = 100, Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct))) };
            _lblSpeedVal = new Label { Text = FormatSpeed(_fineSpeedPct), Location = new Point(CtrlX + FullSliderW - 166, 158), Size = new Size(46, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _btnSpeedMinus = new StudioButton { Text = "−0.5", Location = new Point(ValX - 114, 156), Size = new Size(44, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _btnPauseResume = new StudioButton { Text = "", Location = new Point(ValX - 64, 156), Size = new Size(64, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _btnSpeedPlus = new StudioButton { Text = "+0.5", Location = new Point(ValX + 6, 156), Size = new Size(48, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };

            _sldSpeed.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _fineSpeedPct = _sldSpeed.Value;
                _lblSpeedVal.Text = FormatSpeed(_fineSpeedPct);
                SaveSettings();
            };
            _btnSpeedMinus.Click += (s, e) => NudgeFineSpeed(-0.5);
            _btnSpeedPlus.Click += (s, e) => NudgeFineSpeed(0.5);
            _btnPauseResume.Click += (s, e) => TogglePause();

            _lblSmoothTitle = MakeRowLabel(_secTune, 190);
            _sldSmooth = new StudioSlider { Location = new Point(CtrlX, 189), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _smoothPct };
            _lblSmoothVal = MakeRowValue(_secTune, 190, _smoothPct + "%");
            _sldSmooth.ValueChanged += (s, e) =>
            {
                _smoothPct = _sldSmooth.Value;
                _lblSmoothVal.Text = _smoothPct + "%";
                if (!_suppressEvents)
                {
                    if (_effectTimer.Enabled && _activeMode != EffectMode.Ambilight && !AnyReactiveOverlay())
                        _effectTimer.Interval = GetAnimIntervalMs();
                    SaveSettings();
                }
            };

            _secTune.Controls.AddRange(new Control[]
            {
                _sldBrightness, _lblBrightnessVal,
                _sldMaxBright, _lblMaxBrightVal,
                _divTuneMotion,
                _sldMinBright, _lblMinBrightVal,
                _sldSpeed, _lblSpeedVal, _btnSpeedMinus, _btnPauseResume, _btnSpeedPlus,
                _sldSmooth, _lblSmoothVal
            });
            _suppressEvents = false;
        }

        private void BuildPressSection()
        {
            _secPress = MakeSurface();
            _lblPressHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(220, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, UseMnemonic = false };
            _secPress.Controls.Add(_lblPressHeading);

            _tglPressKb = new StudioToggle { Location = new Point(ContentW - InnerX - 246, 13), Size = new Size(118, 26), Checked = _pressKb };
            _tglPressMouse = new StudioToggle { Location = new Point(ContentW - InnerX - 116, 13), Size = new Size(116, 26), Checked = _pressMouse };
            _tglPressKb.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _pressKb = _tglPressKb.Checked;
                SaveSettings();
                EnsureTimerState();
                ReflowLayout();
            };
            _tglPressMouse.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _pressMouse = _tglPressMouse.Checked;
                SaveSettings();
                EnsureTimerState();
                ReflowLayout();
            };

            _lblAttackTitle = MakeRowLabel(_secPress, 46);
            _sldAttack = new StudioSlider { Location = new Point(CtrlX, 45), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _pressAttackPct };
            _lblAttackVal = MakeRowValue(_secPress, 46, FormatAttackLabel(_pressAttackPct));
            _sldAttack.ValueChanged += (s, e) =>
            {
                _pressAttackPct = _sldAttack.Value;
                _lblAttackVal.Text = FormatAttackLabel(_pressAttackPct);
                if (!_suppressEvents) SaveSettings();
            };

            _lblDecayTitle = MakeRowLabel(_secPress, 74);
            _sldDecay = new StudioSlider { Location = new Point(CtrlX, 73), Size = new Size(FullSliderW, 24), Minimum = 5, Maximum = 100, Value = _pressDecayPct };
            _lblDecayVal = MakeRowValue(_secPress, 74, FormatDecayLabel(_pressDecayPct));
            _sldDecay.ValueChanged += (s, e) =>
            {
                _pressDecayPct = _sldDecay.Value;
                _lblDecayVal.Text = FormatDecayLabel(_pressDecayPct);
                if (!_suppressEvents) SaveSettings();
            };

            _lblPressMinTitle = MakeRowLabel(_secPress, 102);
            _sldPressMinBright = new StudioSlider { Location = new Point(CtrlX, 101), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _pressMinBrightPct };
            _lblPressMinVal = MakeRowValue(_secPress, 102, _pressMinBrightPct + "%");
            _sldPressMinBright.ValueChanged += (s, e) =>
            {
                _pressMinBrightPct = _sldPressMinBright.Value;
                _lblPressMinVal.Text = _pressMinBrightPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            _tglPressHold = new StudioToggle { Location = new Point(CtrlX, 130), Size = new Size(340, 24), Checked = _pressHold };
            _tglPressHold.CheckedChanged += (s, e) =>
            {
                _pressHold = _tglPressHold.Checked;
                if (!_suppressEvents) SaveSettings();
            };

            _lblPressColorTitle = MakeRowLabel(_secPress, 160, 28);
            _segPressColorMode = new StudioSegmented
            {
                Location = new Point(CtrlX, 159),
                Size = new Size(InnerW - 128 - 124, 28),
                Items = new[] { "", "", "" },
                SelectedIndex = _pressColorMode
            };
            _segPressColorMode.SelectedIndexChanged += (s, e) =>
            {
                _pressColorMode = _segPressColorMode.SelectedIndex;
                _pressColorIndex = 0;
                if (_pressColorMode == 2) _nextRandomColor = PickNextRandomColor();
                UpdatePressColorUi();
                SaveSettings();
                ReflowLayout();
            };

            _pnlNextPressColor = new Panel { Location = new Point(ContentW - InnerX - 114, 163), Size = new Size(22, 22), BackColor = StudioTheme.Accent };
            _pnlNextPressColor.Paint += (s, e) =>
            {
                using (var pen = new Pen(StudioTheme.HairlineStrong, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, _pnlNextPressColor.Width - 1, _pnlNextPressColor.Height - 1);
            };
            _btnStepPressColor = new StudioButton { Location = new Point(ContentW - InnerX - 84, 159), Size = new Size(84, 28), Font = StudioTheme.SmallFont, CornerRadius = 6 };
            _btnStepPressColor.Click += (s, e) => AdvancePressColor(triggerFlash: true);

            _secPress.Controls.AddRange(new Control[]
            {
                _tglPressKb, _tglPressMouse,
                _sldAttack, _lblAttackVal,
                _sldDecay, _lblDecayVal,
                _sldPressMinBright, _lblPressMinVal,
                _tglPressHold,
                _segPressColorMode, _pnlNextPressColor, _btnStepPressColor
            });
        }

        private void BuildAudioSection()
        {
            _secAudio = MakeSurface();
            _lblAudioHeading = new Label { Location = new Point(InnerX, 14), Size = new Size(200, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary };
            _secAudio.Controls.Add(_lblAudioHeading);

            _tglAudio = new StudioToggle { Location = new Point(ContentW - InnerX - 84, 13), Size = new Size(84, 26), Checked = _overlayAudio };
            _tglAudio.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _overlayAudio = _tglAudio.Checked;
                if (_overlayAudio) _audio.Start();
                else { _audio.Stop(); _eqControl.ClearSpectrum(); }
                UpdateAudioStatusText();
                EnsureTimerState();
                ReflowLayout();
            };

            _segEqPreset = new StudioSegmented { Location = new Point(InnerX, 44), Size = new Size(280, 26), Items = new[] { "", "", "", "" }, SelectedIndex = 0 };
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
            _lblAudioStatus = new Label { Location = new Point(ContentW - InnerX - 190, 47), Size = new Size(190, 20), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };

            _lblAudioGainTitle = MakeRowLabel(_secAudio, 76);
            _sldAudioGain = new StudioSlider { Location = new Point(CtrlX, 75), Size = new Size(FullSliderW, 24), Minimum = 100, Maximum = 400, Value = _audioGainPct };
            _lblAudioGainVal = MakeRowValue(_secAudio, 76, _audioGainPct + "%");
            _sldAudioGain.ValueChanged += (s, e) =>
            {
                _audioGainPct = _sldAudioGain.Value;
                _lblAudioGainVal.Text = _audioGainPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            _lblAudioMinTitle = MakeRowLabel(_secAudio, 104);
            _sldAudioMinBright = new StudioSlider { Location = new Point(CtrlX, 103), Size = new Size(FullSliderW, 24), Minimum = 0, Maximum = 100, Value = _audioMinBrightPct };
            _lblAudioMinVal = MakeRowValue(_secAudio, 104, _audioMinBrightPct + "%");
            _sldAudioMinBright.ValueChanged += (s, e) =>
            {
                _audioMinBrightPct = _sldAudioMinBright.Value;
                _lblAudioMinVal.Text = _audioMinBrightPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            _eqControl = new EqualizerCurveControl { Location = new Point(InnerX, 132), Size = new Size(InnerW, 130) };
            _eqControl.SetWeights(_eqWeightsLoaded, false);
            _eqControl.CurveChanged += (s, e) => SaveSettings();

            _secAudio.Controls.AddRange(new Control[]
            {
                _tglAudio, _segEqPreset, _lblAudioStatus,
                _sldAudioGain, _lblAudioGainVal,
                _sldAudioMinBright, _lblAudioMinVal,
                _eqControl
            });
        }

        private Label MakeRowLabel(Control parent, int y, int h = 22)
        {
            var lbl = new Label { Location = new Point(InnerX, y), Size = new Size(LabelW, h), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private Label MakeRowValue(Control parent, int y, string text)
        {
            return new Label { Text = text, Location = new Point(ValX, y), Size = new Size(ValW, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
        }

        private void BuildFooter()
        {
            _footerRow = new Panel { Location = new Point(0, 0), Size = new Size(ContentW, 28), BackColor = StudioTheme.Bg };
            _tglRestoreOnExit = new StudioToggle { Location = new Point(0, 1), Size = new Size(340, 26), Checked = true };
            _lblStatus = new Label { Location = new Point(ContentW - 260, 4), Size = new Size(260, 20), ForeColor = _kb.IsAvailable ? StudioTheme.TextDim : StudioTheme.Danger, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _footerRow.Controls.Add(_tglRestoreOnExit);
            _footerRow.Controls.Add(_lblStatus);
        }

        private void OpenRegionSelector()
        {
            bool wasTop = TopMost;
            Hide();
            Application.DoEvents();
            System.Threading.Thread.Sleep(120);
            try
            {
                using (var sel = new ScreenRegionSelectorForm(_ambiCustomNorm))
                {
                    if (sel.ShowDialog() == DialogResult.OK)
                    {
                        _ambiCustomNorm = sel.SelectedNormalized;
                        _ambiZone = 2;
                        _suppressEvents = true;
                        _segAmbiZone.SelectedIndex = 2;
                        _suppressEvents = false;
                        SaveSettings();
                    }
                }
            }
            finally
            {
                Show();
                TopMost = wasTop;
                Activate();
                UpdateAmbiRegionUi();
                ReflowLayout();
            }
        }

        private void UpdateAmbiRegionUi()
        {
            if (_btnSelectRegion == null || _lblAmbiRectInfo == null) return;
            bool isCustom = (_activeMode == EffectMode.Ambilight && _ambiZone == 2);
            _btnSelectRegion.Visible = isCustom;
            _lblAmbiRectInfo.Visible = isCustom;
            if (isCustom)
            {
                Rectangle sb = Screen.PrimaryScreen.Bounds;
                int w = Math.Max(16, (int)Math.Round(_ambiCustomNorm.Width * sb.Width));
                int h = Math.Max(16, (int)Math.Round(_ambiCustomNorm.Height * sb.Height));
                _lblAmbiRectInfo.Text = w + "×" + h;
                _segAmbiZone.Width = 320;
            }
            else
            {
                _segAmbiZone.Width = InnerW - 128;
            }
        }

        private void ApplyLanguage()
        {
            _btnLang.Text = Loc.IsEn ? "RU" : "EN";
            _btnSettingsDir.Text = Loc.T("Папка настроек", "Settings folder");
            _btnReset.Text = Loc.T("Сбросить", "Reset");
            _toolTip.SetToolTip(_btnLang, Loc.T("Switch to English", "Переключить на русский"));
            _toolTip.SetToolTip(_btnSettingsDir, _settingsPath);

            _miOpen.Text = Loc.T("Открыть", "Open");
            _miResetExit.Text = Loc.T("Сбросить и выйти", "Reset and exit");
            _miExit.Text = Loc.T("Выход", "Exit");

            _lblModeHeading.Text = Loc.T("Режим подсветки", "Lighting mode");
            _segMode.Items = Loc.IsEn
                ? new[] { "Static", "Rainbow", "Gradient", "Breathing", "Screen" }
                : new[] { "Один цвет", "Радуга", "Переливание", "Дыхание", "Экран" };
            _lblPaletteTitle.Text = Loc.T("Палитра", "Palette");
            _btnAddColor.Text = Loc.T("+ Цвет", "+ Color");

            _lblAmbiModeTitle.Text = Loc.T("Метод цвета", "Color sampling");
            _segAmbiMode.Items = Loc.IsEn ? new[] { "Dominant", "Average" } : new[] { "Преобладающий", "Общий" };
            _lblAmbiZoneTitle.Text = Loc.T("Область экрана", "Screen region");
            _segAmbiZone.Items = Loc.IsEn ? new[] { "Full screen", "Bottom", "Region" } : new[] { "Весь экран", "Низ экрана", "Область" };
            _btnSelectRegion.Text = Loc.T("Выбрать", "Select");

            _lblTuneHeading.Text = Loc.T("Яркость", "Brightness");
            _lblBrightnessTitle.Text = Loc.T("Уровень", "Level");
            _lblMaxBrightTitle.Text = Loc.T("Макс. яркость", "Max brightness");
            _lblMinBrightTitle.Text = Loc.T("Мин. яркость", "Min brightness");
            _lblSpeedTitle.Text = Loc.T("Скорость", "Speed");
            _lblSmoothTitle.Text = Loc.T("Плавность", "Smoothness");

            _lblPressHeading.Text = Loc.T("Реакция на нажатия", "Key & click reaction");
            _tglPressKb.Text = Loc.T("Клавиши", "Keyboard");
            _tglPressMouse.Text = Loc.T("Мышь", "Mouse");
            _lblAttackTitle.Text = Loc.T("Появление", "Attack");
            _lblDecayTitle.Text = Loc.T("Угасание", "Decay");
            _lblPressMinTitle.Text = Loc.T("Мин. яркость", "Min brightness");
            _lblAttackVal.Text = FormatAttackLabel(_pressAttackPct);
            _lblDecayVal.Text = FormatDecayLabel(_pressDecayPct);
            _tglPressHold.Text = Loc.T("Не угасать, пока клавиша зажата", "Stay lit while key is held");
            _lblPressColorTitle.Text = Loc.T("Цвет вспышки", "Flash color");
            _segPressColorMode.Items = Loc.IsEn ? new[] { "Mode color", "Custom", "Random" } : new[] { "Цвет режима", "Свои цвета", "Случайно" };

            _lblAudioHeading.Text = Loc.T("Звук и эквалайзер", "Audio equalizer");
            _tglAudio.Text = Loc.T("Вкл.", "On");
            _segEqPreset.Items = Loc.IsEn ? new[] { "Flat", "Bass", "Vocal", "Treble" } : new[] { "Ровный", "Басы", "Вокал", "Верха" };
            _lblAudioGainTitle.Text = Loc.T("Чувствительность", "Sensitivity");
            _lblAudioMinTitle.Text = Loc.T("Мин. яркость", "Min brightness");

            _tglRestoreOnExit.Text = Loc.T("Вернуть исходную подсветку при выходе", "Restore original backlight on exit");
            _lblStatus.Text = _kb.IsAvailable
                ? Loc.T("Контроллер Clevo RGB готов", "Clevo RGB controller ready")
                : Loc.T("Контроллер Clevo не найден", "Clevo controller not found");

            UpdatePauseButtonUi();
            UpdatePressColorUi();
            UpdateAudioStatusText();
            UpdateAmbiRegionUi();
            Invalidate(true);
        }

        private void ReflowLayout()
        {
            if (_secMode == null || _secTune == null || _secPress == null || _secAudio == null || _footerRow == null) return;

            bool pressOn = _pressKb || _pressMouse;
            bool isScreen = (_activeMode == EffectMode.Ambilight);
            bool showMainColor = (_activeMode == EffectMode.Static || _activeMode == EffectMode.Breathing);
            bool showPalette = (_activeMode == EffectMode.Gradient || _activeMode == EffectMode.Breathing || (pressOn && _pressColorMode == 1));
            bool showMinBright = (_activeMode == EffectMode.Ambilight || _activeMode == EffectMode.Breathing);
            bool showSpeed = (_activeMode == EffectMode.Rainbow || _activeMode == EffectMode.Gradient || _activeMode == EffectMode.Breathing);
            bool showSmooth = (_activeMode != EffectMode.Static);

            int y = 0;

            // Section 1: Mode + contextual Palette + contextual Screen Sampling
            _btnPickMainColor.Visible = showMainColor;
            int my = 92;

            _lblPaletteTitle.Visible = showPalette;
            _btnAddColor.Visible = showPalette;
            _flpColors.Visible = showPalette;
            if (showPalette)
            {
                _lblPaletteTitle.Top = my;
                _btnAddColor.Top = my;
                _flpColors.Top = my - 2;
                my += 36;
            }

            _lblAmbiModeTitle.Visible = isScreen;
            _segAmbiMode.Visible = isScreen;
            _lblAmbiZoneTitle.Visible = isScreen;
            _segAmbiZone.Visible = isScreen;
            if (isScreen)
            {
                _lblAmbiModeTitle.Top = my;
                _segAmbiMode.Top = my - 1;
                my += 34;
                _lblAmbiZoneTitle.Top = my;
                _segAmbiZone.Top = my - 1;
                _btnSelectRegion.Top = my;
                _lblAmbiRectInfo.Top = my;
                my += 34;
            }
            UpdateAmbiRegionUi();

            _secMode.Location = new Point(0, y);
            _secMode.Height = (my > 92) ? (my + 8) : 94;
            y += _secMode.Height + 9;

            // Section 2: Brightness (unified aligned rows!)
            bool anyMotion = showMinBright || showSpeed || showSmooth;
            _divTuneMotion.Visible = anyMotion;
            int ty = 110;

            _lblMinBrightTitle.Visible = showMinBright; _sldMinBright.Visible = showMinBright; _lblMinBrightVal.Visible = showMinBright;
            if (showMinBright) { _lblMinBrightTitle.Top = ty + 1; _sldMinBright.Top = ty; _lblMinBrightVal.Top = ty + 1; ty += 28; }

            _lblSpeedTitle.Visible = showSpeed; _sldSpeed.Visible = showSpeed; _lblSpeedVal.Visible = showSpeed;
            _btnSpeedMinus.Visible = showSpeed; _btnPauseResume.Visible = showSpeed; _btnSpeedPlus.Visible = showSpeed;
            if (showSpeed)
            {
                _lblSpeedTitle.Top = ty + 1; _sldSpeed.Top = ty; _lblSpeedVal.Top = ty + 1;
                _btnSpeedMinus.Top = ty; _btnPauseResume.Top = ty; _btnSpeedPlus.Top = ty;
                ty += 28;
            }

            _lblSmoothTitle.Visible = showSmooth; _sldSmooth.Visible = showSmooth; _lblSmoothVal.Visible = showSmooth;
            if (showSmooth) { _lblSmoothTitle.Top = ty + 1; _sldSmooth.Top = ty; _lblSmoothVal.Top = ty + 1; ty += 28; }

            _secTune.Location = new Point(0, y);
            _secTune.Height = anyMotion ? (ty + 9) : 102;
            y += _secTune.Height + 9;

            // Section 3: Press Reaction
            _lblAttackTitle.Visible = pressOn; _sldAttack.Visible = pressOn; _lblAttackVal.Visible = pressOn;
            _lblDecayTitle.Visible = pressOn; _sldDecay.Visible = pressOn; _lblDecayVal.Visible = pressOn;
            _lblPressMinTitle.Visible = pressOn; _sldPressMinBright.Visible = pressOn; _lblPressMinVal.Visible = pressOn;
            _tglPressHold.Visible = pressOn;
            _lblPressColorTitle.Visible = pressOn; _segPressColorMode.Visible = pressOn;
            UpdatePressColorUi();

            _secPress.Location = new Point(0, y);
            _secPress.Height = pressOn ? 198 : 48;
            y += _secPress.Height + 9;

            // Section 4: Audio Equalizer
            _segEqPreset.Visible = _overlayAudio; _lblAudioStatus.Visible = _overlayAudio;
            _lblAudioGainTitle.Visible = _overlayAudio; _sldAudioGain.Visible = _overlayAudio; _lblAudioGainVal.Visible = _overlayAudio;
            _lblAudioMinTitle.Visible = _overlayAudio; _sldAudioMinBright.Visible = _overlayAudio; _lblAudioMinVal.Visible = _overlayAudio;
            _eqControl.Visible = _overlayAudio;

            _secAudio.Location = new Point(0, y);
            _secAudio.Height = _overlayAudio ? 272 : 48;
            y += _secAudio.Height + 10;

            _footerRow.Location = new Point(0, y);
            y += _footerRow.Height;

            _workspace.Height = y;
            ClientSize = new Size(Pad * 2 + ContentW, _workspace.Top + y + 12);
            UpdatePauseButtonUi();
        }

        private bool AnyReactiveOverlay() { return _pressKb || _pressMouse || _overlayAudio; }

        private void ApplyFinalColor(Color unscaled)
        {
            Color final = ColorUtils.ApplyMaxBrightness(unscaled, _maxBrightPct);
            _currentRenderedColor = final;
            _kb.BeginSetAllColor(final);
            UpdateLiveAccentStrip(final);
        }

        private void SetMode(EffectMode mode, bool applyImmediately)
        {
            _activeMode = mode;
            _isPaused = false;
            UpdatePauseButtonUi();
            if (!applyImmediately) { StopEffect(); return; }

            if (mode == EffectMode.Static)
            {
                if (!AnyReactiveOverlay())
                {
                    _effectTimer.Stop();
                    Color final = ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct);
                    _currentRenderedColor = final;
                    _kb.BeginSetAllColor(final, true);
                    UpdateLiveAccentStrip(final);
                }
                else EnsureTimerState();
            }
            else EnsureTimerState();
        }

        private void EnsureTimerState()
        {
            bool needTimer = (_activeMode != EffectMode.Static) || AnyReactiveOverlay();
            if (needTimer && !_isPaused)
            {
                if (_activeMode == EffectMode.Ambilight) _effectTimer.Interval = 90;
                else if (AnyReactiveOverlay()) _effectTimer.Interval = 33;
                else _effectTimer.Interval = GetAnimIntervalMs();
                _lastTick = DateTime.UtcNow;
                _effectTimer.Start();
            }
            else
            {
                _effectTimer.Stop();
                if (_activeMode == EffectMode.Static && !AnyReactiveOverlay())
                {
                    Color final = ColorUtils.ApplyMaxBrightness(_staticColor, _maxBrightPct);
                    _currentRenderedColor = final;
                    _kb.BeginSetAllColor(final, true);
                    UpdateLiveAccentStrip(final);
                }
            }
        }

        private void StopEffect() { _effectTimer.Stop(); _isPaused = false; UpdatePauseButtonUi(); }

        private void TogglePause()
        {
            if (_activeMode == EffectMode.Static) return;
            if (_isPaused) { _isPaused = false; EnsureTimerState(); }
            else { _isPaused = true; _effectTimer.Stop(); }
            UpdatePauseButtonUi();
        }

        private void UpdatePauseButtonUi()
        {
            if (_btnPauseResume == null) return;
            bool isAnim = (_activeMode != EffectMode.Static && _activeMode != EffectMode.Ambilight);
            _btnPauseResume.Enabled = isAnim;
            _btnPauseResume.Text = _isPaused ? Loc.T("Пуск", "Play") : Loc.T("Пауза", "Pause");
            _btnPauseResume.Primary = _isPaused;
            _btnPauseResume.Invalidate();
        }

        private void NudgeFineSpeed(double delta)
        {
            _fineSpeedPct = Math.Max(1.0, Math.Min(100.0, Math.Round((_fineSpeedPct + delta) * 2.0) / 2.0));
            _suppressEvents = true;
            _sldSpeed.Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct)));
            _suppressEvents = false;
            _lblSpeedVal.Text = FormatSpeed(_fineSpeedPct);
            SaveSettings();
        }

        private int GetAnimIntervalMs() { return (int)Math.Round(100.0 - (_smoothPct / 100.0) * 65.0); }
        private static string FormatSpeed(double pct) { return pct.ToString("0.#", CultureInfo.InvariantCulture) + "%"; }
        private static string FormatAttackLabel(int pct) { return pct <= 1 ? Loc.T("Мгнов.", "Instant") : ((int)Math.Round(pct * 4.5)) + Loc.T(" мс", " ms"); }
        private static string FormatDecayLabel(int pct)
        {
            int ms = (int)Math.Round(150 + ((pct - 5) / 95.0) * 2250.0);
            return ms >= 1000
                ? (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + Loc.T(" с", " s")
                : ms + Loc.T(" мс", " ms");
        }

        private void UpdateAudioStatusText()
        {
            if (_lblAudioStatus == null) return;
            if (!_overlayAudio) { _lblAudioStatus.Text = Loc.T("Выключено", "Off"); _lblAudioStatus.ForeColor = StudioTheme.TextDim; }
            else if (_audio.IsLoopbackActive) { _lblAudioStatus.Text = Loc.T("WASAPI FFT · 8 полос", "WASAPI FFT · 8 bands"); _lblAudioStatus.ForeColor = StudioTheme.Accent; }
            else { _lblAudioStatus.Text = Loc.T("Инициализация...", "Initializing..."); _lblAudioStatus.ForeColor = StudioTheme.TextMuted; }
        }

        private Color PickNextRandomColor()
        {
            double hue = 0.0;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                hue = _rng.NextDouble() * 360.0;
                double diff = Math.Abs(hue - _lastRandomHue);
                if (diff > 180.0) diff = 360.0 - diff;
                if (diff >= 45.0) break;
            }
            _lastRandomHue = hue;
            return ColorUtils.HsvToColor(hue, 1.0, 1.0);
        }

        private Color GetNextCycleColor()
        {
            if (_pressColorMode == 1 && _gradientColors.Count > 0) return _gradientColors[_pressColorIndex % _gradientColors.Count];
            if (_pressColorMode == 2) return _nextRandomColor;
            return _staticColor;
        }

        private void AdvancePressColor(bool triggerFlash)
        {
            if (_pressColorMode == 2) { _activePressColor = _nextRandomColor; _nextRandomColor = PickNextRandomColor(); }
            else { int len = Math.Max(1, _gradientColors.Count); _activePressColor = GetNextCycleColor(); _pressColorIndex = (_pressColorIndex + 1) % len; }
            UpdatePressColorUi();
            if (triggerFlash)
            {
                _pressTarget = 1.0;
                if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = 0.0; }
                EnsureTimerState();
            }
        }

        private void UpdatePressColorUi()
        {
            if (_pnlNextPressColor == null || _btnStepPressColor == null || _segPressColorMode == null) return;
            bool pressOn = _pressKb || _pressMouse;
            bool cycling = pressOn && (_pressColorMode == 1 || _pressColorMode == 2);
            _pnlNextPressColor.Visible = cycling;
            _btnStepPressColor.Visible = cycling;
            _segPressColorMode.Width = cycling ? (InnerW - 128 - 124) : (InnerW - 128);
            if (cycling)
            {
                _btnStepPressColor.Text = (_pressColorMode == 2) ? Loc.T("Тест", "Test") : Loc.T("Сдвиг", "Next");
                _pnlNextPressColor.BackColor = GetNextCycleColor();
                _btnStepPressColor.Invalidate();
            }
        }

        private void UpdateLiveAccentStrip(Color c) { if (_liveStrip != null && _liveStrip.BackColor != c) _liveStrip.BackColor = c; }

        private Color? OpenLivePicker(Color initial, string hint)
        {
            using (var dlg = new LiveColorPickerForm(initial, hint, (previewColor, unused) =>
            {
                Color scaled = ColorUtils.ApplyMaxBrightness(previewColor, _maxBrightPct);
                _kb.BeginSetAllColor(scaled);
                _staticColor = previewColor;
                UpdateLiveAccentStrip(scaled);
            }))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) return dlg.SelectedColor;
                _staticColor = initial;
                Color scaledInit = ColorUtils.ApplyMaxBrightness(initial, _maxBrightPct);
                _kb.BeginSetAllColor(scaledInit, true);
                UpdateLiveAccentStrip(scaledInit);
                return null;
            }
        }

        private void RebuildColorChips()
        {
            _flpColors.SuspendLayout();
            while (_flpColors.Controls.Count > 0) { var ctrl = _flpColors.Controls[0]; _flpColors.Controls.RemoveAt(0); ctrl.Dispose(); }

            for (int i = 0; i < _gradientColors.Count; i++)
            {
                int idx = i;
                Color c = _gradientColors[idx];
                var chip = new Panel { Size = new Size(_gradientColors.Count > 1 ? 88 : 68, 26), Margin = new Padding(0, 2, 6, 0), BackColor = StudioTheme.ControlBg };
                var btnColor = new StudioButton { Text = ColorUtils.ToHex(c), Location = new Point(0, 0), Size = new Size(_gradientColors.Count > 1 ? 64 : 68, 26), CustomFill = c, CornerRadius = 5, Font = StudioTheme.SmallFont };
                btnColor.Click += (s, e) =>
                {
                    bool wasRunning = _effectTimer.Enabled;
                    _effectTimer.Stop();
                    Color? picked = OpenLivePicker(_gradientColors[idx], Loc.T("Цвет ", "Color ") + (idx + 1));
                    if (picked.HasValue) { _gradientColors[idx] = picked.Value; RebuildColorChips(); UpdatePressColorUi(); }
                    if (wasRunning) EnsureTimerState();
                };
                chip.Controls.Add(btnColor);
                if (_gradientColors.Count > 1)
                {
                    var btnRem = new StudioButton { Text = "×", Location = new Point(64, 0), Size = new Size(24, 26), Subtle = true, CornerRadius = 4, Font = StudioTheme.BodySemiFont };
                    btnRem.Click += (s, e) => { if (_gradientColors.Count > 1) { _gradientColors.RemoveAt(idx); RebuildColorChips(); UpdatePressColorUi(); } };
                    chip.Controls.Add(btnRem);
                }
                _flpColors.Controls.Add(chip);
            }
            _btnAddColor.Enabled = (_gradientColors.Count < MaxGradientColors);
            _flpColors.ResumeLayout();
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
                        Color col = _gradientColors.Count > 1
                            ? ColorUtils.SampleGradientList(_gradientColors, ((now - DateTime.Today).TotalSeconds * (0.05 + speedFactor * 0.25)) % 1.0)
                            : _staticColor;
                        baseColor = Color.FromArgb((int)Math.Round(col.R * wave), (int)Math.Round(col.G * wave), (int)Math.Round(col.B * wave));
                        break;
                    }
                    case EffectMode.Ambilight:
                    {
                        Color sampled = SampleScreenColor();
                        double alpha = 1.0 - (_smoothPct / 100.0) * 0.92;
                        _ambiR += (sampled.R - _ambiR) * alpha;
                        _ambiG += (sampled.G - _ambiG) * alpha;
                        _ambiB += (sampled.B - _ambiB) * alpha;
                        baseColor = ColorUtils.ApplyMinBrightness(Color.FromArgb(ColorUtils.ClampByte(_ambiR), ColorUtils.ClampByte(_ambiG), ColorUtils.ClampByte(_ambiB)), _minBrightPct);
                        break;
                    }
                }
            }

            Color outColor = baseColor;
            if (AnyReactiveOverlay())
            {
                bool pressOn = _pressKb || _pressMouse;
                if (pressOn)
                {
                    bool mouseHit, kbHit, mouseHeld, kbHeld;
                    InputWatcher.PollPressState(out mouseHit, out kbHit, out mouseHeld, out kbHeld);
                    bool triggered = (_pressKb && kbHit) || (_pressMouse && mouseHit);
                    bool held = _pressHold && ((_pressKb && kbHeld) || (_pressMouse && mouseHeld));

                    if (triggered)
                    {
                        if (_pressColorMode == 1 || _pressColorMode == 2) AdvancePressColor(triggerFlash: false);
                        else _activePressColor = baseColor;
                        _pressTarget = 1.0;
                        if (_pressAttackPct <= 1) { _pressLevel = 1.0; _pressTarget = held ? 1.0 : 0.0; }
                    }
                    if (held) { _pressTarget = 1.0; if (_pressAttackPct <= 1) _pressLevel = 1.0; }

                    if (_pressTarget > _pressLevel)
                    {
                        double attackSec = Math.Max(0.015, _pressAttackPct * 0.0045);
                        _pressLevel = Math.Min(1.0, _pressLevel + dt / attackSec);
                        if (_pressLevel >= 0.99 && !held) _pressTarget = 0.0;
                    }
                    else if (!held)
                    {
                        _pressTarget = 0.0;
                        double decaySec = 0.15 + ((_pressDecayPct - 5) / 95.0) * 2.25;
                        _pressLevel = Math.Max(0.0, _pressLevel - dt / decaySec);
                    }
                }
                else { _pressLevel = 0.0; _pressTarget = 0.0; }

                if (_overlayAudio)
                {
                    float weighted = _audio.ReadWeightedLevel(_eqControl.Weights, _eqBandsLive);
                    _eqControl.SetSpectrum(_eqBandsLive);
                    UpdateAudioStatusText();
                    double target = Math.Min(1.0, weighted * (_audioGainPct / 100.0));
                    if (target > _audioLevel) _audioLevel += (target - _audioLevel) * 0.68;
                    else _audioLevel = Math.Max(0.0, _audioLevel - dt * 2.6);
                }
                else _audioLevel = 0.0;

                // Dedicated per-trigger minimum brightness floors (0% = completely off when idle)
                double pressFloor = pressOn ? (_pressMinBrightPct / 100.0) : 0.0;
                double audioFloor = _overlayAudio ? (_audioMinBrightPct / 100.0) : 0.0;
                double pressMult = pressOn ? (pressFloor + (1.0 - pressFloor) * _pressLevel) : 0.0;
                double audioMult = _overlayAudio ? (audioFloor + (1.0 - audioFloor) * _audioLevel) : 0.0;

                if (_pressColorMode == 1 || _pressColorMode == 2)
                {
                    double idleFloor = Math.Max(pressFloor, audioFloor);
                    double bgMult = Math.Max(idleFloor, audioMult);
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
            if (_ambiZone == 1)
            {
                // Bottom third of screen (right above the keyboard)
                int h = Math.Max(16, b.Height / 3);
                return new Rectangle(b.Left, b.Bottom - h, b.Width, h);
            }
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
            try
            {
                Rectangle src = GetCaptureRect();
                int sw = 32, sh = 18;
                if (_ambiSmall == null) _ambiSmall = new Bitmap(sw, sh, PixelFormat.Format24bppRgb);
                IntPtr screenDc = ScreenNative.GetDC(IntPtr.Zero);
                try
                {
                    using (var g = Graphics.FromImage(_ambiSmall))
                    {
                        IntPtr dstDc = g.GetHdc();
                        try
                        {
                            ScreenNative.SetStretchBltMode(dstDc, ScreenNative.COLORONCOLOR);
                            ScreenNative.StretchBlt(dstDc, 0, 0, sw, sh, screenDc, src.Left, src.Top, src.Width, src.Height, ScreenNative.SRCCOPY);
                        }
                        finally { g.ReleaseHdc(dstDc); }
                    }
                }
                finally { ScreenNative.ReleaseDC(IntPtr.Zero, screenDc); }

                var bd = _ambiSmall.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    int stride = Math.Abs(bd.Stride);
                    Marshal.Copy(bd.Scan0, _ambiPixelBuf, 0, stride * sh);

                    if (_ambiColorMode == 1)
                    {
                        // Average (overall) screen color
                        long sumR = 0, sumG = 0, sumB = 0;
                        int total = sw * sh;
                        for (int y = 0; y < sh; y++)
                        {
                            int row = y * stride;
                            for (int x = 0; x < sw; x++)
                            {
                                int idx = row + x * 3;
                                sumB += _ambiPixelBuf[idx];
                                sumG += _ambiPixelBuf[idx + 1];
                                sumR += _ambiPixelBuf[idx + 2];
                            }
                        }
                        return Color.FromArgb((int)(sumR / total), (int)(sumG / total), (int)(sumB / total));
                    }

                    // Dominant (most frequent quantized color bucket)
                    Array.Clear(_histCount, 0, 4096); Array.Clear(_histSumR, 0, 4096); Array.Clear(_histSumG, 0, 4096); Array.Clear(_histSumB, 0, 4096);
                    int bestIdx = 0, bestCount = 0;
                    for (int y = 0; y < sh; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < sw; x++)
                        {
                            int idx = row + x * 3;
                            int b = _ambiPixelBuf[idx], g = _ambiPixelBuf[idx + 1], r = _ambiPixelBuf[idx + 2];
                            int bin = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                            int c = ++_histCount[bin];
                            _histSumR[bin] += r; _histSumG[bin] += g; _histSumB[bin] += b;
                            if (c > bestCount) { bestCount = c; bestIdx = bin; }
                        }
                    }
                    if (bestCount <= 0) return _staticColor;
                    return Color.FromArgb(_histSumR[bestIdx] / bestCount, _histSumG[bestIdx] / bestCount, _histSumB[bestIdx] / bestCount);
                }
                finally { _ambiSmall.UnlockBits(bd); }
            }
            catch { return Color.FromArgb(ColorUtils.ClampByte(_ambiR), ColorUtils.ClampByte(_ambiG), ColorUtils.ClampByte(_ambiB)); }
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
            catch (Exception ex)
            {
                MessageBox.Show(this, Loc.T("Файл настроек:\n", "Settings file:\n") + _settingsPath + "\n\n" + ex.Message, Loc.T("Настройки", "Settings"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath)) return;
                foreach (string line in File.ReadAllLines(_settingsPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int iv; double dv;
                    if (k == "Lang") Loc.IsEn = string.Equals(v, "en", StringComparison.OrdinalIgnoreCase);
                    else if (k == "FineSpeed" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out dv))
                        _fineSpeedPct = Math.Max(1.0, Math.Min(100.0, dv));
                    else if (k == "SmoothPct" && int.TryParse(v, out iv)) _smoothPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "MaxBrightPct" && int.TryParse(v, out iv)) _maxBrightPct = Math.Max(10, Math.Min(100, iv));
                    else if (k == "MinBrightPct" && int.TryParse(v, out iv)) _minBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "PressMinBrightPct" && int.TryParse(v, out iv)) _pressMinBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "AudioMinBrightPct" && int.TryParse(v, out iv)) _audioMinBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "AudioGainPct" && int.TryParse(v, out iv)) _audioGainPct = Math.Max(100, Math.Min(400, iv));
                    else if (k == "PressKb" && int.TryParse(v, out iv)) _pressKb = (iv != 0);
                    else if (k == "PressMouse" && int.TryParse(v, out iv)) _pressMouse = (iv != 0);
                    else if (k == "PressHold" && int.TryParse(v, out iv)) _pressHold = (iv != 0);
                    else if (k == "PressAttackPct" && int.TryParse(v, out iv)) _pressAttackPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "PressDecayPct" && int.TryParse(v, out iv)) _pressDecayPct = Math.Max(5, Math.Min(100, iv));
                    else if (k == "PressColorMode" && int.TryParse(v, out iv)) _pressColorMode = Math.Max(0, Math.Min(2, iv));
                    else if (k == "AmbiMode" && int.TryParse(v, out iv)) _ambiColorMode = Math.Max(0, Math.Min(1, iv));
                    else if (k == "AmbiZone" && int.TryParse(v, out iv)) _ambiZone = Math.Max(0, Math.Min(2, iv));
                    else if (k == "AmbiRect")
                    {
                        string[] parts = v.Split(',');
                        float fx, fy, fw, fh;
                        if (parts.Length == 4 &&
                            float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out fx) &&
                            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out fy) &&
                            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out fw) &&
                            float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out fh))
                        {
                            _ambiCustomNorm = new RectangleF(fx, fy, fw, fh);
                        }
                    }
                    else if (k == "EqBands")
                    {
                        string[] parts = v.Split(',');
                        for (int i = 0; i < _eqWeightsLoaded.Length && i < parts.Length; i++)
                            if (int.TryParse(parts[i], out iv)) _eqWeightsLoaded[i] = Math.Max(0f, Math.Min(2.0f, iv / 100.0f));
                    }
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var eqParts = new string[AudioSpectrumMonitor.BandCount];
                for (int i = 0; i < eqParts.Length; i++)
                {
                    float w = (_eqControl != null) ? _eqControl.Weights[i] : _eqWeightsLoaded[i];
                    eqParts[i] = ((int)Math.Round(w * 100)).ToString(CultureInfo.InvariantCulture);
                }

                string rectStr = string.Format(CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000},{3:0.000}",
                    _ambiCustomNorm.X, _ambiCustomNorm.Y, _ambiCustomNorm.Width, _ambiCustomNorm.Height);

                File.WriteAllLines(_settingsPath, new[]
                {
                    "Lang=" + (Loc.IsEn ? "en" : "ru"),
                    "FineSpeed=" + _fineSpeedPct.ToString("0.#", CultureInfo.InvariantCulture),
                    "SmoothPct=" + _smoothPct,
                    "MaxBrightPct=" + _maxBrightPct,
                    "MinBrightPct=" + _minBrightPct,
                    "PressMinBrightPct=" + _pressMinBrightPct,
                    "AudioMinBrightPct=" + _audioMinBrightPct,
                    "AudioGainPct=" + _audioGainPct,
                    "PressKb=" + (_pressKb ? 1 : 0),
                    "PressMouse=" + (_pressMouse ? 1 : 0),
                    "PressHold=" + (_pressHold ? 1 : 0),
                    "PressAttackPct=" + _pressAttackPct,
                    "PressDecayPct=" + _pressDecayPct,
                    "PressColorMode=" + _pressColorMode,
                    "AmbiMode=" + _ambiColorMode,
                    "AmbiZone=" + _ambiZone,
                    "AmbiRect=" + rectStr,
                    "EqBands=" + string.Join(",", eqParts)
                }, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowFromTray() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && _effectTimer.Enabled) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopEffect();
            _audio.Dispose();
            SaveSettings();
            if (_tglRestoreOnExit != null && _tglRestoreOnExit.Checked) _kb.RestoreInitial();
            _kb.Dispose();
            _toolTip.Dispose();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
            if (_ambiSmall != null) _ambiSmall.Dispose();
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
