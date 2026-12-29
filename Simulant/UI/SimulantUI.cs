#pragma warning disable IDE1006
using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Game.FFCS.Client.System.Framework;
using Simulant.Utils;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.UI
{
    public partial class SimulantUI : UserControlEx
    {
        private readonly PluginHost _host;
        private ToolStripMenuItem _addEntityMenuItem;
        private ToolStripMenuItem _debugMenuItem;
        private ToolStripMenuItem _actionResourceMenuItem;
        private FormEx.StaWindow<ActionListForm> _actionListForm;
        private ToolStripMenuItem _exdResourceMenuItem;
        private FormEx.StaWindow<ExdBrowserForm> _exdBrowserForm;
        private FormEx.StaWindow<EnvironmentEditorForm> _environmentEditorForm;
        private FormEx.StaWindow<GreenScreenForm> _greenScreenForm;
        private Form _resizeHost;
        private bool _resizeLayoutSuspended;

        public SimulantUI()
        {
            InitializeComponent();
            UpdateFirewallButton(false);
        }

        internal SimulantUI(PluginHost host) : this()
        {
            _host = host;
            ConfigureMainMenu();
            BindGroundTeleport();
            var actionRequestTimer = new Timer(components) { Interval = 20 };
            actionRequestTimer.Tick += (_, __) => _host.PollActionRequests();
            actionRequestTimer.Start();
            var toolTip = new ToolTip(components);
            toolTip.SetToolTip(btnInitPlugin, "Connects to the game by itself. Turn the firewall off before you retry.");
            toolTip.SetToolTip(lblSpawnPoint, "Spawn points in your current map. The first one is recommended.");
            logView.Bind(_host); // would RefreshLogView
            presetControl.Bind(_host);
            UpdateControlStates();
            Disposed += (_, __) => CloseToolWindows();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            AttachResizeHost(FindForm());
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AttachResizeHost(FindForm());
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            AttachResizeHost(null);
            base.OnHandleDestroyed(e);
        }

        private void AttachResizeHost(Form host)
        {
            if (ReferenceEquals(_resizeHost, host))
                return;

            if (_resizeHost != null)
            {
                _resizeHost.ResizeBegin -= HostResizeBegin;
                _resizeHost.ResizeEnd -= HostResizeEnd;
                ResumeResizeLayout();
            }

            _resizeHost = host;
            if (host != null)
            {
                host.ResizeBegin += HostResizeBegin;
                host.ResizeEnd += HostResizeEnd;
            }
        }

        private void HostResizeBegin(object sender, EventArgs e)
        {
            if (_resizeLayoutSuspended)
                return;

            // The host can keep resizing the tab. Hold the child layout until the final bounds are known.
            _resizeLayoutSuspended = true;
            SuspendLayout();
        }

        private void HostResizeEnd(object sender, EventArgs e)
            => ResumeResizeLayout();

        private void ResumeResizeLayout()
        {
            if (!_resizeLayoutSuspended)
                return;

            _resizeLayoutSuspended = false;
            ResumeLayout(!IsDisposed && !Disposing);
            if (!IsDisposed && !Disposing)
                Invalidate(true);
        }

        private void btnInitPlugin_Click(object sender, EventArgs e)
            => _host.RetryGameConnection();

        private void btnConfiguration_Click(object sender, EventArgs e)
        {
            using (var form = new ConfigurationForm(_host))
                form.ShowDialog(this);
        }

        private void btnResetPlayerConditions_Click(object sender, EventArgs e)
            => _host.ResetPlayerConditions();

        private void btnMenu_Click(object sender, EventArgs e)
            => btnMenu.ContextMenuStrip.Show(btnMenu, 0, btnMenu.Height);

        private void ConfigureMainMenu()
        {
            var menu = new ContextMenuStripEx(components) { ShowImageMargin = false };
            menu.Items.Add("Settings", null, btnConfiguration_Click);
            var update = new ToolStripMenuItem("Update");
            update.DropDownItems.Add("Check for updates", null, async (_, __) => await _host.Updater.CheckAsync());
            update.DropDownItems.Add("Install update (English LPDU version)", null, async (_, __) => await _host.Updater.InstallAsync());
            update.DropDownItems.Add("Open release page", null, (_, __) => _host.OpenReleasePage());

            menu.Items.Add(update);
            var debug = new ToolStripMenuItem("Debug");
            _addEntityMenuItem = new ToolStripMenuItem("Add entity")
            {
                ToolTipText = "Click to spawn a network NPC or an object. Right-click to spawn a player, use the local fallback or remove entities. Without developer mode the firewall has to be on."
            };
            _debugMenuItem = new ToolStripMenuItem("Debug")
            {
                ToolTipText = "Click to test a network NPC. Right-click for the network player, party list or local test. Click again to stop."
            };
            debug.DropDownItems.AddRange(new ToolStripItem[]
            {
                _addEntityMenuItem, _debugMenuItem
            });
            var resources = new ToolStripMenuItem("Game data");

            _exdResourceMenuItem = new ToolStripMenuItem("Exd browser", null, (_, __) => OpenExdBrowser());

            resources.DropDownItems.Add(_exdResourceMenuItem);

            _actionResourceMenuItem = new ToolStripMenuItem("Action", null, (_, __) => OpenActionList());

            resources.DropDownItems.Add(_actionResourceMenuItem);
            menu.Items.Add(resources);
            menu.Items.Add("Green screen", null, (_, __) => OpenGreenScreen());
            debug.DropDown.ShowItemToolTips = true;
            menu.Items.Add(debug);
            BindDebugMenuItem(menu, _addEntityMenuItem, ConfigureNetworkEntityMenu(), btnAddBNpc_Click);
            BindDebugMenuItem(menu, _debugMenuItem, ConfigureEntityTestMenu(), btnDebug_Click);
            menu.Opening += (_, __) => UpdateControlStates();
            btnMenu.ContextMenuStrip = menu;
        }

        // 菜单项沿用旧按钮的左键操作和右键选项；右键不能同时触发生成或测试。
        private static void BindDebugMenuItem(ContextMenuStrip menu, ToolStripMenuItem item,
            ContextMenuStrip options, EventHandler command)
        {
            var rightClick = false;
            menu.Opening += (_, __) => rightClick = false;
            item.MouseDown += (_, e) => rightClick = e.Button == MouseButtons.Right;

            item.Click += (sender, e) =>
            {
                if (!rightClick)
                    command(sender, e);
            };

            item.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Right)
                    return;

                var position = Cursor.Position;
                menu.Close();
                options.Show(position);
            };
        }

        internal void StopCurrentSession()
            => presetControl.StopCurrentSession();

        internal void ReceiveSimulationCommand(string command)
        {
            System.Action action;
            switch (command?.Trim().ToLowerInvariant())
            {
                case "logout":
                    action = () => Framework.Instance.UIModule.AgentModule.Lobby.LogoutCallbackInterface.OnLogout();
                    break;
                case "start":
                    action = presetControl.StartCurrentSession;
                    break;
                case "stop":
                    action = StopCurrentSession;
                    break;
                case "retry":
                    action = presetControl.RetryCurrentSession;
                    break;
                case "fix":
                    action = _host.ResetPlayerConditions;
                    break;
                case "a":
                case "action":
                    action = OpenActionList;
                    break;
                case "exd":
                    action = OpenExdBrowser;
                    break;
                case "env":
                    action = OpenEnvironmentEditor;
                    break;
                default:
                    var arguments = command?.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (arguments?.Length != 2 || !Enum.TryParse<Job>(arguments[0], true, out var job) ||
                        !string.Equals(arguments[0], job.ToString(), StringComparison.OrdinalIgnoreCase))
                        return;

                    action = () =>
                    {
                        if (!byte.TryParse(arguments[1], out var level))
                            throw new InvalidOperationException("The job command needs a valid level, for example /e sim pld 100.");

                        _host.ChangeSimPlayerJob(job, level);
                    };
                    break;
            }

            if (IsDisposed || Disposing || _host.Disposed || !IsHandleCreated)
                return;

            // 日志线程只投递命令，与按钮操作共用界面线程，串行完成停止和重开。
            BeginInvoke(new System.Action(() =>
            {
                if (IsDisposed || Disposing || _host.Disposed)
                    return;

                try
                {
                    action();
                }
                catch (Exception error)
                {
                    _host.LogError("Could not run the sim command: " + error);
                }
            }));
        }

        internal void OnEntityWorldChanged()
        {
            if (IsDisposed || Disposing || _host.Disposed)
                return;

            if (InvokeRequired)
            {
                if (IsHandleCreated)
                    BeginInvoke(new System.Action(OnEntityWorldChanged));

                return;
            }

            StopCurrentSession();
            _host.StopDebugEntities();
            _host.CompleteEntityWorldChange();
            _environmentEditorForm?.TryPost(form => form.RefreshStudioState());
            UpdateControlStates();
        }

        internal void UpdateControlStates()
        {
            if (IsDisposed || Disposing || _host.Disposed)
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new System.Action(UpdateControlStates));
                return;
            }

            var gameDataReady = GameDataAvailable;
            if (gameDataReady)
                RestoreTerritorySelection();

            var pluginReady = _host.PluginReady && !_host.IsInitializing;
            var firewallEnabled = _host.FirewallEnabled;
            var firewallReady = pluginReady && firewallEnabled;
            var firewallPending = _host.FirewallService?.HasPendingCleanup == true || _host.ZoneService?.HasOfflinePractice == true;
            lblConnection.Text = _host.IsInitializing ? "Connecting" : pluginReady ? "Connected" : "Not connected";
            lblConnection.ForeColor = pluginReady ? WorkbenchTheme.Accent : WorkbenchTheme.Muted;

            // 连接中或仍需清理防火墙时禁用手动重试。
            btnInitPlugin.Enabled = !_host.IsInitializing && !_switchingTerritory && !firewallPending;

            // 游戏数据加载完：允许选地图、输入区域 ID、选择阶段
            btnSelectTerritory.Enabled = gameDataReady && !_switchingTerritory;
            lblTerritoryId.Enabled = gameDataReady;
            numTerritoryId.Enabled = gameDataReady && !_switchingTerritory;
            lblTerritory.Enabled = gameDataReady;
            cbxPhase.Enabled = gameDataReady && !_switchingTerritory;

            // 插件初始化完成：允许防火墙和调试
            chkToggleFirewall.Enabled = !_host.IsInitializing && !_switchingTerritory && (pluginReady || firewallPending);
            // 保留清理入口，状态文字以防火墙实际启用状态为准。
            SetFirewallToggleChecked(firewallPending);
            UpdateFirewallButton(firewallEnabled);
            _debugMenuItem.Enabled = _host.CanRunDebug || _host.DebugTest?.HasPendingEntityTestCleanup == true;
            _addEntityMenuItem.Enabled = _host.CanRunDebug || _host.HasPendingDebugEntityCleanup;
            _actionResourceMenuItem.Enabled = gameDataReady;
            _exdResourceMenuItem.Enabled = gameDataReady;

            // 防火墙开启：允许加载区域、退出模拟
            btnSimEnter.Enabled = firewallReady && !_switchingTerritory;
            btnSimExit.Enabled = firewallReady && !_switchingTerritory;
            UpdateSpawnPointPicker(firewallReady && gameDataReady, !_switchingTerritory);
            presetControl.UpdateQuickControls();
        }

        #region Firewall
        private bool _updatingFirewallToggle;

        private async void chkToggleFirewall_CheckedChanged(object sender, EventArgs e)
        {
            if (_updatingFirewallToggle)
                return;

            if (chkToggleFirewall.Checked)
            {
                await TryEnableFirewallAsync();
            }
            else
            {
                TryDisableFirewall();
            }
        }

        private async Task TryEnableFirewallAsync()
        {
            var firewall = _host.FirewallService;
            var zone = _host.ZoneService;
            var fromTitle = false;
            try
            {
                if (zone.IsAtTitle())
                {
                    var connection = GameInterop.Connection;
                    _switchingTerritory = true;
                    try
                    {
                        UpdateControlStates();
                        if (await zone.CanEnterOfflinePracticeFromTitleAsync(connection))
                        {
                            var choice = MessageBox.Show(this,
                                "Load your last saved character settings?\n\"No\" keeps the separate settings of the offline character.",
                                "Start offline practice", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                            if (choice == DialogResult.Cancel || connection != GameInterop.Connection)
                                return;

                            fromTitle = true;
                            _host.LogSim("Starting offline practice from the title screen…");
                            if (!await zone.EnterOfflinePracticeAsync(choice == DialogResult.Yes))
                                return;
                        }
                    }
                    finally
                    {
                        _switchingTerritory = false;
                    }
                }

                firewall.Enable();
                _host.LogSim("Firewall is on.");
            }
            catch (Exception ex)
            {
                _host.LogError("Could not turn the firewall on: " + ex.Message);
                if (fromTitle && zone.HasOfflinePractice)
                {
                    try
                    {
                        firewall.Disable();
                    }
                    catch (Exception cleanupError)
                    {
                        _host.LogError("Could not return to the title screen after offline practice failed to start. Try turning the firewall off again: " + cleanupError.Message);
                    }
                }
            }
            finally
            {
                UpdateControlStates();
            }
        }

        private void TryDisableFirewall()
        {
            void TryCleanup(string description, System.Action cleanup)
            {
                try
                {
                    cleanup();
                }
                catch (Exception ex)
                {
                    _host.LogWarning(description + ": " + ex.Message + ". Still leaving the sim and turning the firewall off.");
                }
            }

            try
            {
                TryCleanup("Could not cancel the phase change", _host.ZoneService.CancelPendingPhase);
                TryCleanup("Could not stop the sim", StopCurrentSession);
                TryCleanup("Could not stop debug mode", _host.StopDebugEntities);
                TryCleanup("Could not restore the party", () => _host.PartyService?.RestoreAll());
                TryCleanup("Could not remove the sim entities", _host.EntitySpawner.Clear);

                _host.FirewallService.Disable();
                _host.LogSim("Firewall is off.");
                SetFirewallToggleChecked(false);
                ShowZoneDisconnectNotice();
            }
            catch (Exception ex)
            {
                if (_host.FirewallService.TryResetExitedProcess())
                    _host.LogWarning("Cleanup failed while turning off the firewall, but that game process is closed, so the firewall was reset: " + ex.Message);
                else
                    _host.LogError("Could not turn the firewall off: " + ex.Message);
                SetFirewallToggleChecked(_host.FirewallService.HasPendingCleanup);
            }
            finally
            {
                UpdateControlStates();
            }
        }

        private void ShowZoneDisconnectNotice()
        {
            try
            {
                // 已回到大厅时 ZoneClient 也为空，只提示仍留在游戏里的角色。
                if (_host.EntityProvider.GetMyself() == null)
                    return;

                var network = Framework.Instance.NetworkModuleProxy.NetworkModule;
                if (network.ZoneClient.Get().IsZero())
                {
                    new TraySliderForm("Lost connection to the server",
                        "You are offline now, but the firewall kept the game from going back to the title screen, so your character can stay.\n\n" +
                        "The reason may be a network problem, a server shutdown or a plugin error.\n\n" +
                        "You can turn the firewall on again and keep using the sim. To go back online, turn the firewall off and return to the character screen, or restart the game.", "OK")
                        .Show(FindForm());
                }
            }
            catch (Exception error)
            {
                _host.LogWarning("Could not show the connection message: " + error.Message);
            }
        }

        private void SetFirewallToggleChecked(bool value)
        {
            _updatingFirewallToggle = true;
            chkToggleFirewall.Checked = value;
            _updatingFirewallToggle = false;
        }

        private void UpdateFirewallButton(bool enabled)
        {
            var colors = WorkbenchTheme.GetButtonColors(enabled ? ButtonTone.Primary : ButtonTone.Default);
            chkToggleFirewall.Text = enabled ? "Firewall is ON" : "Firewall is OFF";
            chkToggleFirewall.BackColor = colors.Background;
            chkToggleFirewall.ForeColor = enabled ? colors.Foreground : WorkbenchTheme.PaleRed;
        }

        #endregion Firewall
        private bool GameDataAvailable => _host.GameDataReady && !_host.GameDataLoading;

        private void OpenActionList()
            => ShowResourceWindow(ref _actionListForm, () => new ActionListForm(_host));

        private void OpenExdBrowser()
            => ShowResourceWindow(ref _exdBrowserForm, () => new ExdBrowserForm());

        private void OpenGreenScreen()
            => ShowToolWindow(ref _greenScreenForm, () => new GreenScreenForm(_host));

        private void ShowResourceWindow<T>(ref FormEx.StaWindow<T> window, Func<T> create) where T : FormEx
        {
            if (!GameDataAvailable)
            {
                _host.LogWarning("Game data is still loading. Wait until that is done, then open the search window.");
                return;
            }

            ShowToolWindow(ref window, create);
        }

        private void btnEnvironment_Click(object sender, EventArgs e) => OpenEnvironmentEditor();

        private void OpenEnvironmentEditor()
        {
            if (_host != null)
                ShowToolWindow(ref _environmentEditorForm, () => new EnvironmentEditorForm(_host));
        }

        private void ShowToolWindow<T>(ref FormEx.StaWindow<T> window, Func<T> create) where T : FormEx
        {
            if (window?.TryPost(form => form.ShowInForeground()) != true)
            {
                window = FormEx.ShowOnSta(() =>
                {
                    var form = create();
                    form.ShowInTaskbar = true;
                    return form;
                }, error => _host.LogError("Error in a tool window: " + error.Message));
            }
        }

        internal void CloseToolWindows()
        {
            List<Exception> failures = null;
            TryClose(() => _actionListForm?.Dispose());
            TryClose(() => _exdBrowserForm?.Dispose());
            TryClose(() => _environmentEditorForm?.Dispose());
            TryClose(() => _greenScreenForm?.Dispose());
            TryClose(presetControl.CloseQuickControls);

            if (failures != null)
                throw new AggregateException(failures);

            void TryClose(System.Action close)
            {
                try { close(); }
                catch (Exception error) { (failures ?? (failures = new List<Exception>())).Add(error); }
            }
        }

        internal void RefreshLogView()
            => logView.RefreshLogView();

        private async void btnDebug_Click(object sender, EventArgs e)
            => await RunEntityTest((ModifierKeys & Keys.Shift) != 0
                ? Test.EntityTestKind.LocalEntities : Test.EntityTestKind.NetworkNpc);

        private ContextMenuStrip ConfigureEntityTestMenu()
        {
            var menu = new ContextMenuStripEx(components);
            menu.Items.Add("Network NPC test", null, async (_, __) => await RunEntityTest(Test.EntityTestKind.NetworkNpc));
            menu.Items.Add("Network player test (job gear and copied look)", null, async (_, __) => await RunEntityTest(Test.EntityTestKind.NetworkPlayer));
            menu.Items.Add("Party list test (HP, statuses and aggro)", null, async (_, __) => await RunEntityTest(Test.EntityTestKind.NetworkParty));
            menu.Items.Add("Local test with three entities", null, async (_, __) => await RunEntityTest(Test.EntityTestKind.LocalEntities));
            return menu;
        }

        private async Task RunEntityTest(Test.EntityTestKind kind)
        {
            try
            {
                await _host.DebugTest.Run(kind);
            }
            catch (Exception ex)
            {
                _host.LogError("Error during the test: " + ex);
            }
        }

        string _addBNpcInputCache = null;
        private void btnAddBNpc_Click(object sender, EventArgs e)
            => SpawnManualEntity(false);

        private void SpawnManualEntity(bool local)
        {
            if (!_host.PluginReady || _host.IsInitializing)
            {
                _host.LogWarning("The plugin has not finished loading. If entities are left over, right-click and remove them, then retry.");
                return;
            }

            try
            {
                _host.EnsureDebugAllowed();
                string result;

                using (var form = new SimpleInputForm(
                    "Entity data",

                    "BattleNpc:\n  1: BaseID (uint)\n    for a BNpc 1-999999\n  2 (optional): NameID (uint)\n  3 (optional): level (byte)\n\n" +
                    "EventObject: \n  1: BaseID (uint)\n    for an EObj 2000001-2999999\n  2 (optional): animation state (ushort)\n    default 1, usually 2^n\n  3 (optional): EObj table index\n    default 39, only 0-39, replaces an entity that is already there",

                    _addBNpcInputCache ?? "17839, 13561, 100"))
                {
                    result = form.GetInput();
                }

                if (result == null)
                    return;

                _addBNpcInputCache = result;

                var (baseId, a2, a3) = result.ParseArgs<uint, uint?, uint?>((1, null), (2, null));

                if (baseId > 0 && baseId < 1000000) // BattleNpc
                {
                    var nameId = a2 ?? 0;
                    var level = checked((byte)(a3 ?? 1));

                    if (local)
                    {
                        var me = _host.EntityProvider.GetMyself() ?? throw new InvalidOperationException("Could not find your character.");
                        var bnpc = _host.DebugEntities.SpawnBNpc(baseId, nameId, level);
                        bnpc.Pos3D = me.Pos3D;
                        bnpc.Heading = me.Heading;
                        bnpc.SetReadyToDraw();
                        bnpc.EnableDraw();

                        _host.LogSim($"BNpc spawned: ID={bnpc.Id:X8}, BaseID={baseId}, NameID={nameId}, Index={bnpc.Entity.Identity.Slot}, Ptr={bnpc.Address.Hex()}");
                    }
                    else
                    {
                        var me = GetManualSpawnSource();
                        _host.DebugEntities.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
                        {
                            BNpcBaseId = baseId,
                            BNpcNameId = nameId,
                            Level = level,
                            Pos = me.Pos3D,
                            Heading = me.Heading
                        }, LogManualNetworkEntity);
                    }
                }

                else if (baseId > 2000000 && baseId < 3000000) // EventObject
                {
                    var timelineState = checked((ushort)(a2 ?? 1));
                    var objectIndex = checked((byte)(a3 ?? 39));

                    var me = _host.EntityProvider.GetMyself() ?? throw new InvalidOperationException("Could not find your character.");
                    var data = new EventObjectSpawnSpec
                    {
                        Index = objectIndex,
                        BaseId = baseId,
                        Pos = me.Pos3D,
                        Heading = me.Heading,
                        SharedTimelineState = timelineState,
                    };
                    var eobj = _host.DebugEntities.SpawnEObj(data);

                    _host.LogSim($"EObj spawned: ID={eobj.Id:X8}, BaseID={baseId}, TimelineState={timelineState}, Index={eobj.Identity.Slot} ({data.Index}), Ptr={eobj.Address.Hex()}");
                }
                else
                    throw new ArgumentOutOfRangeException(nameof(baseId), baseId, "This BaseID does not belong to a BattleNpc or EventObject.");
            }
            catch (Exception ex)
            {
                _host.LogError("Could not spawn the entity: " + ex);
            }
        }
    }
}
#pragma warning restore IDE1006
