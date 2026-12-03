using System.Numerics;
using ASToolkit.Formats;

namespace ASToolkit.Engine;

public partial class Map
{
    private static readonly InputStateBit[] InputStateBits =
    [
        new(InputFlags.LeftClick, ScriptInput.LeftClick),
        new(InputFlags.RightClick, ScriptInput.RightClick),
        new(InputFlags.LeftDown, ScriptInput.LeftDown),
        new(InputFlags.RightDown, ScriptInput.RightDown),
        new(InputFlags.Shift, ScriptInput.Shift),
        new(InputFlags.Ctrl, ScriptInput.Ctrl),
        new(InputFlags.Left, ScriptInput.Left),
        new(InputFlags.Right, ScriptInput.Right),
        new(InputFlags.Up, ScriptInput.Up),
        new(InputFlags.Down, ScriptInput.Down),
        new(InputFlags.First, ScriptInput.First),
        new(InputFlags.Second, ScriptInput.Second)
    ];

    /// <summary>
    /// Gets the shared data and frames of the hardware ground, or shared data without frames if there isn't a hardware ground.
    /// </summary>
    public Vid HardwareGroundVid => _vids[(int)KnownObject.HardwareGround] ?? EmptyVid;

    /// <summary>
    /// Gets a value indicating whether the map has a hardware ground.
    /// </summary>
    public bool HasHardwareGround => HardwareGroundVid != EmptyVid;

    /// <summary>
    /// Gets a value indicating whether the level script declared the mission complete.
    /// </summary>
    public bool HasWon => ReadScriptNumber("GameState"u8) == GameWon;

    /// <summary>
    /// Gets the dynamite sites still standing.
    /// </summary>
    public IReadOnlyList<Sprite> DynamiteSites => GetLiving(KnownObject.DynamiteSite, _livingSites);

    /// <summary>
    /// Gets the planted charges still burning.
    /// </summary>
    public IReadOnlyList<Sprite> ArmedDynamite => GetLiving(KnownObject.ArmedDynamite, _livingCharges);

    /// <summary>
    /// Gets the gamma applied to the whole screen.
    /// </summary>
    public Gamma Gamma => Session.Graphics.Gamma;

    /// <summary>
    /// Returns whether the sprites of an object ID are drawn into the ground texture when they are created and leave their layer in the next frame.
    /// </summary>
    /// <param name="vid">The vid of the object ID.</param>
    /// <returns><see langword="true"/> if the sprites are drawn into the ground texture; otherwise, <see langword="false"/>.</returns>
    public static bool IsBaked(Vid vid) => vid.Class == SpriteClass.BuiltTerrain && !SpriteCollector.IsHashed(vid);

    [EngineRoutine(0x00412a40)]
    internal void CreateEmptyHardwareGround()
    {
        if (_vidCount < (int)KnownObject.HardwareGround + 1)
        {
            _vidCount = (int)KnownObject.HardwareGround + 1;
        }

        _vids[(int)KnownObject.HardwareGround]?.Destruct();
        var vid = new VidHardware(this, KnownObject.HardwareGround, System.Drawing.Size.Truncate(Size), _weapons!);
        _vids[(int)KnownObject.HardwareGround] = vid;
        CreateSprite(vid, new Vector3(Size.ToVector2() * HalfShare, 0), default);
        Session.Error.Log("Create Empty Hardware Ground"u8);
    }
}
