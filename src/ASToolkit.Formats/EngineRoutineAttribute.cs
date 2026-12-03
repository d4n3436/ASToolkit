namespace ASToolkit.Formats;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, AllowMultiple = true)]
internal sealed class EngineRoutineAttribute : Attribute
{
    public EngineRoutineAttribute(int address)
    {
        Address = address;
    }

    public int Address { get; }
}
