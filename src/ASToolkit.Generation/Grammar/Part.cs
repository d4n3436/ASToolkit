using System.Drawing;

namespace ASToolkit.Generation.Grammar;

internal sealed record Part(Label Id, int Number, Rule Rule)
{
    public List<Rectangle> Rects { get; set; } = [];

    public int Depth { get; init; }
}
