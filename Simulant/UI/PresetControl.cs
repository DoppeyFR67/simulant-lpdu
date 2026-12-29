using Simulant.Core;
using Simulant.Simulation;
using Simulant.Game;
using Simulant.Game.FFCS.Client.Game;
using Simulant.Simulation.Runtime;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Simulant.UI
{
    public partial class PresetControl : UserControlEx
    {
        private PluginHost _host;
        private SimPresetBase _preset;
        private SimSession _session;
        private (int World, int Seed)? _lastAttempt;
        private long _restartNotBefore;
        private volatile bool _preparingStart;
        private int _stopVersion;
        private readonly System.Windows.Forms.Timer _sessionStateTimer;
        private readonly OptionEditor _optionEditor;
        private FormEx.StaWindow<QuickControlForm> _quickControls;
        private bool _displayedRunning;
        private bool _displayedPendingCleanup;
        private bool _displayedReadyToStart;
        private bool _displayedReadyToRetry;

        public PresetControl()
        {
            InitializeComponent();
            toolTip.SetToolTip(btnRetry, "Restart with exactly the same random pattern as last time.");
            _optionEditor = new OptionEditor(tableOptions, toolTip);
            optionsScroll.SetContent(optionsContent);
            _optionEditor.ValueChanged += SavePresetOptions;
            _sessionStateTimer = new System.Windows.Forms.Timer(components)
            {
                Interval = 500
            };

            _sessionStateTimer.Tick += (sender, e) =>
            {
                if ((_session?.IsRunning == true) != _displayedRunning ||
                    (_session?.HasPendingCleanup == true) != _displayedPendingCleanup ||
                    (GetStartBlockReason() == null) != _displayedReadyToStart ||
                    CanRetry != _displayedReadyToRetry)
                    UpdateButtons();

                UpdateQuickControls();
            };

            Disposed += (sender, e) =>
            {
                CloseQuickControls();
                StopCurrentSession();
            };
            ClearPreset();
        }

        internal void Bind(PluginHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _sessionStateTimer.Start();
            UpdateButtons();
        }

        internal void LoadPreset(SimPresetBase preset)
        {
            StopCurrentSession();

            if (!ReferenceEquals(_preset, preset))
                _lastAttempt = null;

            _preset = preset;

            if (preset == null)
            {
                ClearPreset();
                return;
            }

            lblPreset.Text = preset.Name;
            toolTip.SetToolTip(lblPreset, preset.Name);
            lblAuthor.Text = "By " + preset.Author;
            lblLastChanged.Text = preset.LastUpdated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            rtbInfo.Text = preset.Description?.Trim() ?? string.Empty;
            if (!preset.IsImplemented)
                rtbInfo.AppendText(System.Environment.NewLine + "This mechanic is not finished yet, so it cannot be started.");
            rtbInfo.Visible = !string.IsNullOrWhiteSpace(rtbInfo.Text);

            RebuildOptions(preset);
            UpdateButtons();
        }

        internal void ClearPreset()
        {
            StopCurrentSession();

            _preset = null;
            _lastAttempt = null;

            lblPreset.Text = "Pick a mechanic on the left";
            toolTip.SetToolTip(lblPreset, null);
            lblAuthor.Text = string.Empty;
            lblLastChanged.Text = string.Empty;
            rtbInfo.Clear();
            rtbInfo.Visible = false;

            ClearOptions();
            lblNoOptions.Text = "Choose a mechanic to see its options";
            lblNoOptions.Visible = true;
            optionsScroll.ResetScroll();
            UpdateButtons();
        }

        private void RebuildOptions(SimPresetBase preset)
        {
            var saved = _host?.Configuration.Presets.Find(item => item.Id == preset.GetType().FullName);
            _optionEditor.Build(preset.Options, option =>
            {
                var value = saved?.Options.Find(item => item.Name == option.PropertyName);
                if (value == null)
                    return;

                try
                {
                    option.RestoreValue(value.Value ?? string.Empty);
                }
                catch (Exception error)
                {
                    _host.LogWarning($"Option \"{option.PropertyName}\" of \"{preset.Name}\" could not be loaded, using the default: {error.Message}");
                }
            });
            lblNoOptions.Text = "No options for this one";
            lblNoOptions.Visible = tableOptions.Controls.Count == 0;
            optionsScroll.ResetScroll();
        }

        private void SavePresetOptions()
        {
            if (_host == null || _preset == null)
                return;

            try
            {
                _host.SavePresetOptions(_preset);
            }
            catch (Exception error)
            {
                _host.LogError($"Could not save the options of \"{_preset.Name}\": {error}");
            }
        }

        private void ClearOptions()
            => _optionEditor.Clear();

        private void btnStart_Click(object sender, EventArgs e)
            => StartCurrentSession();

        private void btnRetry_Click(object sender, EventArgs e)
            => RetryCurrentSession();

        internal async void StartCurrentSession()
            => await StartCurrentSessionAsync(retry: false);

        internal async void RetryCurrentSession()
            => await StartCurrentSessionAsync(retry: true);

        private bool CanRetry => _lastAttempt?.World == _host?.WorldGeneration &&
            _host?.ZoneService?.IsInSimulatedTerritory == true;

        private async Task StartCurrentSessionAsync(bool retry)
        {
            var preset = _preset;
            if (_host == null || preset?.IsImplemented != true)
                return;

            try
            {
                var blocked = GetStartBlockReason();

                if (blocked != null)
                {
                    _host.LogWarning(blocked);
                    return;
                }

                var world = _host.WorldGeneration;
                int? seed = null;
                if (retry)
                {
                    var attempt = _lastAttempt;
                    if (attempt?.World != world || _host.ZoneService?.IsInSimulatedTerritory != true)
                    {
                        _host.LogWarning("Start this mechanic once first.");
                        return;
                    }

                    seed = attempt.Value.Seed;
                }

                // 只在实际启动时读取原生区域编号，状态轮询不访问游戏内存。
                var currentTerritoryId = GameMain.Instance.ThrowIfNull().CurrentTerritoryTypeId.Get();

                if (currentTerritoryId != preset.TerritoryId)
                {
                    _host.LogWarning($"You are in zone {currentTerritoryId}, but this mechanic needs zone {preset.TerritoryId}. Load that duty first.");
                    return;
                }

                StopCurrentSession();
                if (_session != null || !await PrepareNextStart(preset, retry))
                    return;

                if (IsDisposed || Disposing || !ReferenceEquals(_preset, preset) ||
                    _host.WorldGeneration != world || GetStartBlockReason() != null)
                    return;

                _session = preset.CreateSimSession(_host, seed);
                _session.Start();
                _lastAttempt = (world, _session.RandomSeed);
                _host.LogSim(FormattableString.Invariant($"Seed: {_session.RandomSeed}"));
            }
            catch (Exception ex)
            {
                StopCurrentSession();
                _host.LogError("Could not start the sim: " + ex);
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                    UpdateButtons();
            }
        }

        private async Task<bool> PrepareNextStart(SimPresetBase preset, bool retry)
        {
            var restartNotBefore = _restartNotBefore;
            if (!retry && SimSession.DelayMillisecondsUntil(restartNotBefore) == 0)
                return true;

            var version = Volatile.Read(ref _stopVersion);
            _preparingStart = true;
            try
            {
                UpdateButtons();
                if (retry && !await _host.ZoneService.PreparePhase(preset.Phase, applyMapEffects: false))
                    return false;

                int delay;
                while ((delay = SimSession.DelayMillisecondsUntil(restartNotBefore)) > 0)
                    await Task.Delay(delay);

                // 停止或离开区域后，取消仍在等待启动的请求。
                return Volatile.Read(ref _stopVersion) == version;
            }
            finally
            {
                _preparingStart = false;
            }
        }

        private void btnEnd_Click(object sender, EventArgs e)
        {
            _host?.LogVerbose("Clicked btnEnd");
            StopCurrentSession();
            UpdateButtons();
        }

        internal void StopCurrentSession()
        {
            var session = _session;
            try
            {
                Interlocked.Increment(ref _stopVersion);
                if (_preparingStart)
                    _host.ZoneService.CancelPendingPhase();

                session?.Dispose();
            }
            finally
            {
                if (session != null)
                    _restartNotBefore = Math.Max(_restartNotBefore, session.RestartNotBefore);

                if (_session?.HasPendingCleanup == true)
                    _host?.LogError("The sim is not completely cleaned up yet. Press Stop again to retry. You cannot start a new sim before that.");
                else
                    _session = null;

                if (!IsDisposed && !Disposing)
                    UpdateButtons();
            }
        }

        private string GetStartBlockReason()
        {
            if (_host == null || !_host.PluginReady || _host.IsInitializing || _host.Disposed)
                return "Plugin is not ready yet.";

            if (!_host.GameDataReady || _host.GameDataLoading)
                return "Still loading data, try again in a moment.";

            if (_host.IsSwitchingTerritory || _host.ZoneService.IsApplyingPhase || _preparingStart)
                return "Still getting ready, try again in a moment.";

            if (!_host.FirewallEnabled)
                return "Turn the firewall on first.";

            return null;
        }

        private void UpdateButtons()
        {
            var hasHost = _host != null;
            var hasPreset = _preset != null;
            var isRunning = _session?.IsRunning == true;
            var hasPendingCleanup = _session?.HasPendingCleanup == true;
            _displayedRunning = isRunning;
            _displayedPendingCleanup = hasPendingCleanup;
            _displayedReadyToStart = GetStartBlockReason() == null;
            _displayedReadyToRetry = CanRetry;

            _host?.LogVerbose($"UpdateButtons: hasHost = {hasHost}, hasPreset = {hasPreset}, isRunning = {isRunning}");
            btnStart.Enabled = hasHost && hasPreset && _preset.IsImplemented && _displayedReadyToStart;
            btnRetry.Enabled = btnStart.Enabled && _displayedReadyToRetry;
            btnEnd.Enabled = hasHost && (isRunning || hasPendingCleanup || _preparingStart);
            lblRunState.Text = !hasPreset ? string.Empty : _preparingStart ? "Next pull soon" :
                isRunning ? "Running" : hasPendingCleanup ? "Cleaning up" : btnStart.Enabled ? "Ready" : "Getting ready";
            lblRunState.ForeColor = _preparingStart ? WorkbenchTheme.Muted :
                hasPendingCleanup ? WorkbenchTheme.Yellow :
                isRunning || btnStart.Enabled ? WorkbenchTheme.Accent : WorkbenchTheme.Muted;
            UpdateQuickControls();
        }

        internal void UpdateQuickControls()
        {
            var show = !IsDisposed && !Disposing && _host != null && !_host.Disposed &&
                _host.PluginReady && _host.FirewallEnabled && _host.Configuration.QuickControlsEnabled &&
                _preset?.IsImplemented == true;

            if (!show)
            {
                CloseQuickControls();
                return;
            }

            var canStart = btnStart.Enabled;
            var canRetry = btnRetry.Enabled;
            var canStop = btnEnd.Enabled;
            Action<QuickControlForm> update = form => form.UpdateState(canStart, canRetry, canStop);
            if (_quickControls?.TryPost(update) == true)
                return;

            var host = _host;
            var location = host.Configuration.QuickControlsLocation;
            _quickControls = FormEx.ShowOnSta(() =>
            {
                var form = new QuickControlForm(
                    () => PostQuickControlAction(StartCurrentSession),
                    () => PostQuickControlAction(RetryCurrentSession),
                    () => PostQuickControlAction(StopCurrentSession),
                    job => PostQuickControlAction(() =>
                    {
                        var player = host.EntityProvider.GetMyself()
                            ?? throw new InvalidOperationException("Could not find your character, so the job cannot be changed.");
                        if (player.Job != job)
                            host.ChangeSimPlayerJob(job, player.Level);
                    }))
                {
                    IsGameForeground = () => host.IsGameForeground
                };
                if (location.HasValue)
                    form.RestoreLocation(location.Value);
                form.LocationCommitted += host.SaveQuickControlsLocation;
                return form;
            }, error => host.LogError("Error in the control window: " + error.Message), update);
        }

        internal void CloseQuickControls()
        {
            _quickControls?.Dispose();
            _quickControls = null;
        }

        private void PostQuickControlAction(Action action)
        {
            if (IsDisposed || Disposing || _host.Disposed || !IsHandleCreated)
                return;

            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || Disposing || _host.Disposed)
                    return;
                try { action(); }
                catch (Exception error) { _host.LogWarning("Could not run the control: " + error.Message); }
            }));
        }
    }
}
