namespace ASToolkit.Analysis.Levels;

/// <summary>
/// Provides extension members for <see cref="Building"/>.
/// </summary>
public static class BuildingExtensions
{
    extension(Building building)
    {
        /// <summary>Gets the floor set every level of the building lies on.</summary>
        public WallSet FloorSet => building switch
        {
            Building.Grounds => WallSet.Outdoor,
            Building.UndergroundLab or Building.OfficeBlock or Building.ConferenceBuilding or Building.School or Building.TrainingComplex => WallSet.Basement,
            Building.Warehouse or Building.Prison => WallSet.Concrete,
            _ => throw new ArgumentOutOfRangeException(nameof(building), building, "The building does not have a wall set.")
        };
    }
}
