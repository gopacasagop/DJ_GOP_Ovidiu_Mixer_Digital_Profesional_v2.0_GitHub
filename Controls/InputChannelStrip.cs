using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DJGopMixer.Audio;
using DJGopMixer.Forms;
using DJGopMixer.Models;

namespace DJGopMixer.Controls
{
    public class InputChannelStrip : Panel
    {
        private readonly AudioEngine _engine;
        public AudioDeviceInfo Device { get; }
        private readonly List<AudioDeviceInfo> _availableOutputs;
        private readonly InputCardSettings _cfg;

        private readonly Label _lblName;
        private readonly ReactiveGlowPanel _meterBox;
        private readonly StudioVuMeter _vuL;
        private readonly StudioVuMeter _vuR;
        private readonly StudioFader _fader;
        private readonly Label _lblVol;
        private readonly Button _btnMute;
        private readonly Button _btnRoute;

        private bool _lastMuted;
        private ColorTheme _theme;

        public InputChannelStrip(AudioEngine engine, AudioDeviceInfo device, List<AudioDeviceInfo> availableOutputs, ColorTheme theme)
        {
            _engine = engine;
            Device = device;
            _availableOutputs = availableOutputs;
            _theme = theme;
            _cfg = engine.Settings.GetOrCreateInput(device.Id);

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

            Dock = DockStyle.Fill;
            Margin = new Padding(2);
            BackColor = device.IsActive ? Color.FromArgb(24, 22, 38) : Color.FromArgb(14, 16, 22);
            BorderStyle = BorderStyle.FixedSingle;

            Color accent = device.Category switch
            {
                InputDeviceCategory.Microphone => Color.FromArgb(244, 63, 94),
                InputDeviceCategory.LineInAux => Color.FromArgb(251, 191, 36),
                InputDeviceCategory.StereoMix => Color.FromArgb(168, 85, 247),
                _ => Color.FromArgb(148, 163, 184)
            };

            string badgeText = device.Category switch
            {
                InputDeviceCategory.Microphone => "MIC",
                InputDeviceCategory.LineInAux => "LINE / AUX",
                InputDeviceCategory.StereoMix => "STEREO MIX",
                _ => "INTRARE"
            };

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(12, 14, 24)
            };

            var lblBadge = new Label
            {
                Text = badgeText + (device.IsActive ? "" : " (OFF)"),
                Location = new Point(4, 2),
                Size = new Size(120, 13),
                Font = new Font("Consolas", 6.6f, FontStyle.Bold),
                ForeColor = device.IsActive ? accent : Color.FromArgb(100, 116, 139)
            };

            string shortDefault = AudioEngine.ShortenInputName(device.Name, device.Category);
            string displayName = string.IsNullOrWhiteSpace(_cfg.CustomName) ? shortDefault : _cfg.CustomName;
            _lblName = new Label
            {
                Text = displayName,
                Location = new Point(3, 15),
                Size = new Size(120, 27),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Segoe UI", 6.6f, FontStyle.Bold),
                ForeColor = device.IsActive ? Color.White : Color.FromArgb(100, 116, 139),
                Cursor = Cursors.Hand
            };
            new ToolTip().SetToolTip(_lblName, $"{device.Name}\n(Dublu-click pentru redenumire)");
            _lblName.DoubleClick += (s, e) => PromptRename(shortDefault);

            header.Controls.Add(lblBadge);
            header.Controls.Add(_lblName);

            // Top Boost / Jack state panel
            var topCtrl = new Panel { Dock = DockStyle.Top, Height = 26, Padding = new Padding(3, 2, 3, 2) };
            if (device.Category == InputDeviceCategory.Microphone)
            {
                var btnBoost = new Button
                {
                    Text = device.HasHardwareBoost
                        ? $"HW +{device.HardwareBoostCurrentDb:0}dB"
                        : $"Gain +{_cfg.DigitalBoostDb:0}dB",
                    Dock = DockStyle.Fill,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(65, 22, 36),
                    ForeColor = Color.White,
                    Font = new Font("Consolas", 6.8f, FontStyle.Bold),
                    Enabled = device.IsActive
                };
                btnBoost.Click += (s, e) =>
                {
                    if (device.HasHardwareBoost)
                    {
                        float next = device.HardwareBoostCurrentDb + device.HardwareBoostStepDb;
                        if (next > device.HardwareBoostMaxDb) next = device.HardwareBoostMinDb;
                        if (_engine.SetHardwareBoost(device.Id, next))
                        {
                            device.HardwareBoostCurrentDb = next;
                            btnBoost.Text = $"HW +{next:0}dB";
                        }
                    }
                    else
                    {
                        float next = _cfg.DigitalBoostDb + 5f;
                        if (next > 20f) next = 0f;
                        _engine.SetInputDigitalBoost(device.Id, next);
                        btnBoost.Text = $"Gain +{next:0}dB";
                    }
                };
                topCtrl.Controls.Add(btnBoost);
            }
            else
            {
                var lblState = new Label
                {
                    Text = device.IsActive ? "● Jack conectat" : "○ Fără jack",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 6.8f, FontStyle.Italic),
                    ForeColor = device.IsActive ? Color.FromArgb(74, 222, 128) : Color.FromArgb(100, 116, 139)
                };
                topCtrl.Controls.Add(lblState);
            }

            // Bottom panel (Vol %, Mute, Route)
            var botCtrl = new Panel { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(3, 2, 3, 2) };

            float initVol = device.IsActive ? engine.GetDeviceVolume(device.Id, false) : 0f;
            _lblVol = new Label
            {
                Text = device.IsActive ? $"{(int)Math.Round(initVol * 100)}%" : "--%",
                Dock = DockStyle.Top,
                Height = 14,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 8f, FontStyle.Bold),
                ForeColor = accent
            };

            _btnMute = new Button
            {
                Dock = DockStyle.Top,
                Height = 21,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 6.8f, FontStyle.Bold),
                Enabled = device.IsActive
            };
            _btnMute.Click += (s, e) =>
            {
                bool cur = _engine.GetDeviceMute(device.Id, false);
                _engine.SetDeviceMute(device.Id, false, !cur);
                UpdateMuteStyle(!cur);
            };

            var spacer = new Panel { Dock = DockStyle.Top, Height = 2 };

            _btnRoute = new Button
            {
                Dock = DockStyle.Top,
                Height = 22,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 6.8f, FontStyle.Bold),
                Enabled = device.IsActive
            };
            UpdateRouteBtnText();
            _btnRoute.Click += (s, e) => ShowRouteMenu();

            botCtrl.Controls.Add(_btnRoute);
            botCtrl.Controls.Add(spacer);
            botCtrl.Controls.Add(_btnMute);
            botCtrl.Controls.Add(_lblVol);

            // Center reactive glow meter box
            _meterBox = new ReactiveGlowPanel
            {
                Dock = DockStyle.Fill,
                GlowEnabled = engine.Settings.ReactiveBorderGlow && device.IsActive
            };

            _vuL = new StudioVuMeter { ChannelLabel = "L" };
            _vuR = new StudioVuMeter { ChannelLabel = "R" };
            _fader = new StudioFader
            {
                AccentColor = accent,
                Enabled = device.IsActive,
                Value = initVol
            };
            // Fix CS8602: _lblVol is already initialized above
            _fader.ValueChanged += (s, v) =>
            {
                _lblVol.Text = $"{(int)Math.Round(v * 100)}%";
                _engine.SetDeviceVolume(device.Id, false, v);
            };

            _meterBox.Controls.Add(_vuL);
            _meterBox.Controls.Add(_fader);
            _meterBox.Controls.Add(_vuR);
            _meterBox.Resize += (s, e) => LayoutMeters();

            Controls.Add(_meterBox);
            Controls.Add(botCtrl);
            Controls.Add(topCtrl);
            Controls.Add(header);

            _lastMuted = device.IsActive && engine.GetDeviceMute(device.Id, false);
            UpdateMuteStyle(_lastMuted);
        }

        private void PromptRename(string shortDefault)
        {
            using var dlg = new RenameDialog(_cfg.CustomName ?? shortDefault, Device.Name);
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                _cfg.CustomName = string.IsNullOrWhiteSpace(dlg.EnteredName) ? null : dlg.EnteredName;
                _lblName.Text = _cfg.CustomName ?? shortDefault;
                _engine.SaveSettings();
            }
        }

        private void LayoutMeters()
        {
            int w = _meterBox.ClientSize.Width;
            int h = Math.Max(40, _meterBox.ClientSize.Height - 6);
            int vuW = Math.Clamp(w / 6, 10, 15);
            int fadW = Math.Clamp(w / 3, 24, 38);
            int gap = Math.Clamp((w - vuW * 2 - fadW) / 4, 2, 10);
            int totalW = vuW * 2 + fadW + gap * 2;
            int startX = Math.Max(2, (w - totalW) / 2);

            _vuL.SetBounds(startX, 3, vuW, h);
            _fader.SetBounds(startX + vuW + gap, 3, fadW, h);
            _vuR.SetBounds(startX + vuW + gap + fadW + gap, 3, vuW, h);
        }

        public void ApplyTheme(ColorTheme theme, bool glowEnabled)
        {
            _theme = theme;
            _meterBox.GlowEnabled = glowEnabled && Device.IsActive;
        }

        public void UpdateFromSnapshot(in LiveMeterSnapshot snap)
        {
            if (!Device.IsActive) return;
            _vuL.SetLevel(snap.Left);
            _vuR.SetLevel(snap.Right);

            float peak = MathF.Max(snap.Left, snap.Right);
            float glow = peak > 0.01f ? MathF.Pow(Math.Clamp(peak, 0f, 1f), 0.65f) : 0f;
            _meterBox.SetGlow(_theme.Glow, glow);

            if (snap.Muted != _lastMuted)
            {
                _lastMuted = snap.Muted;
                UpdateMuteStyle(snap.Muted);
            }
        }

        private void ShowRouteMenu()
        {
            var menu = new ContextMenuStrip
            {
                BackColor = Color.FromArgb(18, 24, 38),
                ForeColor = Color.White
            };

            var activeOuts = _availableOutputs.Where(o => o.IsActive).ToList();
            if (activeOuts.Count == 0)
            {
                menu.Items.Add("Nicio placă de ieșire activă").Enabled = false;
            }
            else
            {
                menu.Items.Add(new ToolStripMenuItem("Trimite sunetul către:") { Enabled = false });
                menu.Items.Add(new ToolStripSeparator());

                foreach (var o in activeOuts)
                {
                    var oCfg = _engine.Settings.GetOrCreateOutput(o.Id);
                    string label = string.IsNullOrWhiteSpace(oCfg.CustomName) ? o.Name : oCfg.CustomName;
                    var item = new ToolStripMenuItem(label) { Checked = _cfg.RoutedOutputIds.Contains(o.Id) };
                    string outId = o.Id;
                    item.Click += (s, e) =>
                    {
                        var list = new List<string>(_cfg.RoutedOutputIds);
                        if (list.Contains(outId)) list.Remove(outId);
                        else list.Add(outId);
                        _engine.SetInputRoutes(Device.Id, list);
                        UpdateRouteBtnText();
                    };
                    menu.Items.Add(item);
                }

                menu.Items.Add(new ToolStripSeparator());
                var clear = new ToolStripMenuItem("Oprește toate rutările");
                clear.Click += (s, e) =>
                {
                    _engine.SetInputRoutes(Device.Id, new List<string>());
                    UpdateRouteBtnText();
                };
                menu.Items.Add(clear);
            }

            menu.Show(_btnRoute, new Point(0, _btnRoute.Height));
        }

        private void UpdateRouteBtnText()
        {
            int n = _cfg.RoutedOutputIds.Count;
            _btnRoute.Text = n > 0 ? $"-> Rutat ({n})" : "-> Ruteaza...";
            _btnRoute.BackColor = n > 0 ? Color.FromArgb(126, 34, 206) : Color.FromArgb(30, 41, 59);
        }

        private void UpdateMuteStyle(bool muted)
        {
            _btnMute.Text = muted ? "OFF (MUTED)" : "ON";
            _btnMute.BackColor = muted ? Color.FromArgb(185, 28, 28) : Color.FromArgb(22, 101, 52);
        }
    }
}
