using System.Diagnostics;

namespace ASToolkit.Formats;

/// <summary>
/// Provides extension members for <see cref="GameType"/>.
/// </summary>
public static class GameTypeExtensions
{
    extension(GameType)
    {
        /// <summary>Gets the campaign and both add-ons.</summary>
        public static IReadOnlyList<GameType> Originals => [GameType.Campaign, GameType.AddOn, GameType.AddOn2];
    }

    extension(GameType type)
    {
        /// <summary>Gets the number of levels of the game.</summary>
        /// <exception cref="NotSupportedException">The game is the random add-on.</exception>
        public int LevelCount => type switch
        {
            GameType.Campaign => 10,
            GameType.AddOn or GameType.AddOn2 => 5,
            GameType.Random => throw new NotSupportedException("The level count of the random add-on depends on how it was installed."),
            _ => throw new UnreachableException()
        };

        /// <summary>Gets the levels of the game, in order.</summary>
        public IEnumerable<GameLevel> Levels => Enumerable.Range(1, type.LevelCount).Select(number => new GameLevel(type, number));
    }
}
