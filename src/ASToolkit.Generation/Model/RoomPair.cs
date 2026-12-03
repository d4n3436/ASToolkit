namespace ASToolkit.Generation.Model;

internal readonly record struct RoomPair(int A, int B)
{
    public static RoomPair CreateOrdered(int first, int second) => new(Math.Min(first, second), Math.Max(first, second));
}
