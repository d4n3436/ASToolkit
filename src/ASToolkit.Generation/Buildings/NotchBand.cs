namespace ASToolkit.Generation.Buildings;

internal readonly record struct NotchBand(int MaxArea, (NotchPattern Pattern, float Weight)[] Patterns);
