using Simulant.Game.FFCS.Client.Game.Character;
using System;
using System.Collections.Generic;

namespace Simulant.Simulation.Runtime
{
    /// <summary>模拟队员采用职能加职业简称，便于辨认点名与走位。</summary>
    internal static class SimPartyNames
    {
        internal static readonly IReadOnlyList<string> Names8 = Array.AsReadOnly(Enum.GetNames(typeof(Role8)));
        internal static readonly IReadOnlyList<string> Names4 = Array.AsReadOnly(Enum.GetNames(typeof(Role4)));
        internal static readonly IReadOnlyList<string> Shown8 = Array.AsReadOnly(new[] { "T1", "T2", "H1", "H2", "M1", "M2", "R1", "R2" });
        private static readonly string[] Jobs =
        { "ADV", "GLA", "PGL", "MRD", "LNC", "ARC", "CNJ", "THM", "CRP", "BSM", "ARM", "GSM", "LTW", "WVR", "ALC", "CUL", "MIN", "BTN", "FSH", "PLD", "MNK", "WAR", "DRG", "BRD", "WHM", "BLM", "ACN", "SMN", "SCH", "ROG", "NIN", "MCH", "DRK", "AST", "SAM", "RDM", "BLU", "GNB", "DNC", "RPR", "SGE", "VPR", "PCT"
        };

        internal static string Get(int partyIndex, Job job, int partySize = 8)
        {
            var roles = partySize == 4 ? Names4 : Shown8;
            if (partyIndex < 1 || partyIndex > roles.Count)
                throw new ArgumentOutOfRangeException(nameof(partyIndex), $"模拟职能序号必须在 1 至 {roles.Count} 之间。");

            if ((byte)job >= Jobs.Length)
                throw new ArgumentOutOfRangeException(nameof(job), "尚未定义该职业的中文简称。");

            return roles[partyIndex - 1] + " " + Jobs[(byte)job];
        }
    }
}
