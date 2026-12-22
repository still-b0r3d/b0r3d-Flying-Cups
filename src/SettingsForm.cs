using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace FlyingCups
{
    sealed class SettingsForm : Form
    {
        readonly Settings workingSettings;
        readonly PreviewPanel previewPanel;
        readonly TrackBar cupCountSlider;
        readonly Label cupCountValue;
        readonly TrackBar speedSlider;
        readonly Label speedValue;
        readonly TrackBar starDensitySlider;
        readonly Label starDensityValue;
        readonly TrackBar cupSizeSlider;
        readonly Label cupSizeValue;
        readonly ComboBox monitorCombo;
        readonly CheckBox spinCupsCheck;
        readonly CheckBox ruckusCameoCheck;
        readonly Icon appIcon;
        bool syncingUi;

        public SettingsForm(Settings initialSettings)
        {
            this.workingSettings = (initialSettings ?? new Settings()).Clone();

            Text = "b0r3d Flying Cups Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.Font;
            Font = SystemFonts.MessageBoxFont;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            appIcon = Resources.LoadAppIcon();
            if (appIcon != null)
                Icon = appIcon;

            var root = new TableLayoutPanel();
            root.ColumnCount = 1;
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            root.Dock = DockStyle.Fill;

            // Live mini-preview box framed like a classic CRT monitor inset
            var previewGroup = new GroupBox();
            previewGroup.Text = "Live Preview";
            previewGroup.AutoSize = false;
            previewGroup.Height = 188;
            previewGroup.MinimumSize = new Size(360, 188);
            previewGroup.Dock = DockStyle.Fill;
            previewGroup.Padding = new Padding(10, 6, 10, 10);

            previewPanel = new PreviewPanel(workingSettings);
            previewPanel.BorderStyle = BorderStyle.Fixed3D;
            previewPanel.Dock = DockStyle.Fill;
            previewGroup.Controls.Add(previewPanel);
            root.Controls.Add(previewGroup);

            // Settings controls group
            var optionsGroup = new GroupBox();
            optionsGroup.Text = "Starfield && Flying Cups";
            optionsGroup.AutoSize = true;
            optionsGroup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            optionsGroup.Dock = DockStyle.Fill;
            optionsGroup.Padding = new Padding(10, 8, 10, 8);
            optionsGroup.Margin = new Padding(0, 8, 0, 8);

            var grid = new TableLayoutPanel();
            grid.ColumnCount = 3;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.Dock = DockStyle.Fill;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));

            int row = 0;
            AddSliderRow(grid, row++, "Flying Cups:", Settings.MinCupCount, Settings.MaxCupCount, 1, 1, 2, out cupCountSlider, out cupCountValue);
            AddSliderRow(grid, row++, "Speed:", Settings.MinSpeed, Settings.MaxSpeed, 25, 5, 25, out speedSlider, out speedValue);
            AddSliderRow(grid, row++, "Star Density:", Settings.MinStarDensity, Settings.MaxStarDensity, 25, 10, 25, out starDensitySlider, out starDensityValue);
            AddSliderRow(grid, row++, "Cup Size:", Settings.MinCupSize, Settings.MaxCupSize, 10, 5, 20, out cupSizeSlider, out cupSizeValue);

            var monitorLabel = new Label();
            monitorLabel.Text = "Monitors:";
            monitorLabel.AutoSize = true;
            monitorLabel.Anchor = AnchorStyles.Left;
            monitorLabel.Margin = new Padding(0, 8, 8, 6);

            monitorCombo = new ComboBox();
            monitorCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            monitorCombo.Items.Add("All monitors");
            monitorCombo.Items.Add("Primary monitor only");
            monitorCombo.Dock = DockStyle.Fill;
            monitorCombo.Margin = new Padding(0, 6, 0, 6);

            grid.Controls.Add(monitorLabel, 0, row);
            grid.Controls.Add(monitorCombo, 1, row);
            grid.SetColumnSpan(monitorCombo, 2);
            row++;

            spinCupsCheck = new CheckBox();
            spinCupsCheck.Text = "Spin cups as they fly";
            spinCupsCheck.AutoSize = true;
            spinCupsCheck.Margin = new Padding(0, 6, 0, 2);
            grid.Controls.Add(spinCupsCheck, 0, row);
            grid.SetColumnSpan(spinCupsCheck, 3);
            row++;

            ruckusCameoCheck = new CheckBox();
            ruckusCameoCheck.Text = "Rare Ruckus cameo (deep-space cat sighting)";
            ruckusCameoCheck.AutoSize = true;
            ruckusCameoCheck.Margin = new Padding(0, 2, 0, 4);
            grid.Controls.Add(ruckusCameoCheck, 0, row);
            grid.SetColumnSpan(ruckusCameoCheck, 3);

            optionsGroup.Controls.Add(grid);
            root.Controls.Add(optionsGroup);

            // Button bar
            var buttonRow = new TableLayoutPanel();
            buttonRow.ColumnCount = 4;
            buttonRow.AutoSize = true;
            buttonRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonRow.Dock = DockStyle.Fill;
            buttonRow.Margin = new Padding(0, 2, 0, 8);
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var resetButton = new Button();
            resetButton.Text = "Reset Defaults";
            resetButton.Size = new Size(104, 27);
            resetButton.Margin = new Padding(0, 0, 0, 0);
            resetButton.Click += OnResetDefaults;

            var okButton = new Button();
            okButton.Text = "OK";
            okButton.Size = new Size(78, 27);
            okButton.Margin = new Padding(0, 0, 6, 0);
            okButton.Click += OnOkClick;

            var cancelButton = new Button();
            cancelButton.Text = "Cancel";
            cancelButton.Size = new Size(78, 27);
            cancelButton.Margin = new Padding(0, 0, 0, 0);
            cancelButton.DialogResult = DialogResult.Cancel;

            buttonRow.Controls.Add(resetButton, 0, 0);
            buttonRow.Controls.Add(okButton, 2, 0);
            buttonRow.Controls.Add(cancelButton, 3, 0);
            root.Controls.Add(buttonRow);

            AcceptButton = okButton;
            CancelButton = cancelButton;

            // Version / Build footer
            var footer = new LinkLabel();
            string footerText = "b0r3d Flying Cups v" + Program.Version + " \u2014 Build: " + BuildInfo.Commit + " \u00B7 b0r3d.org";
            footer.Text = footerText;
            footer.AutoSize = true;
            footer.ForeColor = SystemColors.GrayText;
            footer.LinkColor = SystemColors.HotTrack;
            footer.ActiveLinkColor = SystemColors.Highlight;
            footer.LinkBehavior = LinkBehavior.HoverUnderline;
            footer.Margin = new Padding(0, 0, 0, 0);
            int linkStart = footerText.IndexOf("b0r3d.org", StringComparison.Ordinal);
            if (linkStart >= 0)
                footer.Links.Add(linkStart, "b0r3d.org".Length, "https://b0r3d.org");
            footer.LinkClicked += OnFooterLinkClicked;
            root.Controls.Add(footer);

            Controls.Add(root);

            // Wire live change events
            cupCountSlider.ValueChanged += OnControlChanged;
            speedSlider.ValueChanged += OnControlChanged;
            starDensitySlider.ValueChanged += OnControlChanged;
            cupSizeSlider.ValueChanged += OnControlChanged;
            monitorCombo.SelectedIndexChanged += OnControlChanged;
            spinCupsCheck.CheckedChanged += OnControlChanged;
            ruckusCameoCheck.CheckedChanged += OnRuckusChanged;

            SyncControlsFromSettings();
        }

        public Settings ResultSettings { get { return workingSettings.Clone(); } }

        static void AddSliderRow(
            TableLayoutPanel grid,
            int row,
            string labelText,
            int min,
            int max,
            int tickFreq,
            int smallChange,
            int largeChange,
            out TrackBar slider,
            out Label readout)
        {
            var label = new Label();
            label.Text = labelText;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            label.Margin = new Padding(0, 6, 8, 2);

            slider = new TrackBar();
            slider.Minimum = min;
            slider.Maximum = max;
            slider.TickFrequency = tickFreq;
            slider.SmallChange = smallChange;
            slider.LargeChange = largeChange;
            slider.TickStyle = TickStyle.None;
            slider.AutoSize = false;
            slider.Height = 26;
            slider.Dock = DockStyle.Fill;
            slider.Margin = new Padding(0, 4, 4, 0);

            readout = new Label();
            readout.AutoSize = false;
            readout.TextAlign = ContentAlignment.MiddleRight;
            readout.Dock = DockStyle.Fill;
            readout.Margin = new Padding(0, 4, 0, 2);

            grid.Controls.Add(label, 0, row);
            grid.Controls.Add(slider, 1, row);
            grid.Controls.Add(readout, 2, row);
        }

        void SyncControlsFromSettings()
        {
            syncingUi = true;
            try
            {
                workingSettings.Clamp();
                cupCountSlider.Value = workingSettings.CupCount;
                speedSlider.Value = workingSettings.Speed;
                starDensitySlider.Value = workingSettings.StarDensity;
                cupSizeSlider.Value = workingSettings.CupSize;
                monitorCombo.SelectedIndex = workingSettings.MultiMonitor == MultiMonitorMode.PrimaryOnly ? 1 : 0;
                spinCupsCheck.Checked = workingSettings.SpinCups;
                ruckusCameoCheck.Checked = workingSettings.RuckusCameo;
                UpdateReadouts();
                previewPanel.ApplySettings(workingSettings);
            }
            finally
            {
                syncingUi = false;
            }
        }

        void UpdateReadouts()
        {
            cupCountValue.Text = workingSettings.CupCount.ToString();
            speedValue.Text = workingSettings.Speed + "%";
            starDensityValue.Text = workingSettings.StarDensity + "%";
            cupSizeValue.Text = workingSettings.CupSize + "%";
        }

        void PullSettingsFromControls()
        {
            workingSettings.CupCount = cupCountSlider.Value;
            workingSettings.Speed = speedSlider.Value;
            workingSettings.StarDensity = starDensitySlider.Value;
            workingSettings.CupSize = cupSizeSlider.Value;
            workingSettings.MultiMonitor = monitorCombo.SelectedIndex == 1 ? MultiMonitorMode.PrimaryOnly : MultiMonitorMode.All;
            workingSettings.SpinCups = spinCupsCheck.Checked;
            workingSettings.RuckusCameo = ruckusCameoCheck.Checked;
            workingSettings.Clamp();
            UpdateReadouts();
            previewPanel.ApplySettings(workingSettings);
        }

        void OnControlChanged(object sender, EventArgs e)
        {
            if (syncingUi) return;
            PullSettingsFromControls();
        }

        void OnRuckusChanged(object sender, EventArgs e)
        {
            if (syncingUi) return;
            PullSettingsFromControls();
            if (workingSettings.RuckusCameo)
                previewPanel.TriggerRuckusPreview();
        }

        void OnResetDefaults(object sender, EventArgs e)
        {
            workingSettings.ResetDefaults();
            SyncControlsFromSettings();
        }

        void OnOkClick(object sender, EventArgs e)
        {
            PullSettingsFromControls();
            try
            {
                workingSettings.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "Could not save settings:\r\n" + ex.Message,
                    "b0r3d Flying Cups",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        void OnFooterLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string url = e.Link.LinkData as string;
            if (string.IsNullOrEmpty(url)) return;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (appIcon != null) appIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        sealed class PreviewPanel : Panel
        {
            readonly StarfieldEngine engine;
            readonly StarfieldRenderer renderer;
            readonly Timer timer;
            readonly Stopwatch clock;
            long lastTicks;

            public PreviewPanel(Settings settings)
            {
                BackColor = Color.Black;
                DoubleBuffered = true;
                SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.Opaque,
                    true);
                UpdateStyles();

                engine = new StarfieldEngine(340, 160, settings);
                renderer = new StarfieldRenderer();
                clock = Stopwatch.StartNew();
                lastTicks = clock.ElapsedTicks;

                timer = new Timer();
                timer.Interval = StarfieldRenderer.FrameInterval;
                timer.Tick += OnTick;
                timer.Start();
            }

            public void ApplySettings(Settings settings)
            {
                engine.ApplySettings(settings);
            }

            public void TriggerRuckusPreview()
            {
                engine.TriggerRuckusCameoNow();
            }

            void OnTick(object sender, EventArgs e)
            {
                long now = clock.ElapsedTicks;
                double dt = (double)(now - lastTicks) / Stopwatch.Frequency;
                lastTicks = now;
                engine.Step(dt);
                Invalidate();
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (engine != null && ClientSize.Width > 0 && ClientSize.Height > 0)
                    engine.Resize(ClientSize.Width, ClientSize.Height);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // Fully painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                renderer.Render(e.Graphics, engine);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (timer != null)
                    {
                        timer.Stop();
                        timer.Dispose();
                    }
                    if (renderer != null)
                        renderer.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
