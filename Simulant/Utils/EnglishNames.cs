using System;
using System.Collections.Generic;
using System.Globalization;

namespace Simulant.Utils
{
    /// <summary>Written by translate.py. English text for names that stay Chinese in the code and in saved settings.</summary>
    internal static class EnglishNames
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["回收"] = "Away",
            ["跟随"] = "Heel",
            ["移动"] = "Place",
            ["待命"] = "Stay",
            ["截击"] = "Guard",
            ["等待指示"] = "Steady",
            ["正八方"] = "Straight",
            ["斜八方"] = "Tilted",
            ["Spread八方"] = "Spread",
            ["火雷冰"] = "Always lightning",
            ["火冰雷"] = "Always ice",
            ["火"] = "Fire",
            ["雷"] = "Lightning",
            ["冰"] = "Ice",
            ["Defam"] = "defam",
            ["Stack"] = "stack",
            ["BlueTether"] = "blue tether",
            ["GreenTether"] = "green tether",
            ["MT"] = "T1",
            ["ST"] = "T2",
        };

        internal static string Of(object value)
        {
            var name = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            return Names.TryGetValue(name, out var english) ? english : name;
        }
    }
}
