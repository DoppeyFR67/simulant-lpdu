using Simulant.Core;
using Simulant.Game.Data;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Simulant.UI
{
    internal sealed class ConfigurationForm : FormEx
    {
        private readonly IContainer _components = new Container();
        private readonly PluginHost _host;
        private readonly Configuration _draft;
        private readonly List<SimOptionBase> _partyOptions;
        private readonly List<SimOptionBase> _miscOptions;

        internal ConfigurationForm(PluginHost host)
        {
            _host = host;
            _draft = host.Configuration.Copy();
            Text = "Simulant settings";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Font;

            var tabs = new TabControlEx
            {
                Dock = DockStyle.Fill
            };
            var partyTab = new TabPageEx
            {
                Text = "Bots",
                AutoScroll = true,
                Padding = new Padding(14)
            };
            var table = new TableLayoutPanel();
            var toolTip = new ToolTip(_components)
            {
                AutoPopDelay = 60000,
                ToolTipTitle = "Notes",
                ToolTipIcon = ToolTipIcon.Info
            };
            _partyOptions = CreatePartyOptions(_draft.SimulatedParty);
            partyTab.Controls.Add(table);
            new OptionEditor(table, toolTip).Build(_partyOptions);
            tabs.TabPages.Add(partyTab);

            var miscTab = new TabPageEx
            {
                Text = "Other",
                AutoScroll = true,
                Padding = new Padding(14)
            };
            var miscTable = new TableLayoutPanel();
            var developerMode = new CheckBoxOption(nameof(Configuration.DeveloperMode), "Developer mode", _draft.DeveloperMode,
                "Lets you turn the firewall on in any map, and use debug functions without the firewall.");
            _miscOptions = new List<SimOptionBase>
            {
                new FilePathOption(nameof(Configuration.FfxivPath), "Game path", _draft.FfxivPath,
                    "FFXIV game|ffxiv_dx11.exe",
                    "Used to scan the game and read its data before it runs. While connected, the game found by the FFXIV parsing plugin is used. If this is empty, it is filled in after the first connection."),
                new ComboBoxOption<GameDataLanguage>(nameof(Configuration.GameDataLanguage), "Game data language", _draft.GameDataLanguage,
                    new[]
                    {
                        (GameDataLanguage.Auto, "Auto"),
                        (GameDataLanguage.CHS, "Chinese, simplified (CN)"),
                        (GameDataLanguage.EN, "English (global)"),
                        (GameDataLanguage.CHT, "Chinese, traditional (TC)"),
                        (GameDataLanguage.KR, "Korean (KR)"),
                        (GameDataLanguage.JP, "Japanese (global)"),
                        (GameDataLanguage.DE, "German (global)"),
                        (GameDataLanguage.FR, "French (global)")
                    }, "Reload the plugin after saving."),
                new CheckBoxOption(nameof(Configuration.AutoInstallUpdates), "Install updates automatically (English LPDU version)", _draft.AutoInstallUpdates,
                    "Checks for updates when the plugin starts. A new version is downloaded and installed by itself, and works after an ACT restart."),
                new CheckBoxOption(nameof(Configuration.QuickControlsEnabled), "Show the small control window during sims", _draft.QuickControlsEnabled,
                    "Shows a small window on top while you are in a duty with a mechanic selected: sim controls, Sprint and knockback immunity. Click an icon to use it, hold and drag to move the window, drag the edge to resize it. It closes when you leave the duty."),
                new ComboBoxOption<Keys>(nameof(Configuration.GroundTeleportKey), "Teleport-to-mouse key", _draft.GroundTeleportKey,
                    CreateGroundTeleportKeys(), "With the firewall on, this key teleports you to the ground under the mouse."),
                new DecimalOption(nameof(Configuration.SimLatency), "Snapshot delay (seconds)", _draft.SimLatency, 1, 0, 2,
                    "Uses your position and knockback immunity from this long ago, like the real server does. Bots, effects and mistake times do not change. 0 turns it off. Works from the next sim.\nThis is not your ping. Use 0.30 s or more to feel like the real duty."),
                new DecimalOption(nameof(Configuration.SlidecastWindow), "Slidecast window (seconds)", _draft.SlidecastWindow,
                    max: 1, decimalPlaces: 2, hint: "With the firewall on, you can move during this last part of a cast without losing it. 0 means any movement cancels the cast."),
                new CheckBoxOption(nameof(Configuration.GenerateActLogs), "Write ACT logs (experimental)", _draft.GenerateActLogs,
                    "Writes ACT and network logs, for triggers and other plugins. OverlayPlugin has to be on."),
                developerMode
            };
            miscTab.Controls.Add(miscTable);
            new OptionEditor(miscTable, toolTip).Build(_miscOptions);
            var developerCheckBox = (CheckBox)developerMode.Control;
            developerCheckBox.CheckedChanged += (_, __) =>
            {
                if (developerCheckBox.Checked && MessageBox.Show(this,
                    "Does not stop you from doing dangerous things and may send bad data to the server.",
                    "Developer mode", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    developerCheckBox.Checked = false;
            };
            tabs.TabPages.Add(miscTab);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8)
            };
            var cancel = new ButtonEx
            {
                Text = "Cancel",
                AutoSize = true,
                DialogResult = DialogResult.Cancel
            };
            var save = new ButtonEx
            {
                Text = "Save",
                Tone = ButtonTone.Primary,
                AutoSize = true
            };
            save.Click += Save;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(save);
            Controls.Add(tabs);
            Controls.Add(buttons);
            AcceptButton = save;
            CancelButton = cancel;

            Load += (_, __) =>
            {
                // 按实际字体测量路径和两个选项页，切换标签时保持窗口大小。
                foreach (var path in _miscOptions.OfType<FilePathOption>())
                    path.FitPathWidth();
                foreach (var combo in miscTable.Controls.OfType<ComboBoxEx>())
                    combo.Width = combo.PreferredFieldWidth;
                var pages = tabs.TabPages.Cast<TabPage>()
                    .Select(page => page.Controls[0].GetPreferredSize(Size.Empty) + page.Padding.Size).ToArray();
                var tabFrame = tabs.Size - tabs.DisplayRectangle.Size;
                var footer = buttons.GetPreferredSize(Size.Empty);
                var desired = SizeFromClientSize(new Size(
                    Math.Max(pages.Max(page => page.Width) + tabFrame.Width, footer.Width),
                    pages.Max(page => page.Height) + tabFrame.Height + footer.Height));
                var area = Screen.FromControl(Owner ?? this).WorkingArea;
                Size = new Size(Math.Min(desired.Width, area.Width), Math.Min(desired.Height, area.Height));
                CenterToParent();
            };
        }

        private static List<SimOptionBase> CreatePartyOptions(SimActorBehaviorOptions value) => new List<SimOptionBase>
        {
            new LabelOption("For the bots in all mechanics. Never controls your own character.\r\nWorks from the next sim after saving."),
            new CheckBoxOption(nameof(value.AttackTarget), "Keep attacking the boss", value.AttackTarget, "Only for looks"),
            new DecimalOption(nameof(value.IdleRadius), "Idle wandering radius (yalms)", value.IdleRadius, 3, 0, 1,
                "How far bots wander while no mechanic needs an exact spot, only for looks"),
            new DecimalOption(nameof(value.RouteAngleDegrees), "Detour angle (°)", value.RouteAngleDegrees, 90, 0, 0,
                "Adds small random turns to bot movement when there is time, only for looks"),
            new CheckBoxOption(nameof(value.DelayArrival), "Bots arrive late on purpose", value.DelayArrival,
                "Keeps bots from standing in the right spot too early and giving the answer away"),
        };

        private static (Keys Value, string Label)[] CreateGroundTeleportKeys()
        {
            var keys = new List<(Keys Value, string Label)>
            {
                (Keys.None, "Off"),
                (Keys.OemSemicolon, "Semicolon (;)"),
                (Keys.Oemtilde, "`"),
                (Keys.OemMinus, "-"),
                (Keys.Oemplus, "="),
                (Keys.OemOpenBrackets, "["),
                (Keys.OemCloseBrackets, "]"),
                (Keys.OemPipe, "\\"),
                (Keys.OemQuotes, "'"),
                (Keys.Oemcomma, ","),
                (Keys.OemPeriod, "."),
                (Keys.OemQuestion, "/")
            };
            var converter = new KeysConverter();
            foreach (var key in Enum.GetValues(typeof(Keys)).Cast<Keys>().Distinct())
            {
                if (key >= Keys.D0 && key <= Keys.D9 || key >= Keys.A && key <= Keys.Z ||
                    key >= Keys.NumPad0 && key <= Keys.F12)
                    keys.Add((key, converter.ConvertToString(key)));
            }
            return keys.ToArray();
        }

        private void Save(object sender, EventArgs e)
        {
            try
            {
                foreach (var option in _partyOptions)
                    option.ApplyTo(_draft.SimulatedParty);

                foreach (var option in _miscOptions)
                    option.ApplyTo(_draft);

                _host.SaveConfiguration(_draft);
                DialogResult = DialogResult.OK;
            }
            catch (Exception error)
            {
                _host.LogError("Could not save the settings: " + error);
                MessageBox.Show(this, "Could not save the settings: " + error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _components.Dispose();

            base.Dispose(disposing);
        }
    }
}
