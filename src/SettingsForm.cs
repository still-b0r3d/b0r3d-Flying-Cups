using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace FlyingCups
{
    sealed class SettingsForm : Form
    {
        readonly Settings workingSettings;
        readonly GroupBox previewGroup;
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
        readonly ComboBox clockCombo;
        readonly CheckBox spinCupsCheck;
        readonly CheckBox mixedColorsCheck;
        readonly CheckBox ruckusCameoCheck;
        readonly CheckBox scanLinesCheck;
        readonly CheckBox bigSkyCheck;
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
            previewGroup = new GroupBox();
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

            monitorCombo = AddComboRow(grid, row++, "Monitors:", "All monitors", "Primary monitor only");
            clockCombo = AddComboRow(grid, row++, "Clock:", "Off", "On the primary monitor", "On all monitors");

            spinCupsCheck = AddCheckRow(grid, row++, "Spin cups as they fly");
            mixedColorsCheck = AddCheckRow(grid, row++, "Cups in mixed colors");
            ruckusCameoCheck = AddCheckRow(grid, row++, "Rare Ruckus cameo (deep-space cat sighting)");
            scanLinesCheck = AddCheckRow(grid, row++, "Scan lines, like on an old monitor");
            bigSkyCheck = AddCheckRow(grid, row++, "One big sky across all monitors (beta)");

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
            clockCombo.SelectedIndexChanged += OnControlChanged;
            spinCupsCheck.CheckedChanged += OnControlChanged;
            mixedColorsCheck.CheckedChanged += OnControlChanged;
            ruckusCameoCheck.CheckedChanged += OnRuckusChanged;
            scanLinesCheck.CheckedChanged += OnControlChanged;
            bigSkyCheck.CheckedChanged += OnControlChanged;

            SyncControlsFromSettings();
        }

        public Settings ResultSettings { get { return workingSettings.Clone(); } }

        // On a small screen with big text the window can be taller than the room there is, and its buttons
        // would be out of reach. Then the preview gives way.
        protected override void OnLoad(EventArgs e)
        {
            ShrinkToFit(Screen.FromControl(this).WorkingArea.Height);
            base.OnLoad(e);
        }

        internal void ShrinkToFit(int room)
        {
            int tooTall = Height - room;
            if (tooTall <= 0) return;
            previewGroup.MinimumSize = new Size(previewGroup.MinimumSize.Width, 0);
            previewGroup.Height = Math.Max(previewGroup.Height / 3, previewGroup.Height - tooTall);
        }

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

        static ComboBox AddComboRow(TableLayoutPanel grid, int row, string labelText, params string[] choices)
        {
            var label = new Label();
            label.Text = labelText;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            label.Margin = new Padding(0, 4, 8, 4);

            var combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Items.AddRange(choices);
            combo.Dock = DockStyle.Fill;
            combo.Margin = new Padding(0, 4, 0, 4);

            grid.Controls.Add(label, 0, row);
            grid.Controls.Add(combo, 1, row);
            grid.SetColumnSpan(combo, 2);
            return combo;
        }

        static CheckBox AddCheckRow(TableLayoutPanel grid, int row, string text)
        {
            var check = new CheckBox();
            check.Text = text;
            check.AutoSize = true;
            check.Margin = new Padding(0, 3, 0, 2);
            grid.Controls.Add(check, 0, row);
            grid.SetColumnSpan(check, 3);
            return check;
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
                clockCombo.SelectedIndex = (int)workingSettings.Clock;
                spinCupsCheck.Checked = workingSettings.SpinCups;
                mixedColorsCheck.Checked = workingSettings.MixedColors;
                ruckusCameoCheck.Checked = workingSettings.RuckusCameo;
                scanLinesCheck.Checked = workingSettings.ScanLines;
                bigSkyCheck.Checked = workingSettings.BigSky;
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

            // With a single monitor there is nothing to join.
            bigSkyCheck.Enabled = workingSettings.MultiMonitor == MultiMonitorMode.All;
        }

        void PullSettingsFromControls()
        {
            workingSettings.CupCount = cupCountSlider.Value;
            workingSettings.Speed = speedSlider.Value;
            workingSettings.StarDensity = starDensitySlider.Value;
            workingSettings.CupSize = cupSizeSlider.Value;
            workingSettings.MultiMonitor = monitorCombo.SelectedIndex == 1 ? MultiMonitorMode.PrimaryOnly : MultiMonitorMode.All;
            workingSettings.Clock = (ClockPlace)clockCombo.SelectedIndex;
            workingSettings.SpinCups = spinCupsCheck.Checked;
            workingSettings.MixedColors = mixedColorsCheck.Checked;
            workingSettings.RuckusCameo = ruckusCameoCheck.Checked;
            workingSettings.ScanLines = scanLinesCheck.Checked;
            workingSettings.BigSky = bigSkyCheck.Checked;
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
            readonly Flight flight;
            readonly StarfieldRenderer renderer = new StarfieldRenderer();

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

                flight = new Flight(new StarfieldEngine(340, 160, settings));
                flight.Moved += Invalidate;
                flight.Start();
            }

            public void ApplySettings(Settings settings)
            {
                flight.Engine.ApplySettings(settings);
            }

            public void TriggerRuckusPreview()
            {
                flight.Engine.TriggerRuckusCameoNow();
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (flight != null && ClientSize.Width > 0 && ClientSize.Height > 0)
                    flight.Engine.Resize(ClientSize.Width, ClientSize.Height);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // Fully painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                renderer.Render(e.Graphics, flight.Engine);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    flight.Dispose();
                    renderer.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
