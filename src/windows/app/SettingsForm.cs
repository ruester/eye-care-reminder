using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EyeCareReminder
{
    /// <summary>
    /// Dialog to configure the reminder interval, how long notifications stay, the
    /// language, and the monitor and corner of the notifications. Choosing a language translates
    /// the dialog right away.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly Label intervalLabel;
        private readonly NumericUpDown intervalInput;
        private readonly Label minutesLabel;
        private readonly Label intervalDefaultLabel;
        private readonly CheckBox autoHideCheckBox;
        private readonly NumericUpDown autoHideInput;
        private readonly Label secondsLabel;
        private readonly Label autoHideDefaultLabel;
        private readonly Label languageLabel;
        private readonly LanguageComboBox languageInput;
        private readonly Label monitorLabel;
        private readonly ComboBox monitorInput;
        private readonly IReadOnlyList<MonitorInfo> connectedMonitors;
        private readonly string storedMonitor;
        private IReadOnlyList<MonitorOption> monitorOptions = new MonitorOption[0];
        private int preselectedMonitorIndex;
        private readonly Label cornerLabel;
        private readonly ComboBox cornerInput;
        private readonly Button testButton;
        private readonly Button saveButton;
        private readonly Button cancelButton;

        // Forms and labels don't dispose an icon or font assigned to them: disposed in Dispose(bool).
        private readonly Icon formIcon;
        private readonly Font versionFont;

        /// <param name="showTestNotification">Shows a sample notification; receives the
        /// auto-hide time currently entered in the dialog in seconds (0 = never hide),
        /// the texts of the selected language, and the selected monitor and corner.</param>
        /// <param name="monitor">The stored monitor (see <see cref="Monitors"/>).</param>
        /// <param name="connectedMonitors">With one (or none), the monitor list only offers the primary monitor.</param>
        /// <param name="corner">The stored corner of the notifications.</param>
        public SettingsForm(int intervalMinutes, bool autoHide, int autoHideSeconds, Language language,
            string monitor, IReadOnlyList<MonitorInfo> connectedMonitors, Corner corner,
            Action<int, Texts, string, Corner> showTestNotification)
        {
            storedMonitor = monitor;
            this.connectedMonitors = connectedMonitors;
            formIcon = AppIcon.Load(SystemInformation.IconSize);
            Icon = formIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            Font = SystemFonts.MessageBoxFont;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12),
            };

            intervalLabel = new Label { AutoSize = true, Margin = new Padding(3, 3, 3, 9) };
            layout.Controls.Add(intervalLabel);

            intervalInput = new NumericUpDown
            {
                Minimum = Settings.MinIntervalMinutes,
                Maximum = Settings.MaxIntervalMinutes,
                Value = intervalMinutes,
                Width = 80,
            };
            minutesLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            layout.Controls.Add(Row(intervalInput, minutesLabel));

            intervalDefaultLabel = HintLabel();
            layout.Controls.Add(intervalDefaultLabel);

            autoHideCheckBox = new CheckBox
            {
                Checked = autoHide,
                AutoSize = true,
                Margin = new Padding(3, 15, 3, 9),
            };
            layout.Controls.Add(autoHideCheckBox);

            autoHideInput = new NumericUpDown
            {
                Minimum = Settings.MinAutoHideSeconds,
                Maximum = Settings.MaxAutoHideSeconds,
                Value = autoHideSeconds,
                Width = 80,
                Enabled = autoHide,
            };
            autoHideCheckBox.CheckedChanged += (s, e) => autoHideInput.Enabled = autoHideCheckBox.Checked;
            secondsLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            layout.Controls.Add(Row(autoHideInput, secondsLabel));

            autoHideDefaultLabel = HintLabel();
            layout.Controls.Add(autoHideDefaultLabel);

            languageLabel = new Label { AutoSize = true, Margin = new Padding(3, 15, 3, 9) };
            layout.Controls.Add(languageLabel);
            languageInput = new LanguageComboBox { SelectedLanguage = language };
            languageInput.SelectedIndexChanged += (s, e) => ApplyTexts(SelectedLanguage.Texts);
            layout.Controls.Add(languageInput);

            monitorLabel = new Label { AutoSize = true, Margin = new Padding(3, 15, 3, 9) };
            layout.Controls.Add(monitorLabel);
            monitorInput = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            layout.Controls.Add(monitorInput);

            cornerLabel = new Label { AutoSize = true, Margin = new Padding(3, 15, 3, 9) };
            layout.Controls.Add(cornerLabel);
            cornerInput = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            layout.Controls.Add(cornerInput);
            FillCorners(language.Texts, corner);

            // Shows a sample reminder with the entered values without affecting the timer.
            testButton = new Button { AutoSize = true };
            testButton.Click += (s, e) => showTestNotification(AutoHide ? AutoHideSeconds : 0, SelectedLanguage.Texts, Monitor, Corner);
            saveButton = new Button { DialogResult = DialogResult.OK, AutoSize = true };
            cancelButton = new Button { DialogResult = DialogResult.Cancel, AutoSize = true };
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty,
            };
            buttons.Controls.Add(testButton);
            buttons.Controls.Add(saveButton);
            buttons.Controls.Add(cancelButton);

            // Bottom row: the installed version, small and gray, at the left; the buttons at the right.
            var versionLabel = new Label
            {
                AutoSize = true,
                Text = AppVersion.Display(AppVersion.Current),
                ForeColor = SystemColors.GrayText,
                Font = versionFont = new Font(Font.FontFamily, Font.SizeInPoints - 1),
                Anchor = AnchorStyles.Left,
            };
            var bottom = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 12, 0, 0),
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(versionLabel, 0, 0);
            bottom.Controls.Add(buttons, 1, 0);
            layout.Controls.Add(bottom);

            Controls.Add(layout);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            ApplyTexts(language.Texts);
        }

        public int IntervalMinutes => (int)intervalInput.Value;

        public bool AutoHide => autoHideCheckBox.Checked;

        public int AutoHideSeconds => (int)autoHideInput.Value;

        public Language SelectedLanguage => languageInput.SelectedLanguage;

        /// <summary>
        /// The selected monitor; the stored one while the preselected entry is unchanged (keeps
        /// "primary" and a stored monitor that is not connected right now).
        /// </summary>
        public string Monitor => monitorInput.SelectedIndex == preselectedMonitorIndex || monitorInput.SelectedIndex < 0
            ? storedMonitor
            : monitorOptions[monitorInput.SelectedIndex].Id;

        /// <summary>Clicks "Test notification" (tests).</summary>
        internal void ClickTestNotification() => testButton.PerformClick();

        public Corner Corner => Corners.All[System.Math.Max(0, cornerInput.SelectedIndex)];

        private void ApplyTexts(Texts texts)
        {
            Text = texts.SettingsTitle;
            intervalLabel.Text = texts.IntervalLabel;
            minutesLabel.Text = texts.MinutesUnit;
            intervalDefaultLabel.Text = string.Format(texts.IntervalDefault, texts.FormatMinutes(Settings.DefaultIntervalMinutes));
            autoHideCheckBox.Text = texts.AutoHideLabel;
            secondsLabel.Text = texts.SecondsUnit;
            autoHideDefaultLabel.Text = string.Format(texts.AutoHideDefault,
                texts.FormatSeconds(Settings.DefaultAutoHideSeconds), texts.FormatMinutes(Settings.MaxAutoHideSeconds / 60));
            languageLabel.Text = texts.LanguageLabel;
            monitorLabel.Text = texts.MonitorLabel;
            FillMonitors(texts);
            cornerLabel.Text = texts.CornerLabel;
            FillCorners(texts, Corner);
            testButton.Text = texts.TestNotification;
            saveButton.Text = texts.Save;
            cancelButton.Text = texts.Cancel;
        }

        /// <summary>(Re)fills the monitor list in the given language, keeping the selection.</summary>
        private void FillMonitors(Texts texts)
        {
            bool first = monitorOptions.Count == 0;
            int selectedIndex = monitorInput.SelectedIndex;
            monitorOptions = Monitors.Options(connectedMonitors, texts);
            if (first)
            {
                preselectedMonitorIndex = Monitors.SelectedIndex(connectedMonitors, storedMonitor);
                selectedIndex = preselectedMonitorIndex;
            }
            monitorInput.BeginUpdate();
            monitorInput.Items.Clear();
            monitorInput.Items.AddRange(monitorOptions.ToArray<object>());
            monitorInput.SelectedIndex = System.Math.Min(System.Math.Max(0, selectedIndex), monitorOptions.Count - 1);
            int widest = monitorOptions.Max(option => TextRenderer.MeasureText(option.Text, monitorInput.Font).Width);
            monitorInput.Width = widest + SystemInformation.VerticalScrollBarWidth + 12;
            monitorInput.EndUpdate();
        }

        /// <summary>(Re)fills the corner list in the given language and selects <paramref name="selected"/>.</summary>
        private void FillCorners(Texts texts, Corner selected)
        {
            var names = Corners.All.Select(corner => Corners.Text(corner, texts)).ToArray();
            cornerInput.BeginUpdate();
            cornerInput.Items.Clear();
            cornerInput.Items.AddRange(names.ToArray<object>());
            cornerInput.SelectedIndex = Corners.All.ToList().IndexOf(selected);
            int widest = names.Max(name => TextRenderer.MeasureText(name, cornerInput.Font).Width);
            cornerInput.Width = widest + SystemInformation.VerticalScrollBarWidth + 12;
            cornerInput.EndUpdate();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                // After the controls that use them.
                formIcon.Dispose();
                versionFont.Dispose();
            }
        }

        private static FlowLayoutPanel Row(Control input, Label unit)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            row.Controls.Add(input);
            row.Controls.Add(unit);
            return row;
        }

        private static Label HintLabel() => new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(3, 6, 3, 3),
        };
    }
}
