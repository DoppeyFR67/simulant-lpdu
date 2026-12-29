using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Presets;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Timeline;
using System.Linq;
using static Simulant.Content.U6b.Scene;
using static Simulant.Simulation.SimPresetBase;

namespace Simulant.Content.U6b.Mechanics
{
    /// <summary>天箭或地火后的宇宙龙炎。读条结束后再按实际站位选出双死刑和分摊目标。</summary>
    internal static class 宇宙龙炎
    {
        internal static SimTimeline Build(U6bPreset preset, double hitAt)
            => new SimTimeline()
                .At(0, () => preset.Scene.OmegaP6.Cast(Actions.宇宙龙炎_读条), "Cosmo Dive cast")
                .At(hitAt, () => ResolveDive(preset), "Cosmo Dive hits");

        /// <summary>两次近点死刑和远点分摊共用一次引导名单。</summary>
        private static void ResolveDive(U6bPreset preset)
        {
            var scene = preset.Scene;
            var order = scene.Snapshot().Nearest(Center, 8);
            scene.Run(CreateDive(order[7].Slot, false));
            scene.Run(CreateDive(order[0].Slot, true));
            scene.Run(CreateDive(order[1].Slot, true));

            AreaCheck CreateDive(int slot, bool tank)
            {
                var action = tank ? Actions.宇宙龙炎_死刑 : Actions.宇宙龙炎_分摊;
                // 龙炎的完整特效需要指定引导者为目标。
                var target = scene.Party[slot];
                return new AreaCheck(tank ? "Cosmo Dive tankbuster (closest)" : "Cosmo Dive stack (furthest)", action, centerSlot: slot)
                {
                    RequiredPlayers = tank ? 1 : 6,
                    FailureSeverity = MechanicFailureSeverity.Warning,
                    Heading = scene.OmegaP6.Heading,
                    Failed = result => ReportFailure(result, slot, tank),
                    Rule = members => tank
                        ? (slot < 2 && members.All(member => member.Slot < 2) ? null : "Both tanks must bait the busters up close, each one alone")
                        : (slot >= 2 && members.All(member => member.Slot >= 2) ? null : "A non-tank must bait the stack from far away and all six non-tanks must share it")
                }.FromDummy(scene, target, scene.OmegaP6.Pos);
            }

            void ReportFailure(CheckResult result, int target, bool tank)
            {
                var error = !tank
                    ? result.DescribeFailure($"Cosmo Dive stack baited by {Roles[target]}", Enumerable.Range(2, 6), target)
                    : target < 2
                        ? result.DescribeFailure($"Cosmo Dive tankbuster baited by {Roles[target]}", new[] { target }, target)
                        : MechanicError.Rule($"{Roles[target]} baited a Cosmo Dive tankbuster by mistake", result.Participants.Select(member => member.Slot), result.Reason);
                if (tank ? target >= 2 : target < 2)
                    error.WithAttribution(new[] { target }, tank ? "you were too close and baited a tankbuster" : "you were too far and baited the stack");
                preset.Report(error, result);
            }
        }
    }
}
