using Simulant.Game;
using Simulant.Game.FFCS.Client.Game.Control;

namespace Simulant.Core.Firewall
{
    internal sealed partial class FirewallService
    {
        /// <summary>拦截场景交互，避免本地操作等待服务器响应。</summary>
        private Patch _interactionPatch;

        private static Patch CreateObjectInteractionPatch()
            => Patch.Overwrite(() => TargetSystem.InteractWithObjectFuncPtr, Patch.ReturnZero, warnOnByteMismatch: false);

        private void EnableInteractionHook()
        {
            if (_interactionPatch?.Enabled == true)
                return;

            // 交互若开始等待服务器响应，会影响防火墙期间的本地操作。
            EnableOptionalHook(ref _interactionPatch, CreateObjectInteractionPatch(), "Could not block object interactions, maybe because of another plugin. Do not touch inn doors, retainer bells and so on while the firewall is on.");
        }

        private void DisableInteractionHook()
        {
            if (Patch.Disable(ref _interactionPatch))
                _host.LogRuntime("Object interactions are no longer blocked.");
        }
    }
}
