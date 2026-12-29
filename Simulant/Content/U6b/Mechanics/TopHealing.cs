using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Simulant.Content.U6b.Mechanics
{
    /// <summary>
    /// Damage of The Omega Protocol and the LPDU mitigation plan.
    /// Damage: Tuufless mitigation notes and the raw damage sheet by its raid group, P1 checked against recorded pulls.
    /// Plan: "LPDU TOP Mitigation Sheet". See SOURCES-healing.md.
    /// </summary>
    internal static class TopHealing
    {
        // Measured in recorded P1 pulls: tanks take 61% of what a melee takes from the same raidwide.
        private const double TankShare = 0.61;

        /// <summary>Magic hit on everyone. The number is for melee and ranged; healers and casters have better magic defence.</summary>
        private static AttackDamage Magic(string name, uint damage, int shared = 0)
            => new AttackDamage(name, damage, (uint)(damage * TankShare), shared: shared);

        private static AttackDamage Auto(string name, uint tank) => new AttackDamage(name, (uint)(tank / TankShare), tank, physical: true);
        private static AttackDamage Buster(string name, uint tank, bool physical = false)
            => new AttackDamage(name, (uint)(tank / TankShare), tank, physical, buster: true);

        internal static readonly IReadOnlyDictionary<uint, AttackDamage> P1 = new Dictionary<uint, AttackDamage>
        {
            [31741] = Auto("an auto-attack", 38000),
            [31492] = Magic("a Program Loop tower", 36000),
            [31498] = Magic("a Program Loop tether", 36000),
            [31502] = Magic("Guided Missile", 62000),
            [31503] = Magic("the Pantokrator stack", 58500, shared: 3),
            [31504] = Buster("Diffuse Wave Cannon", 60000),
            [31505] = Magic("Wave Cannon", 35000)
        };

        internal static readonly IReadOnlyDictionary<uint, AttackDamage> P2 = new Dictionary<uint, AttackDamage>
        {
            [31742] = Auto("an Omega-M auto-attack", 38000),
            [31743] = new AttackDamage("an Omega-F auto-attack", 62000, 38000),
            [32362] = Buster("Solar Ray", 184000),
            [32363] = Buster("Solar Ray", 184000),
            [31535] = Magic("Optimized Fire III", 35000),
            [31536] = Magic("Spotlight", 60000, shared: 4),
            [32629] = Buster("Optimized Bladedance", 206000, physical: true),
            [31528] = new AttackDamage("Beyond Defense", 19500, 12000, physical: true),
            [31538] = Magic("Optimized Meteor", 15000),
            [31529] = Magic("Pile Pitch", 35000, shared: 5),
            [31524] = Magic("Cosmo Memory", 94500),
            [31571] = Magic("Sniper Cannon", 74000),
            [31572] = Magic("High-powered Sniper Cannon", 78000, shared: 2)
        };

        /// <summary>P3 and P4 share a clock.</summary>
        internal static readonly IReadOnlyDictionary<uint, AttackDamage> P3 = new Dictionary<uint, AttackDamage>
        {
            [31744] = Auto("an auto-attack", 37000),
            [31573] = Magic("Hello, World", 78000),
            [31575] = Magic("a defamation", 40000),
            [31574] = Magic("a Hello World stack", 41000, shared: 2),
            [31587] = Magic("a tether break", 21000),
            [31588] = Magic("Critical Error", 92500),
            [31597] = Magic("a monitor hit", 52000),
            [31614] = Magic("a Wave Cannon spread", 35000),
            [31615] = Magic("a Wave Cannon stack", 52000, shared: 4),
            [31612] = Magic("Blue Screen", 76000)
        };

        internal static readonly IReadOnlyDictionary<uint, AttackDamage> P5 = new Dictionary<uint, AttackDamage>
        {
            [31745] = Auto("an Omega-M auto-attack", 37000),
            [31746] = new AttackDamage("an Omega-F auto-attack", 60600, 37000),
            [33196] = Buster("Solar Ray", 275000),
            [31489] = Buster("the second Solar Ray", 275000),
            [33197] = Buster("Solar Ray", 275000),
            [31490] = Buster("the second Solar Ray", 275000),
            [31624] = Magic("Run: Delta", 138000),
            [32788] = Magic("Run: Sigma", 138000),
            [32789] = Magic("Run: Omega", 138000),
            [31587] = Magic("a tether break", 26000),
            [31528] = new AttackDamage("Beyond Defense", 19500, 12000, physical: true),
            [31529] = Magic("Pile Pitch", 50000, shared: 5),
            [31597] = Magic("a monitor hit", 50000),
            [31625] = Magic("Near World", 50000),
            [31626] = Magic("Near World", 50000),
            [33040] = Magic("Distant World", 50000),
            [33041] = Magic("Distant World", 50000),
            [31602] = Magic("Hyper Pulse", 68000),
            [31604] = Magic("Sigma Wave Cannon", 73000),
            [31492] = Magic("a Sigma tower", 33000),
            [31493] = Magic("a Sigma tower", 33000, shared: 2),
            [32373] = Magic("Blaster", 50000),
            [32626] = Magic("Blind Faith", 72000)
        };

        internal static readonly IReadOnlyDictionary<uint, AttackDamage> P6 = new Dictionary<uint, AttackDamage>
        {
            [32223] = Magic("Flash Gale", 44000),
            [31649] = Magic("Cosmo Memory", 78000), // after tank LB3
            [31655] = Buster("Cosmo Dive", 260000),
            [31656] = Magic("the Cosmo Dive stack", 99000, shared: 6),
            [31659] = Magic("a Wave Cannon spread", 88500),
            [31658] = new AttackDamage("the Wave Cannon stack", 110500, 342000, buster: true),
            [32699] = Magic("a Cosmo Meteor spread", 106500),
            [31668] = Magic("a Cosmo Meteor flare", 81500),
            [31667] = Magic("the Cosmo Meteor stack", 55000, shared: 5),
            [31670] = Magic("Magic Number", 50400) // after tank LB3
        };

        /// <summary>One press of the sheet. Time is on the clock of the phase, in seconds, and is when the hit lands.</summary>
        internal sealed class Press
        {
            internal readonly double At;
            internal readonly string Who;
            internal readonly string[] Skills;

            internal Press(double at, string who, params string[] skills)
            {
                At = at;
                Who = who;
                Skills = skills;
            }
        }

        private static Press[] Shift(double offset, params Press[] presses)
            => presses.Select(press => new Press(press.At + offset, press.Who, press.Skills)).ToArray();

        // "T1 party", "T2 party" and "R1 party" are the party mitigation of that job. WHM and SCH are the healer rows of the sheet.
        // Where the sheet only says "Everything", SCH follows the public SCH guide and WHM uses all it has.
        internal static readonly Press[] PlanP1 = Shift(-0.6,
            new Press(47.1, "SCH", "Sacred Soil"),
            new Press(81.3, "T1", "Party", "Reprisal"),
            new Press(81.3, "M1", "Feint"),
            new Press(81.3, "R1", "Party"),
            new Press(81.3, "R2", "Magick Barrier"),
            new Press(81.3, "WHM", "Temperance", "Asylum"),
            new Press(81.3, "SCH", "Crit Spreadlo", "Fey Illumination", "Expedient", "Sacred Soil"),
            new Press(87.3, "SCH", "Consolation"),
            new Press(93.3, "T2", "Party", "Reprisal"),
            new Press(93.3, "M2", "Feint"),
            new Press(93.3, "R1", "Dismantle"),
            new Press(93.3, "R2", "Addle"),
            new Press(93.3, "WHM", "Liturgy of the Bell"),
            new Press(93.3, "SCH", "Consolation"));

        internal static readonly Press[] PlanP2 =
        {
            new Press(14.4, "SCH", "Sacred Soil"),
            new Press(109.8, "T1", "Party"),
            new Press(109.8, "T2", "Party"),
            new Press(109.8, "R1", "Party"),
            new Press(109.8, "R2", "Magick Barrier"),
            new Press(109.8, "WHM", "Temperance", "Asylum"),
            new Press(103, "SCH", "Crit Spreadlo", "Consolation"),
            new Press(109.8, "SCH", "Fey Illumination", "Expedient", "Sacred Soil"),
            new Press(113.5, "SCH", "Consolation"),
            new Press(113.5, "WHM", "Liturgy of the Bell")
        };

        internal static readonly Press[] PlanP3 = Shift(-32.45,
            new Press(41.3, "T1", "Reprisal"),
            new Press(41.3, "M1", "Feint"),
            new Press(41.3, "R2", "Addle"),
            new Press(41.3, "SCH", "Sacred Soil"),
            new Press(64.4, "T2", "Reprisal"),
            new Press(64.4, "M2", "Feint"),
            new Press(64.4, "SCH", "Crit Spreadlo"),
            new Press(85.4, "T1", "Party"),
            new Press(85.4, "WHM", "Temperance"),
            new Press(85.4, "SCH", "Expedient", "Consolation"),
            new Press(106.5, "T1", "Reprisal"),
            new Press(106.5, "R1", "Party"),
            new Press(106.5, "R2", "Magick Barrier"),
            new Press(106.5, "WHM", "Liturgy of the Bell"),
            new Press(106.5, "SCH", "Fey Illumination", "Consolation"),
            new Press(127.8, "T2", "Party"),
            new Press(127.8, "R1", "Dismantle"),
            new Press(119.6, "SCH", "Sacred Soil"), // early enough to have it back for Critical Error
            new Press(150.1, "T2", "Reprisal"),
            new Press(150.1, "M1", "Feint"),
            new Press(150.1, "R2", "Addle"),
            new Press(150.1, "SCH", "Sacred Soil", "Succor"))
            .Concat(Shift(144.45,
                new Press(21.8, "T1", "Reprisal", "Short R1"),
                new Press(21.8, "T2", "Short R2"),
                new Press(21.8, "SCH", "Crit Spreadlo"),
                new Press(27, "WHM", "Temperance"),
                new Press(27, "SCH", "Expedient", "Sacred Soil"),
                new Press(32, "T2", "Reprisal"),
                new Press(32, "SCH", "Consolation"),
                new Press(37, "R1", "Party"),
                new Press(37, "R2", "Magick Barrier"),
                new Press(47.2, "SCH", "Fey Illumination", "Consolation"),
                new Press(62, "M2", "Feint"),
                new Press(62, "SCH", "Sacred Soil"))).ToArray();

        internal static readonly Press[] PlanP5 = Shift(1,
            new Press(23.6, "T1", "Reprisal"),
            new Press(33, "T1", "Party"),
            new Press(33, "T2", "Party"),
            new Press(33, "R1", "Party"),
            new Press(40, "T2", "Reprisal", "Passage of Arms"),
            new Press(40, "M1", "Feint"),
            new Press(40, "R1", "Dismantle"),
            new Press(40, "R2", "Addle"),
            new Press(40, "SCH", "Sacred Soil", "Crit Spreadlo"),
            new Press(61.2, "WHM", "Liturgy of the Bell"),
            new Press(87, "SCH", "Consolation"),
            new Press(105.2, "T1", "Reprisal"),
            new Press(121.7, "T1", "Party"),
            new Press(121.7, "T2", "Reprisal", "Party"),
            new Press(121.7, "M2", "Feint"),
            new Press(121.7, "R1", "Party"),
            new Press(121.7, "R2", "Magick Barrier"),
            new Press(121.7, "WHM", "Temperance"),
            new Press(121.7, "SCH", "Sacred Soil", "Expedient", "Fey Illumination", "Consolation"),
            new Press(194.3, "T1", "Reprisal"),
            new Press(210.7, "T1", "Party"),
            new Press(210.7, "T2", "Reprisal", "Party"),
            new Press(210.7, "M1", "Feint"),
            new Press(218, "M2", "Feint"),
            new Press(210.7, "R1", "Party", "Dismantle"),
            new Press(210.7, "R2", "Addle"),
            new Press(210.7, "SCH", "Sacred Soil", "Consolation", "Crit Spreadlo"),
            new Press(245.4, "WHM", "Temperance", "Liturgy of the Bell"),
            new Press(245.4, "SCH", "Expedient"),
            new Press(276.8, "T1", "Reprisal"),
            new Press(299.7, "T1", "Party"),
            new Press(299.7, "T2", "Party"),
            new Press(299.7, "R1", "Party"),
            new Press(299.7, "SCH", "Sacred Soil"));

        // In the sheet, one tank does the LB3 for Cosmo Memory (T1 here) and the other presses Reprisal.
        internal static readonly Press[] PlanP6 = Shift(-54.5,
            new Press(67.8, "T2", "Reprisal"),
            new Press(67.8, "SCH", "Sacred Soil"),
            new Press(99.3, "T1", "Reprisal"),
            new Press(99.3, "M1", "Feint"),
            new Press(99.3, "R2", "Addle"),
            new Press(99.3, "SCH", "Sacred Soil", "Succor", "Expedient"),
            new Press(136, "T1", "Party"),
            new Press(136, "T2", "Party", "Reprisal"),
            new Press(136, "R1", "Party"),
            new Press(136, "SCH", "Succor", "Sacred Soil"),
            new Press(144.3, "SCH", "Crit Spreadlo"),
            new Press(169.9, "T1", "Reprisal"),
            new Press(169.9, "M2", "Feint"),
            new Press(169.9, "R2", "Magick Barrier"),
            new Press(169.9, "WHM", "Temperance"),
            new Press(169.9, "SCH", "Consolation", "Fey Illumination", "Sacred Soil", "Succor"),
            new Press(178.2, "T2", "Passage of Arms"),
            new Press(212.4, "T2", "Reprisal"),
            new Press(212.4, "M1", "Feint"),
            new Press(212.4, "R2", "Addle"),
            new Press(206, "SCH", "Sacred Soil"), // early enough to have it back for Cosmo Meteor
            new Press(212.4, "SCH", "Succor"),
            new Press(236.7, "T1", "Party", "Reprisal", "Short R1"),
            new Press(236.7, "T2", "Party", "Short R2"),
            new Press(236.7, "R1", "Party", "Dismantle"),
            new Press(236.7, "SCH", "Expedient", "Sacred Soil", "Succor"),
            new Press(242, "WHM", "Liturgy of the Bell"),
            new Press(254.7, "SCH", "Crit Spreadlo"),
            new Press(266.7, "T2", "Reprisal"),
            new Press(266.7, "M2", "Feint"));
    }
}
