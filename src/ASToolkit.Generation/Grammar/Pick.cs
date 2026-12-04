namespace ASToolkit.Generation.Grammar;

internal readonly record struct Pick(Match Match, ReadOnlyMemory<Label> Labels, int? Number = null)
{
    public Label Label => Labels.Span[0];

    public bool IsEmpty => Labels.IsEmpty;

    public static Pick Of(params Label[] labels) => new(Match.Labels, labels);

    public static Pick At(Label label, int number) => Of(label) with { Number = number };

    public static Pick Last(Label label) => Of(label) with { Match = Match.Last };

    public static implicit operator Pick(Label label) => Of(label);
}
