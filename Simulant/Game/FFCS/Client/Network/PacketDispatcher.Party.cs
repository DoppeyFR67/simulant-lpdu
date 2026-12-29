using Simulant.Game.FFCS.Client.Game.Network;
using System;

namespace Simulant.Game.FFCS.Client.Network
{
    public partial struct PacketDispatcher
    {
        // AnoMech 1646a706：原生完整小队更新入口，第三个参数 0 表示主小队。
        [SigPattern("48 89 5C 24 ?? 55 56 57 41 54 41 55 41 56 41 57 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 ?? ?? ?? ?? 48 8B 0D ?? ?? ?? ?? 41 0F B6 D8")]
        public static IntPtr HandleUpdatePartyPacketFuncPtr { get; set; }

        /// <summary>通过客户端原生收包函数替换主小队名单。</summary>
        public static void HandleUpdatePartyPacket(UpdatePartyPacket packet)
        {
            if (packet.MemberCount > UpdatePartyPacket.Capacity)
                throw new ArgumentOutOfRangeException(nameof(packet), "A party packet can have at most 8 members.");

            if (packet.MemberCount != 0 && packet.LeaderIndex >= packet.MemberCount)
                throw new ArgumentOutOfRangeException(nameof(packet), "The leader index must point to a party member.");

            var function = HandleUpdatePartyPacketFuncPtr;

            if (function == IntPtr.Zero)
                throw new InvalidOperationException("The game's party update function was not found.");

            function.Call(0u, RemoteInput.Struct(packet), (byte)0);
        }
    }
}
