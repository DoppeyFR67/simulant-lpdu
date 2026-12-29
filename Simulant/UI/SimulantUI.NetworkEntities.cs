using Simulant.Core.Entity;
using Simulant.Simulation.Runtime;
using Simulant.Utils;
using System;
using System.Numerics;
using System.Windows.Forms;
using static Simulant.Utils.Maths;

namespace Simulant.UI
{
    public partial class SimulantUI
    {
        private string _networkNpcInput = "4909, 3765, 90";
        private NetworkPlayerSpawnSpec _networkPlayerInput;

        private ContextMenuStrip ConfigureNetworkEntityMenu()
        {
            var menu = new ContextMenuStripEx(components);
            var npc = menu.Items.Add("Spawn network NPC…", null, (_, __) => RunManualEntityAction(SpawnManualNetworkNpc));
            var player = menu.Items.Add("Spawn network player…", null, (_, __) => RunManualEntityAction(SpawnManualNetworkPlayer));
            var local = menu.Items.Add("Spawn local entity (fallback)…", null, (_, __) => RunManualEntityAction(() => SpawnManualEntity(true)));
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Remove debug and spawned entities", null, (_, __) => RunManualEntityAction(() =>
            {
                _host.StopDebugEntities();

                if (_host.HasPendingDebugEntityCleanup)
                    _host.LogWarning("Debug mode stopped, but some entities are left. See the errors in the log, then remove them again to retry.");
                else
                    _host.LogSim("Debug test stopped, spawned entities removed.");
            }));

            menu.Opening += (_, __) =>
            {
                var ready = _host.CanRunDebug;
                npc.Enabled = ready && _host.GameDataReady && !_host.GameDataLoading;
                player.Enabled = ready;
                local.Enabled = ready;
            };

            return menu;
        }

        private void RunManualEntityAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                _host.LogError("Could not do that with the entity: " + error);
            }
            finally
            {
                UpdateControlStates();
            }
        }

        private Character GetManualSpawnSource()
        {
            _host.EnsureDebugAllowed();

            var source = _host.EntityProvider.GetMyself();

            if (source == null || !source.IsAlive)
                throw new InvalidOperationException("Could not find your character, so there is no spot to spawn at.");

            return source;
        }

        private static Vector3 GetManualSpawnPosition(Character source)
            => source.Pos3D + new Vector3(Polar(3, source.Heading), 0);

        private void SpawnManualNetworkNpc()
        {
            GetManualSpawnSource();
            string input;

            using (var form = new SimpleInputForm("Spawn network NPC",
                "Enter: base ID, name ID (optional), level (optional).\nExample: 4909, 3765, 90\n\nThe character appears in front of you and stays until you remove it or leave the sim.", _networkNpcInput))
                input = form.GetInput();

            if (input == null)
                return;

            var (baseId, nameId, level) = input.ParseArgs<uint, uint?, uint?>((1, null), (2, null));

            // 对话框打开期间可能切图，提交时重新获取玩家并验证模拟状态。
            var source = GetManualSpawnSource();
            var spec = new NetworkNpcSpawnSpec
            {
                BNpcBaseId = baseId,
                BNpcNameId = nameId ?? 0,
                Level = checked((byte)(level ?? 1)),
                Pos = GetManualSpawnPosition(source),
                Heading = source.Heading
            };
            _host.DebugEntities.SpawnNetworkBNpc(spec, LogManualNetworkEntity);
            _networkNpcInput = input;
            _host.LogSim("Network NPC requested, waiting for it to appear.");
        }

        private void SpawnManualNetworkPlayer()
        {
            var source = GetManualSpawnSource();
            NetworkPlayerSpawnSpec spec;

            using (var form = new NetworkPlayerForm(source.Job, source.Level, _networkPlayerInput))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                    return;

                spec = form.GetSpec();
            }

            source = GetManualSpawnSource();
            spec.Pos = GetManualSpawnPosition(source);
            spec.Heading = source.Heading;
            _host.DebugEntities.SpawnNetworkPlayer(spec, LogManualNetworkEntity);
            _networkPlayerInput = spec;
            _host.LogSim("Network player requested, waiting for it to appear.");
        }

        private void LogManualNetworkEntity(SimActor actor)
            => _host.LogSim($"Network character ready: entity {actor.Id:X8}, battle list slot {actor.Entity.Identity.Slot / 2}. " +
                "Check how it looks and that you can target it. It stays until you remove it: right-click Menu → Debug → Add entity.");
    }
}
