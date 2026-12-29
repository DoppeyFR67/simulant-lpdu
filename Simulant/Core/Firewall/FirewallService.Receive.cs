using Simulant.ACT;
using Simulant.Game;

namespace Simulant.Core.Firewall
{
    internal sealed partial class FirewallService
    {
        /// <summary>防火墙开启期间拦截区域收包的补丁。</summary>
        private Patch _receivePatch;

        private static Patch CreateReceivePatch()
            => Patch.Overwrite(() => AddressStore.ForwardZonePacketFuncPtr, new byte[] { 0xC3 }); // ret

        private void EnableReceiveHook()
        {
            if (_receivePatch?.Enabled == true)
                return;

            _receivePatch = CreateReceivePatch();

            if (!XivPluginInterop.TrySuspendNetworkTimeout())
                _host.LogWarning("Could not turn off the network timer of the parsing plugin. If ACT shows a \"no data received\" popup at the bottom right, that is normal.");

            // 在 Zone 回调转发处返回，保留 NetworkModule 的出队和连接维护。
            _receivePatch.Enable(_host.LogWarning);
            _host.LogRuntime("Receive hook is on, zone packets are blocked.");
        }

        private void DisableReceiveHook()
        {
            if (_receivePatch == null)
                return;

            XivPluginInterop.TryRestoreNetworkTimeout();
            if (Patch.Disable(ref _receivePatch))
                _host.LogRuntime("Receive hook is off, packets come in normally again.");
        }
    }
}
