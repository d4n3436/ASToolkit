using ASToolkit.Generation.Campaign;
using ASToolkit.Generation.Model;

namespace ASToolkit.Generation.Grammar;

internal static class LabLayout
{
    private const float ArmsPerRoom = 0.8f;

    private static readonly Dictionary<LabWing, Rule[]> Wings = new()
    {
        [LabWing.Suite] = GrammarBuilder.Suite, [LabWing.Research] = GrammarBuilder.Research, [LabWing.BigRoomHalls] = GrammarBuilder.BigRoomHalls, [LabWing.Gallery] = GrammarBuilder.Gallery,
        [LabWing.Echelon] = GrammarBuilder.Echelon, [LabWing.Airlock] = GrammarBuilder.Airlock, [LabWing.DepotSections] = GrammarBuilder.Sections, [LabWing.Dock] = GrammarBuilder.Dock
    };

    public static void Build(Level level, LevelBrief brief, Random random, int spawnClosets, WingHitPointBudget wingBudget)
    {
        bool isDark = brief.GateStyle == LevelStyle.Blackout;
        bool isOpen = brief.GateStyle == LevelStyle.Ungated;
        bool isIntro = brief.IsIntro && !isDark && !isOpen;
        int kids = Math.Clamp((brief.Rooms - (isDark ? 16 : 12)) / 4, 1, 4);
        int extra = Math.Clamp((brief.Rooms - 18) / 3, 0, 2);
        var gated = new[] { LabWing.Gallery, LabWing.Echelon, LabWing.Airlock, LabWing.Research, LabWing.BigRoomHalls };
        var dark = new[] { LabWing.DepotSections, LabWing.DepotSections, LabWing.DepotSections, LabWing.DepotSections, LabWing.Dock };
        var choices = isDark ? dark : isOpen ? [LabWing.BigRoomHalls] : isIntro ? [LabWing.Suite] : gated;
        var hint = brief.SecondWing;
        var wing = hint is not null && choices.Contains(hint.Value) ? hint.Value : choices[random.Next(choices.Length)];
        var rows = new List<Rule>(GrammarBuilder.Hub);
        rows.AddRange(isDark ? GrammarBuilder.NeckStart : GrammarBuilder.PlainStart);
        rows.AddRange(isDark ? [] : GrammarBuilder.MakeJoint(isOpen ? 0 : 1, isOpen ? RoomRole.None : RoomRole.GateRoom));
        rows.AddRange(Wings[wing].Select(row => isOpen && row.Operation == Operation.Frame ? row with { Phase = 0 } : row));
        var ring = GrammarBuilder.MakeRing(0, isDark || isOpen, isDark ? 35 : 75);
        if (isDark || isOpen)
        {
            rows.AddRange(ring);
            rows.AddRange(GrammarBuilder.MakeClump(0, 100, false, 2 + extra, isDark ? 35 : 75, kids));
        }
        else
        {
            rows.AddRange(GrammarBuilder.MakeClump(0, 100, true, 1, 75, kids));
            rows.AddRange(ring);
        }
        rows.AddRange(isIntro ? [] : GrammarBuilder.MakeClump(isDark || isOpen ? 0 : 1, 70 + (extra * 10), false, isDark || isOpen ? 2 : 1, isDark ? 35 : 75, kids));
        rows.AddRange([new Rule(Operation.Frame, Phase: 0), new Rule(Operation.Trim, Label.Hub)]);
        rows.AddRange(GrammarBuilder.HubPillars);
        rows.AddRange(brief.Rooms >= GrammarBuilder.LargeLab ? GrammarBuilder.Arms : []);
        rows.AddRange(GrammarBuilder.SideRooms);
        rows.AddRange(GrammarBuilder.MakeArms((int)(brief.Rooms * ArmsPerRoom)));
        rows.AddRange(GrammarBuilder.MakeClosets(brief.SecretClosets, spawnClosets));
        rows.AddRange(GrammarBuilder.WingAnnexes);
        GrammarBuilder.Build(rows.ToArray(), level, random, brief.DynamiteSites, wingBudget, !isOpen);
        if (!isOpen)
        {
            level.SetGate(1, DoorStyle.Lock);
        }

        if (!level.TryFindRoom(RoomRole.End, out _) && level.TryFindRoom(RoomRole.Start, out int start))
        {
            var hops = Level.MeasureHops([level.TryFindRoom(RoomRole.Key, out int key) ? key : start], level.Joins.Where(join => join.Mark != JoinMark.Jammed).Select(join => new RoomPair(join.A, join.B)));
            var farthest = level.Rooms
                .Where(room => room.Kind == RoomKind.Room && room.Type != RoomType.Passage && (room.Role & (RoomRole.Closet | RoomRole.Secret)) == 0)
                .OrderByDescending(room => room.Role.HasFlag(RoomRole.SecondWing))
                .ThenByDescending(room => hops.GetValueOrDefault(room.Id))
                .First();

            farthest.Role |= RoomRole.End;
        }
    }
}
