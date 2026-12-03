namespace ASToolkit.Bot;

internal readonly record struct AttackProfile(int Damage, float BlastRadius, bool CanHurtOwnArmy, float Reach = float.MaxValue, int Rounds = 1, float BlastHeight = float.MaxValue);
