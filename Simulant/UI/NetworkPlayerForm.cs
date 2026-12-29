using Simulant.Core.Entity;
using Simulant.Game.FFCS.Client.Game.Character;
using System;
using System.Windows.Forms;

namespace Simulant.UI
{
    /// <summary>手动生成玩家时只选择常用属性，其余外观由当前玩家提供。</summary>
    internal sealed class NetworkPlayerForm : FormEx
    {
        private static readonly string[] JobNames =
        {
            "Adventurer",
            "Gladiator",
            "Pugilist",
            "Marauder",
            "Lancer",
            "Archer",
            "Conjurer",
            "Thaumaturge",
            "Carpenter",
            "Blacksmith",
            "Armorer",
            "Goldsmith",
            "Leatherworker",
            "Weaver",
            "Alchemist",
            "Culinarian",
            "Miner",
            "Botanist",
            "Fisher",
            "Paladin",
            "Monk",
            "Warrior",
            "Dragoon",
            "Bard",
            "White Mage",
            "Black Mage",
            "Arcanist",
            "Summoner",
            "Scholar",
            "Rogue",
            "Ninja",
            "Machinist",
            "Dark Knight",
            "Astrologian",
            "Samurai",
            "Red Mage",
            "Blue Mage",
            "Gunbreaker",
            "Dancer",
            "Reaper",
            "Sage",
            "Viper",
            "Pictomancer"
        };

        private readonly ComboBox _job = new ComboBoxEx
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill
        };
        private readonly NumericTextBoxEx _level = new NumericTextBoxEx
        {
            Minimum = 1,
            Maximum = 255
        };
        private readonly TextBox _name = new TextBoxEx
        {
            Dock = DockStyle.Fill
        };
        private readonly CheckBox _jobEquipment = new CheckBoxEx
        {
            Text = "Use job gear if there is any",
            Checked = true,
            AutoSize = true
        };
        private readonly Label _equipmentHint = new Label { AutoSize = true };

        internal NetworkPlayerForm(Job initialJob, byte initialLevel, NetworkPlayerSpawnSpec previous)
        {
            Text = "Spawn network player";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(14);

            var layout = new TableLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                ColumnCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var introduction = new Label
            {
                Text = "The character appears in front of you and stays until you remove it or leave the sim.\nIts face and accessories are copied from you. Gear can come from a job set.",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };
            layout.Controls.Add(introduction, 0, 0);
            layout.SetColumnSpan(introduction, 2);
            _level.Width = LogicalToDeviceUnits(90);
            AddField(layout, 1, "Job", _job);
            AddField(layout, 2, "Level", _level);
            AddField(layout, 3, "Name", _name);
            var nameHint = new Label
            {
                Text = "Leave empty to use \"Sim\" + job name.",
                AutoSize = true
            };
            layout.Controls.Add(nameHint, 1, 4);
            layout.Controls.Add(_jobEquipment, 0, 5);
            layout.SetColumnSpan(_jobEquipment, 2);
            layout.Controls.Add(_equipmentHint, 0, 6);
            layout.SetColumnSpan(_equipmentHint, 2);

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 14, 0, 0)
            };
            var cancel = new ButtonEx
            {
                Text = "Cancel",
                AutoSize = true,
                DialogResult = DialogResult.Cancel
            };
            var create = new ButtonEx
            {
                Text = "Spawn",
                Tone = ButtonTone.Primary,
                AutoSize = true,
                DialogResult = DialogResult.OK
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(create);
            layout.Controls.Add(buttons, 0, 7);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            AcceptButton = create;
            CancelButton = cancel;

            for (var i = 1; i < JobNames.Length; i++)
                _job.Items.Add($"{JobNames[i]} ({(Job)i})");

            var selectedJob = (int)(previous?.Job ?? initialJob);
            _job.SelectedIndex = selectedJob > 0 && selectedJob < JobNames.Length ? selectedJob - 1 : (int)Job.PLD - 1;
            _level.Value = Math.Max(1, (int)(previous?.Level ?? initialLevel));
            _name.Text = previous?.Name ?? string.Empty;
            _jobEquipment.Checked = previous?.UseJobEquipment ?? true;
            _job.SelectedIndexChanged += (_, __) => UpdateEquipmentHint();
            _jobEquipment.CheckedChanged += (_, __) => UpdateEquipmentHint();
            UpdateEquipmentHint();
        }

        internal NetworkPlayerSpawnSpec GetSpec()
        {
            var job = (Job)(_job.SelectedIndex + 1);
            return new NetworkPlayerSpawnSpec
            {
                Job = job,
                Level = (byte)_level.Value,
                Name = string.IsNullOrWhiteSpace(_name.Text) ? "Sim " + JobNames[(int)job] : _name.Text.Trim(),
                UseJobEquipment = _jobEquipment.Checked
            };
        }

        private void UpdateEquipmentHint()
        {
            var job = (Job)(_job.SelectedIndex + 1);
            _equipmentHint.Text = _jobEquipment.Checked && JobEquipment.Sets.ContainsKey(job)
                ? "Uses the Phantom weapon and the level 99 gear of this job."
                : "Copies all your gear. The weapon may not fit the chosen job.";
        }

        private static void AddField(TableLayoutPanel layout, int row, string title, Control input)
        {
            layout.Controls.Add(new Label
            {
                Text = title,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 12, 6)
            }, 0, row);
            input.Margin = new Padding(0, 4, 0, 4);
            layout.Controls.Add(input, 1, row);
        }
    }
}
