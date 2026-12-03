namespace ASToolkit.Bot;

internal static class PlayerItemSlot
{
    public const int LifeImplant = 0;
    public const int StrengthImplant = 1;
    public const int SpeedImplant = 2;
    public const int AccuracyImplant = 3;
    public const int GreenArmor = 4;
    public const int Lives = 7;
    public const int Flashlight = 8;
    public const int RescueKit = 10;
    public const int Drone = 11;
    public const int Count = 12;
    public const int MaxLives = 5;

    public static ReadOnlySpan<byte> ScriptVariable => "PlayerItem"u8;
}
