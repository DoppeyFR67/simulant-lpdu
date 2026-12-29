using System;
using System.IO;

namespace Simulant.Game.Data
{
    /// <summary>解析用于离线准备的客户端配置路径。运行中的目标由 FFXIV 解析插件提供。</summary>
    internal static class FfxivInstallation
    {
        internal static string Resolve(string configuredPath)
        {
            var path = configuredPath?.Trim();
            if (string.IsNullOrEmpty(path))
                return null;

            if (!File.Exists(path))
                throw new FileNotFoundException($"The game path in the settings does not exist ({path}). Check it in Settings.", path);

            if (!string.Equals(Path.GetFileName(path), "ffxiv_dx11.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The game path must point to ffxiv_dx11.exe. Choose it again in Settings.");

            return Path.GetFullPath(path);
        }
    }
}
