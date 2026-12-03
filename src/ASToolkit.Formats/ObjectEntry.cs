namespace ASToolkit.Formats;

internal readonly record struct ObjectEntry(GameObject Object, string Name, string Path)
{
    public readonly GameObject Object = Object;
}
