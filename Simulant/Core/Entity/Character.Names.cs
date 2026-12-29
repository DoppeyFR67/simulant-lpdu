using Simulant.Game;
using Simulant.Game.FFCS.Client.Game.Object;
using System;

namespace Simulant.Core.Entity
{
    public sealed partial class Character
    {
        internal byte[] ReadNameBytes()
        {
            var bytes = Native.GetName().ReadBytes(64);

            if (bytes == null || bytes.Length != 64 || Array.IndexOf(bytes, (byte)0) < 0)
                throw new InvalidOperationException("The player name was not read completely, so a temporary name cannot be saved or restored.");

            return bytes;
        }

        internal void SetNameBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length != 64 || Array.IndexOf(bytes, (byte)0) < 0)
                throw new ArgumentException("The player name must be a 64 byte buffer that ends with a zero.", nameof(bytes));

            if (GameObject.SetNameFuncPtr == IntPtr.Zero)
                throw new InvalidOperationException("The rename function was not found. Initialize again.");

            var memory = GameInterop.Connection.Memory;
            var buffer = IntPtr.Zero;

            try
            {
                buffer = memory.AllocateMemory(64);

                if (buffer == IntPtr.Zero)
                    throw new InvalidOperationException("Could not allocate memory for the player name.");

                if (memory.WriteBytes(buffer, bytes) != 64)
                    throw new InvalidOperationException("The player name was not written completely.");

                // 写入前重新核对实体身份；只将远程地址传给原生函数。
                Native.Ptr.As<GameObject>().SetName(buffer);
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                    memory.FreeMemory(buffer);
            }
        }
    }
}
