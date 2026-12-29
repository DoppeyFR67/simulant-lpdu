using Simulant.ACT;
using Simulant.Game;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Simulant.Core.Firewall
{
    internal sealed partial class FirewallService
    {
        private readonly PluginHost _host;
        private readonly object _gate = new object();

        private IEnumerable<Patch> Patches()
        {
            yield return _receivePatch;
            yield return _sendPacketPatch;
            foreach (var upstream in _upstreamSendPatches)
                yield return upstream;
            yield return _interactionPatch;
            yield return _zoneDisconnectPatch;
            yield return _playerCustomizePatch;
        }

        public FirewallService(PluginHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>收发包 Hook 均开启。</summary>
        public bool IsEnabled
        {
            get
            {
                lock (_gate)
                    return _receivePatch?.Enabled == true && _sendPacketPatch?.Enabled == true;
            }
        }

        /// <summary>仍持有入口恢复或代码洞释放责任，完整启用期间也为真。</summary>
        public bool HasPendingCleanup
        {
            get
            {
                lock (_gate)
                    return Patches().Any(patch => patch != null);
            }
        }

        public void Enable()
        {
            lock (_gate)
            {
                _host.EnsureFirewallAllowed();
                _host.CancelCastBeforeFirewall();

                try
                {
                    EnableInteractionHook();
                    EnableReceiveHook();
                    EnableSendHook();
                    EnableZoneDisconnectHook();
                    EnablePlayerCustomizePatch();
                    _host.PlayerActions?.UnlockJobActions(); // 关闭时不复原
                    _host.ZoneService.RecordInitialState();
                }
                catch (Exception enableError)
                {
                    try
                    {
                        DisableCore();
                        _host.ZoneService.ClearInitialState();
                    }
                    catch (Exception rollbackError)
                    {
                        throw new AggregateException("The firewall could not be turned on and the changes could not be undone. They will be cleaned up on the next try.",
                            enableError, rollbackError);
                    }

                    throw;
                }
            }
        }

        public void Disable()
        {
            var zone = _host.ZoneService;
            if ((zone.HasPendingReturn || (IsEnabled && !zone.HasOfflinePractice)) && !zone.ExitToInitialTerritory())
                throw new InvalidOperationException("Could not restore the zone or character from before the firewall, so the firewall stays as it is.");
            zone.ExitOfflinePractice();
            try
            {
                lock (_gate)
                {
                    DisableCore();
                    _host.ZoneService.ClearInitialState();
                }
            }
            finally
            {
                ResetPlayerActions();
            }
        }

        /// <summary>退出模拟等前置清理失败时，仅在确认绑定进程已退出后重置防火墙。</summary>
        public bool TryResetExitedProcess()
        {
            lock (_gate)
            {
                var patches = Patches().Where(patch => patch != null).ToArray();
                if (patches.Length == 0 || patches.Any(patch => !patch.HasProcessExited))
                    return false;

                ResetExitedHook();
                _receivePatch = _sendPacketPatch = _interactionPatch = _zoneDisconnectPatch = null;
                _upstreamSendPatches = Array.Empty<Patch>();
                _playerCustomizePatch = null;
                _host.ZoneService.ClearInitialState();
                ResetPlayerActions();
                return true;
            }
        }

        /// <summary>处理进程切换：恢复仍可访问的旧进程，丢弃连接已关闭或内存实例已改绑的旧归属。</summary>
        public void ResetProcess()
        {
            try
            {
                lock (_gate)
                    DisableCore();
            }
            finally
            {
                ResetPlayerActions();
            }
        }

        private void DisableCore()
        {
            DisablePlayerCustomizePatch();
            DisableZoneDisconnectHook();
            DisableReceiveHook();
            DisableSendHook();
            DisableInteractionHook();
        }

        private bool EnableOptionalHook(ref Patch patch, Patch candidate, string warning)
        {
            patch = candidate;
            if (patch.TryEnable(out var error, _host.LogWarning))
                return true;

            patch = null;

            _host.LogWarning(error.Message + " " + warning);
            return false;
        }

        private void ResetExitedHook()
        {
            try
            {
                XivPluginInterop.TryRestoreNetworkTimeout();
            }
            catch (Exception error)
            {
                _host.LogWarning($"The game has closed, and the network timer of the parsing plugin could not be restored: {error.Message}");
            }
            _host.LogWarning("Cleanup failed while turning off the firewall, but that game process is closed, so the firewall was reset.");
        }

        private void ResetPlayerActions()
        {
            try
            {
                _host.PlayerActions?.Reset();
            }
            catch (Exception error)
            {
                _host.LogWarning($"Could not reset your sim actions: {error.Message}");
            }
        }
    }
}
