using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EyeCareReminder
{
    /// <summary>
    /// Dialog to configure the reminder interval, how long notifications stay, the
    /// language, and the monitor and corner of the notifications, with the update status (and
    /// "Update now" once an update is downloaded). Choosing a language translates the dialog
    /// right away.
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
        private readonly Label updatesLabel;
        private readonly Label updateStatusLabel;
        private readonly Button updateButton;
        private readonly FlowLayoutPanel updateRow;
        private readonly Updater updater;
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
        /// <param name="updater">Its state is shown (and kept current) in the update section; null or
        /// disabled (development build) hides the section. Opening the dialog checks again if
        /// the last check is an hour old.</param>
        /// <param name="installUpdate">"Update now": installs the downloaded update.</param>
        public SettingsForm(int intervalMinutes, bool autoHide, int autoHideSeconds, Language language,
            string monitor, IReadOnlyList<MonitorInfo> connectedMonitors, Corner corner,
            Action<int, Texts, string, Corner> showTestNotification, Updater updater = null, Action installUpdate = null)
        {
            storedMonitor = monitor;
            this.updater = updater;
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

            updatesLabel = new Label { AutoSize = true, Margin = new Padding(3, 15, 3, 9) };
            layout.Controls.Add(updatesLabel);
            updateStatusLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            updateButton = new Button { AutoSize = true, Margin = new Padding(9, 0, 3, 0) };
            updateButton.Click += (s, e) => installUpdate?.Invoke();
            updateRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            updateRow.Controls.Add(updateStatusLabel);
            updateRow.Controls.Add(updateButton);
            layout.Controls.Add(updateRow);
            if (updater != null)
            {
                updater.StateChanged += OnUpdateStateChanged;
            }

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

        /// <summary>The monitor to store, see <see cref="Monitors.ToStore"/>.</summary>
        public string Monitor => monitorInput.SelectedIndex < 0
            ? storedMonitor
            : Monitors.ToStore(storedMonitor, monitorOptions[monitorInput.SelectedIndex].Id,
                monitorInput.SelectedIndex == preselectedMonitorIndex);

        /// <summary>Clicks "Update now" (tests).</summary>
        internal void ClickUpdateNow() => updateButton.PerformClick();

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
            updatesLabel.Text = texts.UpdatesLabel;
            updateButton.Text = texts.UpdateNow;
            ApplyUpdateState(texts);
            testButton.Text = texts.TestNotification;
            saveButton.Text = texts.Save;
            cancelButton.Text = texts.Cancel;
        }

        /// <summary>The update section's status text, null while it is hidden (tests).</summary>
        internal string UpdateStatus => updateRow.Visible ? updateStatusLabel.Text : null;

        /// <summary>Whether "Update now" is shown (tests).</summary>
        internal bool UpdateButtonShown => updateRow.Visible && updateButton.Visible;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            updater?.CheckIfStale();
        }

        private void OnUpdateStateChanged()
        {
            if (!IsDisposed)
            {
                ApplyUpdateState(SelectedLanguage.Texts);
            }
        }

        /// <summary>Shows the updater's state; hides the section without one (development builds).</summary>
        private void ApplyUpdateState(Texts texts)
        {
            var state = updater?.State ?? UpdateState.Disabled;
            string text = Updates.StatusText(state, updater?.Ready?.Version, texts);
            updatesLabel.Visible = updateRow.Visible = text != null;
            updateStatusLabel.Text = text ?? "";
            updateButton.Visible = state == UpdateState.Available && updater.Ready != null;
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
                if (updater != null)
                {
                    updater.StateChanged -= OnUpdateStateChanged;
                }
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
