namespace ASToolkit.Generation.Buildings;

internal readonly record struct HostPick<TNode>(HostKind Kind, TNode? Node = null)
    where TNode : class;
