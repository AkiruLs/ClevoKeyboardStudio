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

        private readonly KeyboardController _kb = new KeyboardController();
        private readonly AudioSpectrumMonitor _audio = new AudioSpectrumMonitor();
        private readonly Timer _effectTimer = new Timer();
        private readonly NotifyIcon _trayIcon;
        private readonly string _settingsPath;
        private bool _suppressEvents = false;

        // Chrome
        private Panel _headerBar;
        private Panel _liveStrip;
        private Panel _workspace;
        private Panel _footerRow;
        private StudioToggle _tglRestoreOnExit;
        private Label _lblStatus;

        // Section panels
        private Panel _secMode, _secTune, _secPress, _secAudio;

        // Section 1: Mode & Palette
        private StudioSegmented _segMode;
        private StudioButton _btnPickMainColor;
        private Label _lblPaletteTitle;
        private StudioButton _btnAddColor;
        private FlowLayoutPanel _flpColors;

        // Section 2: Brightness & Motion
        private StudioSlider _sldBrightness, _sldMaxBright, _sldMinBright, _sldSpeed, _sldSmooth;
        private Label _lblBrightnessTitle, _lblBrightnessVal;
        private Label _lblMaxBrightTitle, _lblMaxBrightVal;
        private Label _lblMinBrightTitle, _lblMinBrightVal;
        private Label _lblSpeedTitle, _lblSpeedVal;
        private Label _lblSmoothTitle, _lblSmoothVal;
        private StudioButton _btnPauseResume, _btnSpeedMinus, _btnSpeedPlus;
        private Panel _divTuneMotion;

        // Section 3: Press reaction (collapsible)
        private StudioToggle _tglPressKb, _tglPressMouse, _tglPressHold;
        private StudioSlider _sldAttack, _sldDecay;
        private Label _lblAttackTitle, _lblAttackVal, _lblDecayTitle, _lblDecayVal;
        private Label _lblPressColorTitle;
        private StudioSegmented _segPressColorMode;
        private Panel _pnlNextPressColor;
        private StudioButton _btnStepPressColor;

        // Section 4: Audio equalizer (collapsible)
        private StudioToggle _tglAudio;
        private StudioSegmented _segEqPreset;
        private StudioSlider _sldAudioGain;
        private Label _lblAudioGainTitle, _lblAudioGainVal, _lblAudioStatus;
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

        // Press state
        private bool _pressKb = false;
        private bool _pressMouse = false;
        private bool _pressHold = false;
        private int _pressAttackPct = 10;   // 0..100 -> 0..450 ms
        private int _pressDecayPct = 42;    // 5..100 -> 150..2400 ms
        private int _pressColorMode = 0;    // 0=Base, 1=Custom cycle, 2=Random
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
        private double _audioLevel = 0.0;
        private readonly float[] _eqBandsLive = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _eqWeightsLoaded = new float[AudioSpectrumMonitor.BandCount];
        private DateTime _lastTick = DateTime.UtcNow;

        // Ambilight state
        private double _ambiR = 0, _ambiG = 127, _ambiB = 200;
        private Bitmap _ambiSmall;
        private readonly byte[] _ambiPixelBuf = new byte[32 * 4 * 18];
        private readonly int[] _histCount = new int[4096];
        private readonly int[] _histSumR = new int[4096];
        private readonly int[] _histSumG = new int[4096];
        private readonly int[] _histSumB = new int[4096];

        public MainForm()
        {
            Text = "Clevo Keyboard Studio";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Pad * 2 + ContentW, 420);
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
            trayMenu.Items.Add("Открыть", null, (s, e) => ShowFromTray());
            trayMenu.Items.Add("Сбросить и выйти", null, (s, e) =>
            {
                StopEffect();
                _kb.RestoreInitial();
                Close();
            });
            trayMenu.Items.Add("Выход", null, (s, e) => Close());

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
            UpdatePressColorUi();
            UpdateLiveAccentStrip(_staticColor);
            ReflowLayout();
        }

        private void BuildUi()
        {
            _headerBar = new BufferedPanel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 58),
                BackColor = Color.FromArgb(14, 16, 20)
            };

            _headerBar.Controls.Add(new Label
            {
                Text = "Clevo Keyboard Studio",
                Location = new Point(Pad, 14),
                Size = new Size(300, 30),
                Font = StudioTheme.WordmarkFont,
                ForeColor = StudioTheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            });

            var tip = new ToolTip();
            var btnSettingsDir = new StudioButton
            {
                Text = "Папка настроек",
                Location = new Point(ClientSize.Width - Pad - 222, 14),
                Size = new Size(122, 30),
                Subtle = true
            };
            tip.SetToolTip(btnSettingsDir, _settingsPath);
            btnSettingsDir.Click += (s, e) => OpenSettingsFolder();
            _headerBar.Controls.Add(btnSettingsDir);

            var btnReset = new StudioButton
            {
                Text = "Сбросить",
                Location = new Point(ClientSize.Width - Pad - 94, 14),
                Size = new Size(94, 30),
                Subtle = true
            };
            btnReset.Click += (s, e) =>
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
            _headerBar.Controls.Add(btnReset);
            Controls.Add(_headerBar);

            _liveStrip = new Panel
            {
                Location = new Point(0, 58),
                Size = new Size(ClientSize.Width, 2),
                BackColor = _staticColor
            };
            Controls.Add(_liveStrip);

            _workspace = new Panel
            {
                Location = new Point(Pad, 74),
                Size = new Size(ContentW, 300),
                BackColor = StudioTheme.Bg
            };

            BuildModeSection();
            BuildTuneSection();
            BuildPressSection();
            BuildAudioSection();
            BuildFooter();

            _workspace.Controls.Add(_secMode);
            _workspace.Controls.Add(_secTune);
            _workspace.Controls.Add(_secPress);
            _workspace.Controls.Add(_secAudio);
            _workspace.Controls.Add(_footerRow);
            Controls.Add(_workspace);
        }

        private Panel MakeSurface()
        {
            var pnl = new BufferedPanel
            {
                Location = new Point(0, 0),
                Size = new Size(ContentW, 56),
                BackColor = StudioTheme.Surface
            };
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
            _secMode.Controls.Add(new Label
            {
                Text = "Режим подсветки",
                Location = new Point(InnerX, 14),
                Size = new Size(220, 24),
                Font = StudioTheme.HeadingFont,
                ForeColor = StudioTheme.TextPrimary
            });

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
                Color? picked = OpenLivePicker(_staticColor, "Основной цвет");
                if (picked.HasValue)
                {
                    _staticColor = picked.Value;
                    _btnPickMainColor.CustomFill = _staticColor;
                    _btnPickMainColor.Text = ColorUtils.ToHex(_staticColor);
                    _btnPickMainColor.Invalidate();
                    UpdateLiveAccentStrip(_staticColor);
                    if (_gradientColors.Count > 0)
                    {
                        _gradientColors[0] = _staticColor;
                        RebuildColorChips();
                    }
                    if (_activeMode == EffectMode.Static)
                    {
                        SetMode(EffectMode.Static, applyImmediately: true);
                    }
                }
                if (wasRunning) EnsureTimerState();
            };
            _secMode.Controls.Add(_btnPickMainColor);

            _segMode = new StudioSegmented
            {
                Location = new Point(InnerX, 50),
                Size = new Size(InnerW, 34),
                Items = new[] { "Один цвет", "Радуга", "Переливание", "Дыхание", "Экран" },
                SelectedIndex = (int)_activeMode
            };
            _segMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                SetMode((EffectMode)_segMode.SelectedIndex, applyImmediately: true);
                ReflowLayout();
            };
            _secMode.Controls.Add(_segMode);

            _lblPaletteTitle = new Label
            {
                Text = "Палитра",
                Location = new Point(InnerX, 102),
                Size = new Size(64, 24),
                ForeColor = StudioTheme.TextMuted,
                Font = StudioTheme.SmallFont,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _btnAddColor = new StudioButton
            {
                Text = "+ Цвет",
                Location = new Point(InnerX + 66, 100),
                Size = new Size(72, 28),
                CornerRadius = 6
            };
            _btnAddColor.Click += (s, e) =>
            {
                if (_gradientColors.Count >= MaxGradientColors) return;
                Color next = ColorUtils.HsvToColor((_gradientColors.Count * 58) % 360, 0.9, 1.0);
                bool wasRunning = _effectTimer.Enabled;
                _effectTimer.Stop();
                Color? picked = OpenLivePicker(next, "Новый цвет");
                if (picked.HasValue)
                {
                    _gradientColors.Add(picked.Value);
                    RebuildColorChips();
                    UpdatePressColorUi();
                }
                if (wasRunning) EnsureTimerState();
            };
            _flpColors = new FlowLayoutPanel
            {
                Location = new Point(InnerX + 148, 97),
                Size = new Size(InnerW - 148, 34),
                BackColor = Color.Transparent,
                WrapContents = false,
                AutoScroll = true
            };

            _secMode.Controls.Add(_lblPaletteTitle);
            _secMode.Controls.Add(_btnAddColor);
            _secMode.Controls.Add(_flpColors);
        }

        private void BuildTuneSection()
        {
            _secTune = MakeSurface();
            _suppressEvents = true;

            _secTune.Controls.Add(new Label
            {
                Text = "Яркость",
                Location = new Point(InnerX, 14),
                Size = new Size(180, 22),
                Font = StudioTheme.HeadingFont,
                ForeColor = StudioTheme.TextPrimary
            });

            // Always visible row: Hardware brightness + Max brightness side-by-side
            int halfW = (InnerW - 28) / 2;
            int brInit = _kb.IsAvailable ? _kb.InitialBrightnessLevel : 4;
            _lblBrightnessTitle = new Label { Text = "Уровень", Location = new Point(InnerX, 46), Size = new Size(64, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldBrightness = new StudioSlider { Location = new Point(InnerX + 66, 45), Size = new Size(halfW - 114, 24), Minimum = 0, Maximum = 4, Value = brInit };
            _lblBrightnessVal = new Label { Text = (brInit * 25) + "%", Location = new Point(InnerX + halfW - 46, 46), Size = new Size(46, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _sldBrightness.ValueChanged += (s, e) =>
            {
                _lblBrightnessVal.Text = (_sldBrightness.Value * 25) + "%";
                if (!_suppressEvents) _kb.SetBrightnessLevel(_sldBrightness.Value);
            };

            int rx = InnerX + halfW + 28;
            _lblMaxBrightTitle = new Label { Text = "Макс. яркость", Location = new Point(rx, 46), Size = new Size(96, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldMaxBright = new StudioSlider { Location = new Point(rx + 98, 45), Size = new Size(halfW - 146, 24), Minimum = 10, Maximum = 100, Value = _maxBrightPct };
            _lblMaxBrightVal = new Label { Text = _maxBrightPct + "%", Location = new Point(rx + halfW - 46, 46), Size = new Size(46, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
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

            // Subtle divider separating always-visible brightness from contextual rows
            _divTuneMotion = new Panel { Location = new Point(InnerX, 80), Size = new Size(InnerW, 1), BackColor = StudioTheme.Hairline };

            // Contextual: Min brightness (Ambilight / Breathing only)
            _lblMinBrightTitle = new Label { Text = "Мин. яркость", Location = new Point(InnerX, 94), Size = new Size(96, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldMinBright = new StudioSlider { Location = new Point(InnerX + 100, 93), Size = new Size(InnerW - 152, 24), Minimum = 0, Maximum = 100, Value = _minBrightPct };
            _lblMinBrightVal = new Label { Text = _minBrightPct + "%", Location = new Point(ContentW - InnerX - 48, 94), Size = new Size(48, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _sldMinBright.ValueChanged += (s, e) =>
            {
                _minBrightPct = _sldMinBright.Value;
                _lblMinBrightVal.Text = _minBrightPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            // Contextual: Speed (Rainbow / Gradient / Breathing only)
            _lblSpeedTitle = new Label { Text = "Скорость", Location = new Point(InnerX, 126), Size = new Size(96, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldSpeed = new StudioSlider { Location = new Point(InnerX + 100, 125), Size = new Size(InnerW - 322, 24), Minimum = 1, Maximum = 100, Value = Math.Max(1, Math.Min(100, (int)Math.Round(_fineSpeedPct))) };
            _lblSpeedVal = new Label { Text = FormatSpeed(_fineSpeedPct), Location = new Point(InnerX + InnerW - 218, 126), Size = new Size(48, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _btnSpeedMinus = new StudioButton { Text = "−0.5", Location = new Point(InnerX + InnerW - 164, 124), Size = new Size(44, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _btnPauseResume = new StudioButton { Text = "Пауза", Location = new Point(InnerX + InnerW - 114, 124), Size = new Size(64, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };
            _btnSpeedPlus = new StudioButton { Text = "+0.5", Location = new Point(InnerX + InnerW - 44, 124), Size = new Size(44, 24), CornerRadius = 5, Font = StudioTheme.SmallFont };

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

            // Contextual: Smoothness (all modes except Static)
            _lblSmoothTitle = new Label { Text = "Плавность", Location = new Point(InnerX, 158), Size = new Size(96, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldSmooth = new StudioSlider { Location = new Point(InnerX + 100, 157), Size = new Size(InnerW - 152, 24), Minimum = 0, Maximum = 100, Value = _smoothPct };
            _lblSmoothVal = new Label { Text = _smoothPct + "%", Location = new Point(ContentW - InnerX - 48, 158), Size = new Size(48, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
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
                _lblBrightnessTitle, _sldBrightness, _lblBrightnessVal,
                _lblMaxBrightTitle, _sldMaxBright, _lblMaxBrightVal,
                _divTuneMotion,
                _lblMinBrightTitle, _sldMinBright, _lblMinBrightVal,
                _lblSpeedTitle, _sldSpeed, _lblSpeedVal, _btnSpeedMinus, _btnPauseResume, _btnSpeedPlus,
                _lblSmoothTitle, _sldSmooth, _lblSmoothVal
            });
            _suppressEvents = false;
        }

        private void BuildPressSection()
        {
            _secPress = MakeSurface();
            _secPress.Controls.Add(new Label
            {
                Text = "Реакция на нажатия",
                Location = new Point(InnerX, 14),
                Size = new Size(200, 24),
                Font = StudioTheme.HeadingFont,
                ForeColor = StudioTheme.TextPrimary
            });

            _tglPressKb = new StudioToggle
            {
                Text = "Клавиши",
                Location = new Point(ContentW - InnerX - 246, 13),
                Size = new Size(118, 26),
                Checked = _pressKb
            };
            _tglPressMouse = new StudioToggle
            {
                Text = "Мышь",
                Location = new Point(ContentW - InnerX - 116, 13),
                Size = new Size(116, 26),
                Checked = _pressMouse
            };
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

            int halfW = (InnerW - 28) / 2;
            _lblAttackTitle = new Label { Text = "Появление", Location = new Point(InnerX, 54), Size = new Size(76, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldAttack = new StudioSlider { Location = new Point(InnerX + 78, 53), Size = new Size(halfW - 136, 24), Minimum = 0, Maximum = 100, Value = _pressAttackPct };
            _lblAttackVal = new Label { Text = FormatAttackLabel(_pressAttackPct), Location = new Point(InnerX + halfW - 56, 54), Size = new Size(56, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _sldAttack.ValueChanged += (s, e) =>
            {
                _pressAttackPct = _sldAttack.Value;
                _lblAttackVal.Text = FormatAttackLabel(_pressAttackPct);
                if (!_suppressEvents) SaveSettings();
            };

            int rx2 = InnerX + halfW + 28;
            _lblDecayTitle = new Label { Text = "Угасание", Location = new Point(rx2, 54), Size = new Size(72, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldDecay = new StudioSlider { Location = new Point(rx2 + 74, 53), Size = new Size(halfW - 132, 24), Minimum = 5, Maximum = 100, Value = _pressDecayPct };
            _lblDecayVal = new Label { Text = FormatDecayLabel(_pressDecayPct), Location = new Point(rx2 + halfW - 56, 54), Size = new Size(56, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _sldDecay.ValueChanged += (s, e) =>
            {
                _pressDecayPct = _sldDecay.Value;
                _lblDecayVal.Text = FormatDecayLabel(_pressDecayPct);
                if (!_suppressEvents) SaveSettings();
            };

            _tglPressHold = new StudioToggle
            {
                Text = "Не угасать, пока клавиша зажата",
                Location = new Point(InnerX, 88),
                Size = new Size(310, 26),
                Checked = _pressHold
            };
            _tglPressHold.CheckedChanged += (s, e) =>
            {
                _pressHold = _tglPressHold.Checked;
                if (!_suppressEvents) SaveSettings();
            };

            _lblPressColorTitle = new Label { Text = "Цвет вспышки", Location = new Point(InnerX, 126), Size = new Size(98, 28), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _segPressColorMode = new StudioSegmented
            {
                Location = new Point(InnerX + 100, 125),
                Size = new Size(InnerW - 224, 30),
                Items = new[] { "Цвет режима", "Свои цвета", "Случайно" },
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

            _pnlNextPressColor = new Panel
            {
                Location = new Point(ContentW - InnerX - 114, 130),
                Size = new Size(22, 22),
                BackColor = StudioTheme.Accent
            };
            _pnlNextPressColor.Paint += (s, e) =>
            {
                using (var pen = new Pen(StudioTheme.HairlineStrong, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, _pnlNextPressColor.Width - 1, _pnlNextPressColor.Height - 1);
            };

            _btnStepPressColor = new StudioButton
            {
                Text = "Тест",
                Location = new Point(ContentW - InnerX - 84, 126),
                Size = new Size(84, 28),
                Font = StudioTheme.SmallFont,
                CornerRadius = 6
            };
            _btnStepPressColor.Click += (s, e) => AdvancePressColor(triggerFlash: true);

            _secPress.Controls.AddRange(new Control[]
            {
                _tglPressKb, _tglPressMouse,
                _lblAttackTitle, _sldAttack, _lblAttackVal,
                _lblDecayTitle, _sldDecay, _lblDecayVal,
                _tglPressHold,
                _lblPressColorTitle, _segPressColorMode, _pnlNextPressColor, _btnStepPressColor
            });
        }

        private void BuildAudioSection()
        {
            _secAudio = MakeSurface();
            _secAudio.Controls.Add(new Label
            {
                Text = "Звук и эквалайзер",
                Location = new Point(InnerX, 14),
                Size = new Size(165, 24),
                Font = StudioTheme.HeadingFont,
                ForeColor = StudioTheme.TextPrimary
            });

            _tglAudio = new StudioToggle
            {
                Text = "Вкл.",
                Location = new Point(ContentW - InnerX - 84, 13),
                Size = new Size(84, 26),
                Checked = _overlayAudio
            };
            _tglAudio.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _overlayAudio = _tglAudio.Checked;
                if (_overlayAudio) _audio.Start();
                else
                {
                    _audio.Stop();
                    _eqControl.ClearSpectrum();
                }
                UpdateAudioStatusText();
                EnsureTimerState();
                ReflowLayout();
            };

            _segEqPreset = new StudioSegmented
            {
                Location = new Point(InnerX, 50),
                Size = new Size(280, 28),
                Items = new[] { "Ровный", "Басы", "Вокал", "Верха" },
                SelectedIndex = 0
            };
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

            _lblAudioStatus = new Label
            {
                Text = "Выключено",
                Location = new Point(ContentW - InnerX - 180, 54),
                Size = new Size(180, 20),
                ForeColor = StudioTheme.TextDim,
                Font = StudioTheme.SmallFont,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblAudioGainTitle = new Label { Text = "Чувствительность", Location = new Point(InnerX, 88), Size = new Size(116, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft };
            _sldAudioGain = new StudioSlider { Location = new Point(InnerX + 120, 87), Size = new Size(InnerW - 174, 24), Minimum = 100, Maximum = 400, Value = _audioGainPct };
            _lblAudioGainVal = new Label { Text = _audioGainPct + "%", Location = new Point(ContentW - InnerX - 48, 88), Size = new Size(48, 22), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            _sldAudioGain.ValueChanged += (s, e) =>
            {
                _audioGainPct = _sldAudioGain.Value;
                _lblAudioGainVal.Text = _audioGainPct + "%";
                if (!_suppressEvents) SaveSettings();
            };

            _eqControl = new EqualizerCurveControl
            {
                Location = new Point(InnerX, 118),
                Size = new Size(InnerW, 148)
            };
            _eqControl.SetWeights(_eqWeightsLoaded, false);
            _eqControl.CurveChanged += (s, e) => SaveSettings();

            _secAudio.Controls.AddRange(new Control[]
            {
                _tglAudio, _segEqPreset, _lblAudioStatus,
                _lblAudioGainTitle, _sldAudioGain, _lblAudioGainVal,
                _eqControl
            });
        }

        private void BuildFooter()
        {
            _footerRow = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(ContentW, 28),
                BackColor = StudioTheme.Bg
            };

            _tglRestoreOnExit = new StudioToggle
            {
                Text = "Вернуть исходную подсветку при выходе",
                Location = new Point(0, 1),
                Size = new Size(340, 26),
                Checked = true
            };
            _lblStatus = new Label
            {
                Text = _kb.IsAvailable ? "Контроллер Clevo RGB готов" : "Контроллер Clevo не найден",
                Location = new Point(ContentW - 240, 4),
                Size = new Size(240, 20),
                ForeColor = _kb.IsAvailable ? StudioTheme.TextDim : StudioTheme.Danger,
                Font = StudioTheme.SmallFont,
                TextAlign = ContentAlignment.MiddleRight
            };
            _footerRow.Controls.Add(_tglRestoreOnExit);
            _footerRow.Controls.Add(_lblStatus);
        }

        // Dynamic contextual layout: hides irrelevant controls & compacts window cleanly
        private void ReflowLayout()
        {
            if (_secMode == null || _secTune == null || _secPress == null || _secAudio == null || _footerRow == null) return;

            bool pressOn = _pressKb || _pressMouse;
            bool showMainColor = (_activeMode == EffectMode.Static || _activeMode == EffectMode.Breathing);
            bool showPalette = (_activeMode == EffectMode.Gradient || _activeMode == EffectMode.Breathing || (pressOn && _pressColorMode == 1));
            bool showMinBright = (_activeMode == EffectMode.Ambilight || _activeMode == EffectMode.Breathing);
            bool showSpeed = (_activeMode == EffectMode.Rainbow || _activeMode == EffectMode.Gradient || _activeMode == EffectMode.Breathing);
            bool showSmooth = (_activeMode != EffectMode.Static);

            int y = 0;

            // Section 1: Mode
            _btnPickMainColor.Visible = showMainColor;
            _lblPaletteTitle.Visible = showPalette;
            _btnAddColor.Visible = showPalette;
            _flpColors.Visible = showPalette;
            _secMode.Location = new Point(0, y);
            _secMode.Height = showPalette ? 144 : 98;
            y += _secMode.Height + 12;

            // Section 2: Brightness & Motion
            bool anyMotion = showMinBright || showSpeed || showSmooth;
            _divTuneMotion.Visible = anyMotion;
            int ty = 92;

            _lblMinBrightTitle.Visible = showMinBright;
            _sldMinBright.Visible = showMinBright;
            _lblMinBrightVal.Visible = showMinBright;
            if (showMinBright)
            {
                _lblMinBrightTitle.Top = ty + 1;
                _sldMinBright.Top = ty;
                _lblMinBrightVal.Top = ty + 1;
                ty += 34;
            }

            _lblSpeedTitle.Visible = showSpeed;
            _sldSpeed.Visible = showSpeed;
            _lblSpeedVal.Visible = showSpeed;
            _btnSpeedMinus.Visible = showSpeed;
            _btnPauseResume.Visible = showSpeed;
            _btnSpeedPlus.Visible = showSpeed;
            if (showSpeed)
            {
                _lblSpeedTitle.Top = ty + 1;
                _sldSpeed.Top = ty;
                _lblSpeedVal.Top = ty + 1;
                _btnSpeedMinus.Top = ty - 1;
                _btnPauseResume.Top = ty - 1;
                _btnSpeedPlus.Top = ty - 1;
                ty += 34;
            }

            _lblSmoothTitle.Visible = showSmooth;
            _sldSmooth.Visible = showSmooth;
            _lblSmoothVal.Visible = showSmooth;
            if (showSmooth)
            {
                _lblSmoothTitle.Top = ty + 1;
                _sldSmooth.Top = ty;
                _lblSmoothVal.Top = ty + 1;
                ty += 34;
            }

            _secTune.Location = new Point(0, y);
            _secTune.Height = anyMotion ? (ty + 8) : 82;
            y += _secTune.Height + 12;

            // Section 3: Press Reaction
            _lblAttackTitle.Visible = pressOn;
            _sldAttack.Visible = pressOn;
            _lblAttackVal.Visible = pressOn;
            _lblDecayTitle.Visible = pressOn;
            _sldDecay.Visible = pressOn;
            _lblDecayVal.Visible = pressOn;
            _tglPressHold.Visible = pressOn;
            _lblPressColorTitle.Visible = pressOn;
            _segPressColorMode.Visible = pressOn;
            UpdatePressColorUi();

            _secPress.Location = new Point(0, y);
            _secPress.Height = pressOn ? 168 : 52;
            y += _secPress.Height + 12;

            // Section 4: Audio Equalizer
            _segEqPreset.Visible = _overlayAudio;
            _lblAudioStatus.Visible = _overlayAudio;
            _lblAudioGainTitle.Visible = _overlayAudio;
            _sldAudioGain.Visible = _overlayAudio;
            _lblAudioGainVal.Visible = _overlayAudio;
            _eqControl.Visible = _overlayAudio;

            _secAudio.Location = new Point(0, y);
            _secAudio.Height = _overlayAudio ? 280 : 52;
            y += _secAudio.Height + 14;

            // Footer
            _footerRow.Location = new Point(0, y);
            y += _footerRow.Height;

            _workspace.Height = y;
            ClientSize = new Size(Pad * 2 + ContentW, _workspace.Top + y + 16);
            UpdatePauseButtonUi();
        }

        private bool AnyReactiveOverlay()
        {
            return _pressKb || _pressMouse || _overlayAudio;
        }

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

            if (!applyImmediately)
            {
                StopEffect();
                return;
            }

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
                else
                {
                    EnsureTimerState();
                }
            }
            else
            {
                EnsureTimerState();
            }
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

        private void StopEffect()
        {
            _effectTimer.Stop();
            _isPaused = false;
            UpdatePauseButtonUi();
        }

        private void TogglePause()
        {
            if (_activeMode == EffectMode.Static) return;
            if (_isPaused)
            {
                _isPaused = false;
                EnsureTimerState();
            }
            else
            {
                _isPaused = true;
                _effectTimer.Stop();
            }
            UpdatePauseButtonUi();
        }

        private void UpdatePauseButtonUi()
        {
            if (_btnPauseResume == null) return;
            bool isAnim = (_activeMode != EffectMode.Static && _activeMode != EffectMode.Ambilight);
            _btnPauseResume.Enabled = isAnim;
            _btnPauseResume.Text = _isPaused ? "Пуск" : "Пауза";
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

        private int GetAnimIntervalMs()
        {
            double t = _smoothPct / 100.0;
            return (int)Math.Round(100.0 - t * 65.0);
        }

        private static string FormatSpeed(double pct)
        {
            return pct.ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static string FormatAttackLabel(int pct)
        {
            if (pct <= 1) return "Мгнов.";
            int ms = (int)Math.Round(pct * 4.5);
            return ms + " мс";
        }

        private static string FormatDecayLabel(int pct)
        {
            int ms = (int)Math.Round(150 + ((pct - 5) / 95.0) * 2250.0);
            if (ms >= 1000) return (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " с";
            return ms + " мс";
        }

        private void UpdateAudioStatusText()
        {
            if (_lblAudioStatus == null) return;
            if (!_overlayAudio)
            {
                _lblAudioStatus.Text = "Выключено";
                _lblAudioStatus.ForeColor = StudioTheme.TextDim;
            }
            else if (_audio.IsLoopbackActive)
            {
                _lblAudioStatus.Text = "WASAPI FFT · 8 полос";
                _lblAudioStatus.ForeColor = StudioTheme.Accent;
            }
            else
            {
                _lblAudioStatus.Text = "Инициализация...";
                _lblAudioStatus.ForeColor = StudioTheme.TextMuted;
            }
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
            if (_pressColorMode == 1 && _gradientColors.Count > 0)
                return _gradientColors[_pressColorIndex % _gradientColors.Count];
            if (_pressColorMode == 2)
                return _nextRandomColor;
            return _staticColor;
        }

        private void AdvancePressColor(bool triggerFlash)
        {
            if (_pressColorMode == 2)
            {
                _activePressColor = _nextRandomColor;
                _nextRandomColor = PickNextRandomColor();
            }
            else
            {
                int len = Math.Max(1, _gradientColors.Count);
                _activePressColor = GetNextCycleColor();
                _pressColorIndex = (_pressColorIndex + 1) % len;
            }
            UpdatePressColorUi();

            if (triggerFlash)
            {
                _pressTarget = 1.0;
                if (_pressAttackPct <= 1)
                {
                    _pressLevel = 1.0;
                    _pressTarget = 0.0;
                }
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
            _segPressColorMode.Width = cycling ? (InnerW - 224) : (InnerW - 100);
            if (cycling)
            {
                _btnStepPressColor.Text = (_pressColorMode == 2) ? "Тест" : "Сдвиг";
                _pnlNextPressColor.BackColor = GetNextCycleColor();
                _btnStepPressColor.Invalidate();
            }
        }

        private void UpdateLiveAccentStrip(Color c)
        {
            if (_liveStrip != null && _liveStrip.BackColor != c)
                _liveStrip.BackColor = c;
        }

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
            while (_flpColors.Controls.Count > 0)
            {
                var ctrl = _flpColors.Controls[0];
                _flpColors.Controls.RemoveAt(0);
                ctrl.Dispose();
            }

            for (int i = 0; i < _gradientColors.Count; i++)
            {
                int idx = i;
                Color c = _gradientColors[idx];

                var chip = new Panel
                {
                    Size = new Size(_gradientColors.Count > 1 ? 88 : 68, 26),
                    Margin = new Padding(0, 2, 6, 0),
                    BackColor = StudioTheme.ControlBg
                };

                var btnColor = new StudioButton
                {
                    Text = ColorUtils.ToHex(c),
                    Location = new Point(0, 0),
                    Size = new Size(_gradientColors.Count > 1 ? 64 : 68, 26),
                    CustomFill = c,
                    CornerRadius = 5,
                    Font = StudioTheme.SmallFont
                };
                btnColor.Click += (s, e) =>
                {
                    bool wasRunning = _effectTimer.Enabled;
                    _effectTimer.Stop();
                    Color? picked = OpenLivePicker(_gradientColors[idx], "Цвет " + (idx + 1));
                    if (picked.HasValue)
                    {
                        _gradientColors[idx] = picked.Value;
                        RebuildColorChips();
                        UpdatePressColorUi();
                    }
                    if (wasRunning) EnsureTimerState();
                };
                chip.Controls.Add(btnColor);

                if (_gradientColors.Count > 1)
                {
                    var btnRem = new StudioButton
                    {
                        Text = "×",
                        Location = new Point(64, 0),
                        Size = new Size(24, 26),
                        Subtle = true,
                        CornerRadius = 4,
                        Font = StudioTheme.BodySemiFont
                    };
                    btnRem.Click += (s, e) =>
                    {
                        if (_gradientColors.Count > 1)
                        {
                            _gradientColors.RemoveAt(idx);
                            RebuildColorChips();
                            UpdatePressColorUi();
                        }
                    };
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
                    case EffectMode.Static:
                        baseColor = _staticColor;
                        break;

                    case EffectMode.Rainbow:
                        baseColor = ColorUtils.HsvToColor(_phase * 360.0, 1.0, 1.0);
                        break;

                    case EffectMode.Gradient:
                        baseColor = ColorUtils.SampleGradientList(_gradientColors, _phase);
                        break;

                    case EffectMode.Breathing:
                    {
                        double minF = _minBrightPct / 100.0;
                        double rawWave = 0.5 - 0.5 * Math.Cos(_phase * 2.0 * Math.PI);
                        double wave = minF + (1.0 - minF) * rawWave;
                        Color col = _gradientColors.Count > 1
                            ? ColorUtils.SampleGradientList(_gradientColors, ((now - DateTime.Today).TotalSeconds * (0.05 + speedFactor * 0.25)) % 1.0)
                            : _staticColor;
                        baseColor = Color.FromArgb(
                            (int)Math.Round(col.R * wave),
                            (int)Math.Round(col.G * wave),
                            (int)Math.Round(col.B * wave));
                        break;
                    }

                    case EffectMode.Ambilight:
                    {
                        Color dom = SampleScreenDominant();
                        double alpha = 1.0 - (_smoothPct / 100.0) * 0.92;
                        _ambiR = _ambiR + (dom.R - _ambiR) * alpha;
                        _ambiG = _ambiG + (dom.G - _ambiG) * alpha;
                        _ambiB = _ambiB + (dom.B - _ambiB) * alpha;
                        baseColor = ColorUtils.ApplyMinBrightness(Color.FromArgb(
                            ColorUtils.ClampByte(_ambiR),
                            ColorUtils.ClampByte(_ambiG),
                            ColorUtils.ClampByte(_ambiB)), _minBrightPct);
                        break;
                    }
                }
            }

            Color outColor = baseColor;

            if (AnyReactiveOverlay())
            {
                if (_pressKb || _pressMouse)
                {
                    bool mouseHit, kbHit, mouseHeld, kbHeld;
                    InputWatcher.PollPressState(out mouseHit, out kbHit, out mouseHeld, out kbHeld);
                    bool triggered = (_pressKb && kbHit) || (_pressMouse && mouseHit);
                    bool held = _pressHold && ((_pressKb && kbHeld) || (_pressMouse && mouseHeld));

                    if (triggered)
                    {
                        if (_pressColorMode == 1 || _pressColorMode == 2)
                            AdvancePressColor(triggerFlash: false);
                        else
                            _activePressColor = baseColor;

                        _pressTarget = 1.0;
                        if (_pressAttackPct <= 1)
                        {
                            _pressLevel = 1.0;
                            _pressTarget = held ? 1.0 : 0.0;
                        }
                    }

                    if (held)
                    {
                        // Keep color lit while key/button is held down
                        _pressTarget = 1.0;
                        if (_pressAttackPct <= 1) _pressLevel = 1.0;
                    }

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
                else
                {
                    _pressLevel = 0.0;
                    _pressTarget = 0.0;
                }

                if (_overlayAudio)
                {
                    float weighted = _audio.ReadWeightedLevel(_eqControl.Weights, _eqBandsLive);
                    _eqControl.SetSpectrum(_eqBandsLive);
                    UpdateAudioStatusText();

                    double target = Math.Min(1.0, weighted * (_audioGainPct / 100.0));
                    if (target > _audioLevel) _audioLevel += (target - _audioLevel) * 0.68;
                    else _audioLevel = Math.Max(0.0, _audioLevel - dt * 2.6);
                }
                else
                {
                    _audioLevel = 0.0;
                }

                // Keep backlight off when no press/audio trigger is active;
                // once triggered, baseColor already respects _minBrightPct.
                double baseMult = _overlayAudio ? _audioLevel : 0.0;
                Color audioCol = Color.FromArgb(
                    ColorUtils.ClampByte(baseColor.R * baseMult),
                    ColorUtils.ClampByte(baseColor.G * baseMult),
                    ColorUtils.ClampByte(baseColor.B * baseMult));

                Color pressSrc = (_pressColorMode == 1 || _pressColorMode == 2) ? _activePressColor : baseColor;
                Color pressCol = Color.FromArgb(
                    ColorUtils.ClampByte(pressSrc.R * _pressLevel),
                    ColorUtils.ClampByte(pressSrc.G * _pressLevel),
                    ColorUtils.ClampByte(pressSrc.B * _pressLevel));

                if (_pressColorMode == 1 || _pressColorMode == 2)
                {
                    outColor = Color.FromArgb(
                        Math.Max(audioCol.R, pressCol.R),
                        Math.Max(audioCol.G, pressCol.G),
                        Math.Max(audioCol.B, pressCol.B));
                }
                else
                {
                    double mult = Math.Max(_pressLevel, baseMult);
                    outColor = Color.FromArgb(
                        ColorUtils.ClampByte(baseColor.R * mult),
                        ColorUtils.ClampByte(baseColor.G * mult),
                        ColorUtils.ClampByte(baseColor.B * mult));
                }
            }

            ApplyFinalColor(outColor);
        }

        private Color SampleScreenDominant()
        {
            try
            {
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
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
                            ScreenNative.StretchBlt(
                                dstDc, 0, 0, sw, sh,
                                screenDc, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
                                ScreenNative.SRCCOPY);
                        }
                        finally { g.ReleaseHdc(dstDc); }
                    }
                }
                finally { ScreenNative.ReleaseDC(IntPtr.Zero, screenDc); }

                Array.Clear(_histCount, 0, 4096);
                Array.Clear(_histSumR, 0, 4096);
                Array.Clear(_histSumG, 0, 4096);
                Array.Clear(_histSumB, 0, 4096);

                var bd = _ambiSmall.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                int bestIdx = 0, bestCount = 0;
                try
                {
                    int stride = Math.Abs(bd.Stride);
                    Marshal.Copy(bd.Scan0, _ambiPixelBuf, 0, stride * sh);
                    for (int y = 0; y < sh; y++)
                    {
                        int row = y * stride;
                        for (int x = 0; x < sw; x++)
                        {
                            int idx = row + x * 3;
                            int b = _ambiPixelBuf[idx];
                            int g = _ambiPixelBuf[idx + 1];
                            int r = _ambiPixelBuf[idx + 2];
                            int bin = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                            int c = ++_histCount[bin];
                            _histSumR[bin] += r;
                            _histSumG[bin] += g;
                            _histSumB[bin] += b;
                            if (c > bestCount) { bestCount = c; bestIdx = bin; }
                        }
                    }
                }
                finally { _ambiSmall.UnlockBits(bd); }

                if (bestCount <= 0) return _staticColor;
                return Color.FromArgb(
                    _histSumR[bestIdx] / bestCount,
                    _histSumG[bestIdx] / bestCount,
                    _histSumB[bestIdx] / bestCount);
            }
            catch
            {
                return Color.FromArgb(ColorUtils.ClampByte(_ambiR), ColorUtils.ClampByte(_ambiG), ColorUtils.ClampByte(_ambiB));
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
                    int iv;
                    double dv;
                    if (k == "FineSpeed" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out dv))
                        _fineSpeedPct = Math.Max(1.0, Math.Min(100.0, dv));
                    else if (k == "SmoothPct" && int.TryParse(v, out iv))
                        _smoothPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "MaxBrightPct" && int.TryParse(v, out iv))
                        _maxBrightPct = Math.Max(10, Math.Min(100, iv));
                    else if (k == "MinBrightPct" && int.TryParse(v, out iv))
                        _minBrightPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "AudioGainPct" && int.TryParse(v, out iv))
                        _audioGainPct = Math.Max(100, Math.Min(400, iv));
                    else if (k == "PressKb" && int.TryParse(v, out iv))
                        _pressKb = (iv != 0);
                    else if (k == "PressMouse" && int.TryParse(v, out iv))
                        _pressMouse = (iv != 0);
                    else if (k == "PressHold" && int.TryParse(v, out iv))
                        _pressHold = (iv != 0);
                    else if (k == "PressAttackPct" && int.TryParse(v, out iv))
                        _pressAttackPct = Math.Max(0, Math.Min(100, iv));
                    else if (k == "PressDecayPct" && int.TryParse(v, out iv))
                        _pressDecayPct = Math.Max(5, Math.Min(100, iv));
                    else if (k == "PressColorMode" && int.TryParse(v, out iv))
                        _pressColorMode = Math.Max(0, Math.Min(2, iv));
                    else if (k == "EqBands")
                    {
                        string[] parts = v.Split(',');
                        for (int i = 0; i < _eqWeightsLoaded.Length && i < parts.Length; i++)
                        {
                            if (int.TryParse(parts[i], out iv))
                                _eqWeightsLoaded[i] = Math.Max(0f, Math.Min(2.0f, iv / 100.0f));
                        }
                    }
                }
            }
            catch { }
        }

        private static string ResolveSettingsPath(string appFolderName)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, appFolderName);
            string target = Path.Combine(dir, "settings.ini");
            try
            {
                Directory.CreateDirectory(dir);
                string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
                if (!File.Exists(target) && File.Exists(legacy))
                {
                    File.Copy(legacy, target, false);
                }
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
                    if (File.Exists(_settingsPath))
                        System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + _settingsPath + "\"");
                    else
                        System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Файл настроек:\n" + _settingsPath + "\n\n" + ex.Message, "Настройки", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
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

                File.WriteAllLines(_settingsPath, new[]
                {
                    "FineSpeed=" + _fineSpeedPct.ToString("0.#", CultureInfo.InvariantCulture),
                    "SmoothPct=" + _smoothPct,
                    "MaxBrightPct=" + _maxBrightPct,
                    "MinBrightPct=" + _minBrightPct,
                    "AudioGainPct=" + _audioGainPct,
                    "PressKb=" + (_pressKb ? 1 : 0),
                    "PressMouse=" + (_pressMouse ? 1 : 0),
                    "PressHold=" + (_pressHold ? 1 : 0),
                    "PressAttackPct=" + _pressAttackPct,
                    "PressDecayPct=" + _pressDecayPct,
                    "PressColorMode=" + _pressColorMode,
                    "EqBands=" + string.Join(",", eqParts)
                }, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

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
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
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
