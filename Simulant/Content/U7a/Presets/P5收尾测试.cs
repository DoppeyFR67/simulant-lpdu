using Simulant.Core.Environment;
using Simulant.Game.FFCS.Client.Network;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using Simulant.Simulation;
using System.Collections.Generic;
using System;

namespace Simulant.Content.U7a.Presets
{
    [PhaseSelectionOrder(5.01)]
    internal sealed class P5收尾测试 : P5完整
    {
        public override string Name => "P5 ending test";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 23);
        public override string Description => "Starts at the Paradise Lost cast, to check the P5 clear.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            new CheckBoxOption(nameof(UseNativeClearEvent), "Real cutscene (test)", false,
                "With the firewall on, runs the duty's clear event as in the replay.")
        };

        private const byte ClearEventType = 0x0D;
        private uint _clearEventId;

        public bool UseNativeClearEvent { get; set; }

        protected override int HelperCount => 1;

        protected override double OpeningLeadIn => 0;

        protected override void BeforeMainTimeline()
        {
            Scene.Pandora.Entity.SetNetworkVitals(4419532);
            Scene.Pandora.SetTargetable(true);
            Scene.PreparePandoraParty(Self, openingStun: false);
        }

        protected override SimTimeline BuildExercise() => ParadiseLost();

        protected override void StartClearTransition()
        {
            if (!UseNativeClearEvent)
            {
                base.StartClearTransition();
                return;
            }

            if (!_host.FirewallService.IsEnabled)
                throw new InvalidOperationException("The real cutscene test needs the firewall to be on.");

            var eventId = Scene.EntityManager.DirectorId;
            if (eventId == 0 || !PacketDispatcher.EventHandlersReady)
                throw new InvalidOperationException("The cutscene entry of this duty is not ready yet.");

            var playerId = (ulong)Scene.Party[Self].Id;
            _clearEventId = eventId;
            PacketDispatcher.HandleEventStartPacket(eventId, playerId, ClearEventType, 1, 1);
            PacketDispatcher.HandleEventPlayPacket(playerId, eventId, 3, 0x08502403,
                new uint[] { 3560, 1, 18, 0, 0 });
        }

        protected override void FinishClearTransition(uint frames)
        {
            if (!UseNativeClearEvent)
            {
                base.FinishClearTransition(frames);
                return;
            }

            if (_clearEventId != 0)
            {
                PacketDispatcher.HandleEventFinishPacket(_clearEventId, ClearEventType, 1, 1);
                _clearEventId = 0;
            }
        }
    }
}
