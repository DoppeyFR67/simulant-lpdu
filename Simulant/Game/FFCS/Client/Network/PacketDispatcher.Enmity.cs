using Simulant.Game.FFCS.Client.Game.Network;
using System;

namespace Simulant.Game.FFCS.Client.Network
{
    public partial struct PacketDispatcher
    {
        // FFCS 未声明，签名来自 KodakkuAssist e5bd79f8。国服/国际服 7.58。
        // 当前目标仇恨入口。
        // https://github.com/moewcorp/KodakkuAssist/blob/e5bd79f841fe483e14a3dd22a04f845eab239026/KodakkuAssist/Module/GameEvent/Types/EnmityUpdate.cs
        [SigPattern("0F B6 02 45 33 C0")]
        public static IntPtr HandleUpdateHatePacketFuncPtr { get; set; }

        // FFCS 未声明。国服/国际服 7.58。
        // rcx 为路由实体编号，rdx 为包地址。
        // 入口按条目写入 UIState.Hater，并用实体编号查找名字。
        [SigPattern("48 89 74 24 20 57 48 83 EC 20 0F B6 02 33 F6 89 05 ?? ?? ?? ?? 48 8B FA 40 38 32")]
        public static IntPtr HandleUpdateHaterPacketFuncPtr { get; set; }

        /// <summary>通知客户端更新指定目标的小队仇恨；只传目标编号和远程包地址。</summary>
        public static void HandleUpdateHatePacket(uint targetId, UpdateHatePacket packet)
        {
            if (packet.MemberCount > UpdateHatePacket.Capacity)
                throw new ArgumentOutOfRangeException(nameof(packet), "A target aggro packet can have at most 8 members.");

            var function = HandleUpdateHatePacketFuncPtr;

            if (function == IntPtr.Zero)
                throw new InvalidOperationException("The game's target aggro function was not found.");

            function.Call<long>(targetId, RemoteInput.Struct(packet));
        }

        internal static void HandleUpdateHaterPacket(uint playerId, UpdateHaterPacket packet)
        {
            if (packet.EnemyCount > UpdateHaterPacket.Capacity)
                throw new ArgumentOutOfRangeException(nameof(packet), "An enemy list packet can have at most 32 targets.");

            var function = HandleUpdateHaterPacketFuncPtr;
            if (function == IntPtr.Zero)
                throw new InvalidOperationException("The game's enemy list function was not found.");

            function.Call(playerId, RemoteInput.Struct(packet));
        }
    }
}
