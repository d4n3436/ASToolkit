using System.CommandLine;
using ASToolkit.Generation.Style;

namespace ASToolkit.Cli.Commands;

internal sealed class PreviewSettings : GameSettings, ICommandSettings<PreviewSettings>
{
    private static readonly Option<int> SeedOption = new("--seed", "-s") { Description = "The seed.", HelpName = "SEED", Required = true };

    private static readonly Option<int> LevelOption = new("--level", "-l") { Description = "The level number, starting at 1.", HelpName = "LEVEL", Required = true };

    private static readonly Option<bool> AddOnStyleOption = new("--addon-style") { Description = "Generate an add-on level instead of a campaign level." };

    private static readonly Option<string> OutOption = new("--out", "-o") { Description = "The map file to write, with the script written next to it.", HelpName = "MAP", Required = true };

    public PreviewSettings(ParseResult result) : base(result)
    {
        Seed = result.GetRequiredValue(SeedOption);
        Level = result.GetRequiredValue(LevelOption);
        IsAddOnStyle = result.GetValue(AddOnStyleOption);
        Out = result.GetRequiredValue(OutOption);
    }

    static IReadOnlyList<Symbol> ICommandSettings<PreviewSettings>.Symbols => [GameOption, SeedOption, LevelOption, AddOnStyleOption, OutOption];

    public int Seed { get; }

    public int Level { get; }

    public bool IsAddOnStyle { get; }

    public GenerationStyle Style => IsAddOnStyle ? GenerationStyle.AddOn : GenerationStyle.Campaign;

    public string Out { get; }

    static PreviewSettings ICommandSettings<PreviewSettings>.Read(ParseResult result) => new(result);

    public override string? GetValidationError() => base.GetValidationError() ?? (IsAddOnStyle
        ? Level >= 1 && Level <= GenerationStyle.AddOn.LevelCount ? null : $"The add-on level must be between 1 and {GenerationStyle.AddOn.LevelCount}."
        : Level >= 1 && Level <= GenerationStyle.Campaign.LevelCount ? null : $"The level must be between 1 and {GenerationStyle.Campaign.LevelCount}.");
}
