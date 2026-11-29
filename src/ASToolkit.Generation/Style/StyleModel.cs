using System.Collections.Frozen;
using ASToolkit.Formats;
using ASToolkit.Analysis.Levels;

namespace ASToolkit.Generation.Style;

/// <summary>
/// Represents the model of a generation style, made of its campaign, encounter and economy models and its object tables.
/// </summary>
public sealed partial class StyleModel
{
    private readonly FrozenDictionary<WallSet, WallClearanceTable> _wallClearance;
    private readonly FrozenDictionary<WallSet, DirectionTable> _directions;

    /// <summary>
    /// Initializes a new instance of the <see cref="StyleModel"/> class.
    /// </summary>
    /// <param name="style">The generation style.</param>
    /// <param name="relations">How objects stand by each other, walls and doorways.</param>
    /// <param name="wallClearance">The wall clearances by wall set.</param>
    /// <param name="directions">The wall directions by wall set.</param>
    /// <param name="campaign">The campaign model.</param>
    public StyleModel(GenerationStyle style, ObjectRelationTable relations, IReadOnlyDictionary<WallSet, WallClearanceTable> wallClearance,
        IReadOnlyDictionary<WallSet, DirectionTable> directions, CampaignModel campaign)
    {
        Style = style;
        Relations = relations;
        _wallClearance = wallClearance.ToFrozenDictionary();
        _directions = directions.ToFrozenDictionary();
        Campaign = campaign;
        FirstLevels = campaign.FirstLevels;
    }

    /// <summary>
    /// Gets the style of the model.
    /// </summary>
    public GenerationStyle Style { get; }

    /// <summary>
    /// Gets the campaign model of the style.
    /// </summary>
    public CampaignModel Campaign { get; }

    /// <summary>
    /// Gets the fight parameters of the style.
    /// </summary>
    public required EncounterModel Encounters { get; init; }

    /// <summary>
    /// Gets the pickup and objective parameters of the style.
    /// </summary>
    public required EconomyModel Economy { get; init; }

    /// <summary>
    /// Gets how objects stand by each other, walls and doorways.
    /// </summary>
    public ObjectRelationTable Relations { get; }

    /// <summary>
    /// Gets the level 1s whose kind of outdoor level a generated level 1 of the style builds.
    /// </summary>
    public IReadOnlyList<DonorCandidate> FirstLevels { get; init; }

    /// <summary>
    /// Creates the model of a style.
    /// </summary>
    /// <param name="style">The generation style.</param>
    /// <param name="objects">The game's object table.</param>
    /// <returns>The model of the style.</returns>
    public static StyleModel Create(GenerationStyle style, ObjectTable objects) => style == GenerationStyle.AddOn ? CreateAddOn(objects) : CreateCampaign(objects);

    /// <summary>
    /// Returns how far the objects of a wall set stand from walls.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <returns>The wall clearances of the wall set.</returns>
    public WallClearanceTable GetWallClearance(WallSet wallSet) => _wallClearance[wallSet];

    /// <summary>
    /// Returns how the objects of a wall set face the walls they stand against.
    /// </summary>
    /// <param name="wallSet">The wall set.</param>
    /// <returns>The wall directions of the wall set.</returns>
    public DirectionTable GetDirections(WallSet wallSet) => _directions[wallSet];

    private static StyleModel CreateAddOn(ObjectTable objects)
    {
        var campaign = CreateCampaign(objects);
        var wallClearance = campaign._wallClearance.ToDictionary();
        wallClearance[WallSet.Outdoor] = CreateAddOnOutdoorClearance();
        return new StyleModel(GenerationStyle.AddOn, campaign.Relations, wallClearance, campaign._directions, campaign.Campaign)
        {
            Encounters = campaign.Encounters,
            Economy = campaign.Economy,
            FirstLevels = CreateAddOnFirstLevels()
        };
    }
}
