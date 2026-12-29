using Simulant.Simulation.Options;
using static Simulant.Simulation.SimPresetBase;

namespace Simulant.Content.U7a.Presets
{
    internal enum Dir4
    {
        [RandomEnum(N, W, S, E)]
        Random = -1,
        N = 0, W = 1, S = 2, E = 3
    }

    internal enum ExerciseDirection
    {
        [RandomEnum(N, NW, W, SW, S, SE, E, NE)]
        Random = -1,
        N = 0, NW = 1, W = 2, SW = 3, S = 4, SE = 5, E = 6, NE = 7
    }

    internal enum ExerciseTurn
    {
        [RandomEnum(Clockwise, Counterclockwise)]
        Random,
        Clockwise,
        Counterclockwise
    }

    internal static class U7aExerciseOptions
    {
        internal static ComboBoxOption<Dir4> Direction4(string property, string label)
            => Choice(property, label, Dir4.Random,
                (Dir4.Random, "Random"),
                (Dir4.N, "North (0)"),
                (Dir4.W, "West (1)"),
                (Dir4.S, "South (2)"),
                (Dir4.E, "East (3)"));

        internal static ComboBoxOption<ExerciseDirection> Direction(string property, string label)
            => Choice(property, label, ExerciseDirection.Random,
                (ExerciseDirection.Random, "Random"),
                (ExerciseDirection.N, "North (0)"),
                (ExerciseDirection.NW, "Northwest (1)"),
                (ExerciseDirection.W, "West (2)"),
                (ExerciseDirection.SW, "Southwest (3)"),
                (ExerciseDirection.S, "South (4)"),
                (ExerciseDirection.SE, "Southeast (5)"),
                (ExerciseDirection.E, "East (6)"),
                (ExerciseDirection.NE, "Northeast (7)"));

        internal static ComboBoxOption<ExerciseTurn> Turn(string property, string label)
            => Choice(property, label, ExerciseTurn.Random,
                (ExerciseTurn.Random, "Random"),
                (ExerciseTurn.Clockwise, "Clockwise"),
                (ExerciseTurn.Counterclockwise, "Counterclockwise"));

        internal static CheckBoxOption FastOpeningOption() => new CheckBoxOption("FastOpening", "Fast first cast", false,
            "The first cast takes 1 second and everything after it starts earlier.");
    }
}
