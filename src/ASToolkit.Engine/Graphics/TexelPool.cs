namespace ASToolkit.Engine;

internal sealed class TexelPool
{
    private readonly Dictionary<int, Stack<ushort[]>> _free = [];

    public ushort[] Rent(int length)
    {
        if (length == 0 || !_free.TryGetValue(length, out var stack) || stack.Count == 0)
            return new ushort[length];

        var texels = stack.Pop();
        Array.Clear(texels);

        return texels;
    }

    public void Return(ushort[] texels)
    {
        if (texels.Length == 0)
            return;

        if (!_free.TryGetValue(texels.Length, out var stack))
        {
            stack = new Stack<ushort[]>();
            _free.Add(texels.Length, stack);
        }

        stack.Push(texels);
    }
}
