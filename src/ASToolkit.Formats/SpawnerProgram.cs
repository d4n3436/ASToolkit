using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ASToolkit.Formats;

/// <summary>
/// Represents the payload of a 908 spawner, an action stack the engine runs from the end.
/// </summary>
public sealed class SpawnerProgram
{

    private static readonly byte[] DefaultTrailer = [0, 0, 0, 0, 3, 0, 0, 0];

    /// <summary>
    /// Gets a program without any actions.
    /// </summary>
    public static SpawnerProgram Empty => new() { Actions = [], Trailer = DefaultTrailer };

    /// <summary>
    /// Gets the actions in payload order.
    /// </summary>
    public required IReadOnlyList<StackAction> Actions { get; init; }

    /// <summary>
    /// Gets the bytes after the actions.
    /// </summary>
    public required byte[] Trailer { get; init; }

    /// <summary>
    /// Gets the monsters built by the spawner, in order.
    /// </summary>
    public IEnumerable<KnownObject> Monsters => Actions.Where(action => action.Act == (int)ActionCode.BuildUnit).Select(action => (KnownObject)action.Var1);

    /// <summary>
    /// Gets the trigger point and radius, or null if the spawner starts at once.
    /// </summary>
    public TriggerArea? Trigger
    {
        get
        {
            foreach (var action in Actions)
            {
                if (action.Act == (int)ActionCode.FlagmanTrigger)
                {
                    return new TriggerArea(new Point(action.Var1, action.Var2), action.Var3);
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Gets the waypoints of the spawned monsters in payload order.
    /// </summary>
    public IEnumerable<Point> Waypoints => Actions.Where(action => action.Act == (int)ActionCode.Move).Select(action => new Point(action.Var1, action.Var2));

    /// <summary>
    /// Parses a spawner payload.
    /// </summary>
    /// <param name="payload">The payload bytes.</param>
    /// <returns>The program, or null if the payload is too short.</returns>
    public static SpawnerProgram? Parse(ReadOnlySpan<byte> payload)
    {
        if (!StackAction.TryReadStack(payload, out var stack))
        {
            return null;
        }

        int end = sizeof(int) + Unsafe.SizeOf<StackAction>() * stack.Length;
        var actions = stack.ToArray();
        return new SpawnerProgram { Actions = actions, Trailer = payload[end..].ToArray() };
    }

    /// <summary>
    /// Creates a program that waits for its trigger, builds the monsters in order and sends them along the waypoints,
    /// starting with the first waypoint.
    /// </summary>
    /// <param name="monsters">The monsters to build, in order.</param>
    /// <param name="trigger">The trigger point and radius.</param>
    /// <param name="waypoints">The waypoints of the spawned monsters.</param>
    /// <returns>The program.</returns>
    public static SpawnerProgram Create(IEnumerable<KnownObject> monsters, TriggerArea trigger, IEnumerable<PointF> waypoints)
    {
        var actions = new List<StackAction>();
        foreach (var waypoint in waypoints.Reverse())
        {
            actions.Add(new StackAction((int)ActionCode.Move, (int)waypoint.X, (int)waypoint.Y, 0));
        }

        actions.Add(new StackAction((int)ActionCode.StopStack, 0, 0, 0));
        foreach (var monster in monsters)
        {
            actions.Add(new StackAction((int)ActionCode.BuildUnit, (int)monster, 0, 0));
        }

        actions.Add(new StackAction((int)ActionCode.FlagmanTrigger, trigger.Center.X, trigger.Center.Y, trigger.Radius));
        return new SpawnerProgram { Actions = actions, Trailer = DefaultTrailer };
    }

    /// <summary>
    /// Returns the payload bytes.
    /// </summary>
    /// <returns>The payload bytes.</returns>
    public byte[] ToPayload()
    {
        int end = sizeof(int) + Unsafe.SizeOf<StackAction>() * Actions.Count;
        byte[] bytes = new byte[end + Trailer.Length];
        MemoryMarshal.Cast<byte, int>(bytes.AsSpan(0, sizeof(int)))[0] = Actions.Count;
        var written = MemoryMarshal.Cast<byte, StackAction>(bytes.AsSpan(sizeof(int), Unsafe.SizeOf<StackAction>() * Actions.Count));
        for (int actionIndex = 0; actionIndex < Actions.Count; actionIndex++)
        {
            var action = Actions[actionIndex];
            written[actionIndex] = action;
        }

        Trailer.CopyTo(bytes, end);
        return bytes;
    }
}
