using System.CommandLine;
using ASToolkit.Generation.Style;

namespace ASToolkit.Cli.Commands;

internal sealed class GenerateSettings : GameSettings, ICommandSettings<GenerateSettings>
{
    private static readonly Option<int> SeedOption = new("--seed", "-s") { Description = "The seed.", HelpName = "SEED", Required = true };

    private static readonly Option<int> FirstOption = new("--first")
    {
        Description = "The first campaign level to generate; levels outside --first to --last are the campaign's own. Defaults to 1.",
        HelpName = "LEVEL",
        DefaultValueFactory = _ => 1
    };

    private static readonly Option<int> LastOption = new("--last") { Description = "The last campaign level to generate. Defaults to the last level of the campaign.", HelpName = "LEVEL", DefaultValueFactory = _ => GenerationStyle.Campaign.LevelCount };

    private static readonly Option<bool> AddOnStyleOption = new("--addon-style")
    {
        Description = "Generate the five levels of an add-on instead of the ten of the campaign, ignoring --first and --last. Either way the levels become the RANDOM add-on on the play menu."
    };

    public GenerateSettings(ParseResult result) : base(result)
    {
        Seed = result.GetRequiredValue(SeedOption);
        First = result.GetValue(FirstOption);
        Last = result.GetValue(LastOption);
        IsAddOnStyle = result.GetValue(AddOnStyleOption);
    }

    static IReadOnlyList<Symbol> ICommandSettings<GenerateSettings>.Symbols => [GameOption, SeedOption, FirstOption, LastOption, AddOnStyleOption];

    public int Seed { get; }

    public int First { get; }

    public int Last { get; }

    public bool IsAddOnStyle { get; }

    public GenerationStyle Style => IsAddOnStyle ? GenerationStyle.AddOn : GenerationStyle.Campaign;

    static GenerateSettings ICommandSettings<GenerateSettings>.Read(ParseResult result) => new(result);

    public override string? GetValidationError() => base.GetValidationError()
        ?? (IsAddOnStyle || First >= 1 && Last <= GenerationStyle.Campaign.LevelCount && First <= Last ? null : $"The levels must be between 1 and {GenerationStyle.Campaign.LevelCount}.");
}
