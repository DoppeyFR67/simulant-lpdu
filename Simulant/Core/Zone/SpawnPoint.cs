using System;
using System.Numerics;

namespace Simulant.Core.Zone
{
    internal enum SpawnPointSource
    {
        EntranceCircle,
        PublicContent,
        PublicContentExit,
        Aetheryte,
        Warp,
        Level,
        EntranceRange,
        PlayerRange,
        GreenScreen,
        DeepDungeonBoss,
        DeepDungeonBossRange,
        MapCenter
    }

    internal sealed class SpawnPoint
    {
        internal SpawnPoint(Vector3 position, SpawnPointSource source, EntranceCircle circle = null)
        {
            Position = position;
            Source = source;
            Circle = circle;
        }

        internal Vector3 Position { get; }
        internal SpawnPointSource Source { get; }
        internal EntranceCircle Circle { get; }

        public override string ToString()
        {
            string source;
            switch (Source)
            {
                case SpawnPointSource.EntranceCircle:
                    source = $"Entrance circle {Circle.LayoutId:X}";
                    break;
                case SpawnPointSource.PublicContent:
                    source = "Duty entrance";
                    break;
                case SpawnPointSource.PublicContentExit:
                    source = "Duty exit";
                    break;
                case SpawnPointSource.Aetheryte:
                    source = "Aetheryte";
                    break;
                case SpawnPointSource.Warp:
                    source = "Warp";
                    break;
                case SpawnPointSource.Level:
                    source = "Set point";
                    break;
                case SpawnPointSource.EntranceRange:
                    source = "Entrance area";
                    break;
                case SpawnPointSource.GreenScreen:
                    source = "Green screen";
                    break;
                case SpawnPointSource.DeepDungeonBoss:
                    source = "Boss room";
                    break;
                case SpawnPointSource.DeepDungeonBossRange:
                    source = "Boss area";
                    break;
                case SpawnPointSource.MapCenter:
                    source = "Guess from the map";
                    break;
                default:
                    source = "Spawn area";
                    break;
            }

            return FormattableString.Invariant($"{source} ({Position.X:0}, {Position.Y:0}, {Position.Z:0})");
        }
    }

    internal sealed class EntranceCircle
    {
        internal EntranceCircle(uint layoutId, Vector3 position)
        {
            LayoutId = layoutId;
            Position = position;
        }

        internal uint LayoutId { get; }
        internal Vector3 Position { get; }
    }
}
