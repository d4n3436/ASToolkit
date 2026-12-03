using System.Text;
using ASToolkit.Analysis.Scripting;
using ASToolkit.Formats;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Style;

namespace ASToolkit.Patching;

/// <summary>
/// Provides methods for installing generated levels as a third add-on next to the game's two.
/// </summary>
/// <remarks>
/// The levels are stored as <c>Maps/RANDOM/Level_NN</c>, and the game's scripts and play menu get the branches that
/// start and run the add-on.
/// </remarks>
public static partial class RandomAddOnInstaller
{
    /// <summary>
    /// Represents the folder of the add-on's levels under Maps.
    /// </summary>
    public const string FolderName = "RANDOM";
    private const string LabelKey = "Addon3";

    private static readonly ScriptEdit[] Edits =
    [
        new("Maps/COMMON.LGC", "#define GAME_TYPE_ADDON2   3", "#define GAME_TYPE_ADDON2   3\n#define GAME_TYPE_RANDOM   4"),
        new("Maps/COMMON.LGC", "PlayerMoney += LevelMoneyAddon2[LevelNumber];",
            "PlayerMoney += LevelMoneyAddon2[LevelNumber];\n        else if ( GetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_COMPAIGN) == GAME_TYPE_RANDOM )\n            PlayerMoney += LevelMoneyRandom[LevelNumber];"),
        new("Maps/COMMON.LGC", "if( LevelNumber == 10 )",
            "if( LevelNumber == 10 || ( GetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_COMPAIGN) == GAME_TYPE_RANDOM && LevelNumber == RANDOM_LEVELS ) )", 2),
        new("Maps/common_fame.lgc", "    type = \"AddOn2\";",
            "    type = \"AddOn2\";\n  else if( GetReg(GetDefaultRegPath(),\"GameType\",0) == GAME_TYPE_RANDOM )\n    type = \"Random\";"),
        new("Maps/common_fame.lgc", "    save += 300;",
            "    save += 300;\n  else if( GetReg(GetDefaultRegPath(),\"GameType\",0) == GAME_TYPE_RANDOM )\n    save += 400;"),
        new("Maps/SHOP.LGC", "    else if ( GetReg(GetDefaultRegPath(),\"GameType\",0) == GAME_TYPE_ADDON2 )",
            "    else if ( GetReg(GetDefaultRegPath(),\"GameType\",0) == GAME_TYPE_RANDOM )\n        text = Printf(\"text\\\\random_level_%02i.txt\",i);\n    else if ( GetReg(GetDefaultRegPath(),\"GameType\",0) == GAME_TYPE_ADDON2 )"),
        new("Maps/SHOP.LGC", "      else if ( GetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_COMPAIGN) == GAME_TYPE_ADDON2 )",
            "      else if ( GetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_COMPAIGN) == GAME_TYPE_RANDOM )\n        Load( Printf(\"maps\\\\random\\\\level_%02i.map\",i) );\n      else if ( GetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_COMPAIGN) == GAME_TYPE_ADDON2 )"),
        new("Maps/MAINMENU.LGC", "#define MENU_ADDON2   11", "#define MENU_ADDON2   11\n#define MENU_RANDOM   12"),
        new("Maps/MAINMENU.LGC", "          ChangeMenuState(MENU_ADDON2);",
            "          ChangeMenuState(MENU_ADDON2);\n        else if( MenuNDirUnderCursor()==5 )\n          ChangeMenuState(MENU_RANDOM);"),
        new("Maps/MAINMENU.LGC", "  else if( MenuState==MENU_SURVIVE )//Survive",
            "  else if( MenuState==MENU_RANDOM )//random add-on\n  {\n    if( StartEffectTime && GetEffectState(EFF_FADE) > 45 )\n    {\n      StartEffectTime = 0;\n      ResetGameParameters();\n      SetReg(GetDefaultRegPath(),\"GameType\",GAME_TYPE_RANDOM);\n      Load(\"maps\\\\shop.map\");\n    }\n  }\n  else if( MenuState==MENU_SURVIVE )//Survive"),
        new("strings.ini", "Addon=FIGHT FOR LIFE", "Addon=FIGHT FOR LIFE\nAddon3=GENERATED")
    ];

    private static readonly string[] PlayMenus = ["PlayWithAddon1.men", "PlayWithoutAddon1.men"];

    private static ReadOnlySpan<byte> TableStart => "// >>> generator: random add-on"u8;

    private static ReadOnlySpan<byte> TableEnd => "// <<< generator"u8;

    /// <summary>
    /// Writes the levels, their briefings, the money table and level count, and the branches and menu button that start
    /// the add-on, replacing anything installed before. Levels that weren't generated are copied from the campaign.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <param name="style">The style of the levels.</param>
    /// <param name="levels">The generated levels.</param>
    /// <param name="endMoney">The money paid at the end of each level, from level 1.</param>
    public static void InstallLevels(string gameFolder, GenerationStyle style, IReadOnlyList<PipelineLevel> levels, IReadOnlyList<int> endMoney)
    {
        string maps = Path.Combine(gameFolder, "Maps");
        var menus = PatchMenus(maps);
        RemoveLevels(gameFolder);
        string folder = Path.Combine(maps, FolderName);
        Directory.CreateDirectory(folder);
        int count = style.LevelCount;
        for (int number = 1; number <= count; number++)
        {
            var level = new GameLevel(GameType.Random, number);
            string target = Path.Combine(gameFolder, level.MapPath);
            var generated = levels.FirstOrDefault(candidate => candidate.GameLevel == level);
            if (generated is not null)
            {
                generated.Write(target);
                File.WriteAllText(Path.Combine(gameFolder, level.BriefingPath), generated.Briefing, GameTextEncoding.Cyrillic);
            }
            else
            {
                CopyCampaignLevel(gameFolder, new GameLevel(GameType.Campaign, number), level);
            }
        }

        WriteTable(maps, style, count, endMoney);
        foreach (var edit in Edits)
        {
            ScriptEditor.Apply(gameFolder, edit);
        }

        foreach ((string path, byte[] patched) in menus)
        {
            if (!File.Exists(path + ScriptEditor.BackupExtension))
            {
                File.Copy(path, path + ScriptEditor.BackupExtension);
            }

            File.WriteAllBytes(path, patched);
        }
    }

    /// <summary>
    /// Removes the add-on from a game folder by undoing the script edits and putting the menus back.
    /// </summary>
    /// <param name="gameFolder">The game folder.</param>
    /// <returns>The description of each change that was undone.</returns>
    public static IReadOnlyList<string> Remove(string gameFolder)
    {
        var done = new List<string>();
        string maps = Path.Combine(gameFolder, "Maps");
        foreach (var edit in Edits.Reverse())
        {
            if (ScriptEditor.UndoEdit(gameFolder, edit))
            {
                done.Add($"{edit.File} edit");
            }
        }

        string table = Path.Combine(maps, GameTable.CommonFileName);
        if (File.Exists(table))
        {
            byte[] text = File.ReadAllBytes(table);
            byte[] stripped = StripTable(text);
            if (!stripped.AsSpan().SequenceEqual(text))
            {
                File.WriteAllBytes(table, stripped);
                done.Add("Maps/common_table.lgc table");
            }

            string backup = table + ScriptEditor.BackupExtension;
            if (File.Exists(backup) && File.ReadAllBytes(backup).AsSpan().SequenceEqual(stripped))
            {
                File.Delete(backup);
            }
        }

        foreach (string menu in PlayMenus)
        {
            string path = Path.Combine(maps, menu);
            if (File.Exists(path + ScriptEditor.BackupExtension))
            {
                File.Copy(path + ScriptEditor.BackupExtension, path, overwrite: true);
                File.Delete(path + ScriptEditor.BackupExtension);
                done.Add($"Maps/{menu}");
            }
        }

        if (RemoveLevels(gameFolder))
        {
            done.Add($"Maps/{FolderName}");
        }

        return done;
    }

    private static Dictionary<string, byte[]> PatchMenus(string maps)
    {
        var menus = new Dictionary<string, byte[]>();
        foreach (string menu in PlayMenus)
        {
            string path = Path.Combine(maps, menu);
            if (File.Exists(path))
            {
                string source = File.Exists(path + ScriptEditor.BackupExtension) ? path + ScriptEditor.BackupExtension : path;
                menus.Add(path, PatchMenu(File.ReadAllBytes(source), LabelKey));
            }
        }

        return menus;
    }

    private static bool RemoveLevels(string gameFolder)
    {
        bool removed = false;
        string folder = Path.Combine(gameFolder, "Maps", FolderName);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
            removed = true;
        }

        string text = Path.Combine(gameFolder, "Text");
        if (Directory.Exists(text))
        {
            foreach (string briefing in Directory.EnumerateFiles(text, "random_level_*.txt"))
            {
                File.Delete(briefing);
            }
        }

        return removed;
    }

    private static void CopyCampaignLevel(string gameFolder, GameLevel source, GameLevel target)
    {
        foreach (string extension in new[] { ".map", ".lgc" })
        {
            File.Copy(Path.ChangeExtension(Path.Combine(gameFolder, source.MapPath), extension), Path.ChangeExtension(Path.Combine(gameFolder, target.MapPath), extension), overwrite: true);
        }

        string briefing = Path.Combine(gameFolder, source.BriefingPath);
        if (File.Exists(briefing))
        {
            File.Copy(briefing, Path.Combine(gameFolder, target.BriefingPath), overwrite: true);
        }
    }

    private static void WriteTable(string maps, GenerationStyle style, int count, IReadOnlyList<int> endMoney)
    {
        string path = Path.Combine(maps, GameTable.CommonFileName);
        byte[] text = StripTable(File.ReadAllBytes(path));
        if (!File.Exists(path + ScriptEditor.BackupExtension))
        {
            File.WriteAllBytes(path + ScriptEditor.BackupExtension, text);
        }

        string newline = text.AsSpan().IndexOf("\r\n"u8) >= 0 ? "\r\n" : "\n";
        int[] money = GameTable.Parse(text)
            .GetArray(GameTable.GetLevelMoneyName(style == GenerationStyle.AddOn ? GameType.AddOn : GameType.Campaign))
            .ToArray();

        for (int level = 1; level < Math.Min(count, money.Length) && level <= endMoney.Count; level++)
        {
            money[level] = endMoney[level - 1];
        }

        string block = string.Join(newline, Encoding.ASCII.GetString(TableStart), $"#define RANDOM_LEVELS {count}", $"static int LevelMoneyRandom[] = {{ {string.Join(" ,", money)} }};", Encoding.ASCII.GetString(TableEnd), "");
        using var file = File.Create(path);
        file.Write(text);
        if (text.Length != 0 && text[^1] != (byte)'\n')
        {
            file.Write(Encoding.ASCII.GetBytes(newline));
        }

        file.Write(Encoding.ASCII.GetBytes(block));
    }

    private static byte[] StripTable(ReadOnlySpan<byte> text)
    {
        int start = text.IndexOf(TableStart);
        int end = text.IndexOf(TableEnd);
        if (start < 0 || end < start)
        {
            return text.ToArray();
        }

        int lineEnd = text[end..].IndexOf((byte)'\n');
        if (lineEnd < 0)
        {
            return text[..start].ToArray();
        }

        byte[] result = new byte[text.Length - (end + lineEnd + 1 - start)];
        text[..start].CopyTo(result);
        text[(end + lineEnd + 1)..].CopyTo(result.AsSpan(start));
        return result;
    }
}
