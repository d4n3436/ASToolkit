namespace ASToolkit.Generation.Grammar;

internal readonly record struct Pick(Match Match, Label[] Labels, int? Number = null)
{
    public Label Label => Labels[0];

    public bool IsEmpty => Labels?.Length is null or 0;

    public static Pick Of(params Label[] labels) => new(Match.Labels, labels);

    public static Pick At(Label label, int number) => new(Match.Labels, [label], number);

    public static Pick Last(Label label) => new(Match.Last, [label]);

    public static implicit operator Pick(Label label) => Of(label);
}
