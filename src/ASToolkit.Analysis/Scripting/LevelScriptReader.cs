using System.Drawing;
using ASToolkit.Engine.IO;
using ASToolkit.Engine.Scripts;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Scripting;

/// <summary>
/// Provides methods for reading level scripts.
/// </summary>
public static class LevelScriptReader
{
    private const string RootFileName = "level.lgc";

    /// <summary>
    /// Reads the summary of a level script file and opens its includes from a game folder.
    /// </summary>
    /// <param name="gameFolder">The game folder the includes are opened from.</param>
    /// <param name="path">The path of the level script.</param>
    /// <param name="version">The version of the script language the level script is written in.</param>
    /// <returns>The summary of the level script, or an empty summary if the file doesn't exist.</returns>
    public static LevelScriptSummary Read(string gameFolder, string path, ScriptVersion version) =>
        File.Exists(path) ? Parse(File.ReadAllBytes(path), gameFolder, version) : new LevelScriptSummary();

    /// <summary>
    /// Reads the summary of a level script from its bytes and opens its includes from a game folder.
    /// </summary>
    /// <param name="data">The bytes of the level script.</param>
    /// <param name="gameFolder">The game folder the includes are opened from.</param>
    /// <param name="version">The version of the script language the level script is written in.</param>
    /// <returns>The summary of the level script.</returns>
    public static LevelScriptSummary Parse(ReadOnlyMemory<byte> data, string gameFolder, ScriptVersion version)
    {
        var files = new MemoryWriteOverlay(new GameFolder(gameFolder));
        files.Set(RootFileName, data);
        var script = new Script(version, files);
        script.Load(RootFileName);

        return new CompiledLevel(script).ReadSummary();
    }

    private sealed class CompiledLevel
    {
        private readonly Script _script;
        private readonly ReadOnlyMemory<ScriptInstruction> _code;
        private readonly ScriptCallee _flagman;
        private readonly ScriptCallee _sizeTo;
        private readonly ScriptCallee _lightOff;
        private readonly ScriptCallee _win;
        private readonly ScriptCallee _campaignTact;
        private readonly int _startX;
        private readonly int _doorsOpen;

        public CompiledLevel(Script script)
        {
            _script = script;
            _code = script.MainIndex < 0 ? default : DecodeInstructions(script.Objects[script.MainIndex].Address, script.GetFunctionEnd(script.MainIndex));
            _flagman = ScriptCallee.FindCallee(_script, "Flagman"u8);
            _sizeTo = ScriptCallee.FindCallee(_script, "SizeTo"u8);
            _lightOff = ScriptCallee.FindCallee(_script, "LightOff"u8);
            _win = ScriptCallee.FindCallee(_script, "Win"u8);
            _campaignTact = ScriptCallee.FindCallee(_script, "CompaignGameTact"u8);
            _startX = GetVariable("StartPlayerX"u8);
            _doorsOpen = GetVariable("DoorsIsOpen"u8);
        }

        public LevelScriptSummary ReadSummary()
        {
            var checkpoints = new List<TriggerArea>();
            TriggerArea? blackout = null;
            TriggerArea? exit = null;
            var code = _code.Span;
            for (int i = 0; i < code.Length; i++)
            {
                if (!IsDistanceCheck(code, i, out var area, out var body))
                    continue;

                if (FindFirstArgument(body, _lightOff) is not null)
                {
                    blackout = area;
                }

                if (IsVariableUsed(body, _startX))
                {
                    checkpoints.Add(area);
                }

                if (ContainsCall(body, _win))
                {
                    exit = area;
                }
            }

            return new LevelScriptSummary
            {
                ShouldClearMonsters = ContainsCall(code, _campaignTact),
                DoorsLocked = HasLockedDoorsAtStart(code),
                Blackout = blackout,
                Checkpoints = checkpoints,
                Exit = exit
            };
        }

        private static bool IsNumber(ReadOnlySpan<ScriptInstruction> code, int index) =>
            index >= 0 && index < code.Length && code[index].Opcode == ScriptOpcode.PushNumber;

        private static bool IsNumber(ReadOnlySpan<ScriptInstruction> code, int index, int value) => IsNumber(code, index) && code[index].Operand == value;

        private static bool HasOpcode(ReadOnlySpan<ScriptInstruction> code, int index, ScriptOpcode opcode) =>
            index >= 0 && index < code.Length && code[index].Opcode == opcode;

        private static ReadOnlySpan<ScriptInstruction> GetBody(ReadOnlySpan<ScriptInstruction> code, int jump)
        {
            int target = code[jump].Target;
            int end = jump + 1;
            while (end < code.Length && code[end].Offset < target)
            {
                end++;
            }

            return code[(jump + 1)..end];
        }

        private static int? FindFirstArgument(ReadOnlySpan<ScriptInstruction> body, ScriptCallee callee)
        {
            for (int i = 0; i < body.Length; i++)
            {
                if (IsNumber(body, i) && callee.IsExternCallAt(body, i + 1))
                    return body[i].Operand;

                if (callee.CallOperand < 0 || body[i].Opcode != ScriptOpcode.Call || body[i].Operand != callee.CallOperand)
                    continue;

                for (int argument = i - 1; argument > 0; argument--)
                {
                    if (body[argument].Opcode == ScriptOpcode.Assign && body[argument].Operand == callee.FirstVariable)
                        return IsNumber(body, argument - 1) ? body[argument - 1].Operand : null;
                }
            }

            return null;
        }

        private static bool IsVariableUsed(ReadOnlySpan<ScriptInstruction> body, int variable)
        {
            foreach (var instruction in body)
            {
                if (instruction.Opcode is >= ScriptOpcode.PostIncrement and <= ScriptOpcode.CompoundAssign && instruction.Operand == variable)
                    return true;
            }

            return false;
        }

        private static bool ContainsCall(ReadOnlySpan<ScriptInstruction> code, ScriptCallee callee)
        {
            foreach (var instruction in code)
            {
                if (callee.CallOperand >= 0 && instruction.Opcode == ScriptOpcode.Call && instruction.Operand == callee.CallOperand)
                    return true;
            }

            return false;
        }

        private static bool IsNumberAssigned(ReadOnlySpan<ScriptInstruction> body, int variable, int value)
        {
            for (int i = 1; i < body.Length; i++)
            {
                if (variable >= 0 && body[i].Opcode == ScriptOpcode.Assign && body[i].Operand == variable && IsNumber(body, i - 1, value))
                    return true;
            }

            return false;
        }

        private ReadOnlyMemory<ScriptInstruction> DecodeInstructions(int start, int end)
        {
            var code = _script.Code;
            var instructions = new List<ScriptInstruction>();
            for (int offset = start; offset < end;)
            {
                var instruction = ScriptInstruction.Read(code, offset, _script.Version);
                instructions.Add(instruction);
                offset = instruction.End;
            }

            return instructions.ToArray();
        }

        private int GetVariable(ReadOnlySpan<byte> name)
        {
            int found = _script.Objects.Location(name);

            return found >= 0 && _script.Objects[found].Kind == ScriptObjectKind.Variable ? _script.Objects[found].Address : -1;
        }

        private bool IsDistanceCheck(ReadOnlySpan<ScriptInstruction> code, int index, out TriggerArea area, out ReadOnlySpan<ScriptInstruction> body)
        {
            body = default;
            if (!IsPlayerWithin(code, index, out area, out int end) || !HasOpcode(code, end, ScriptOpcode.JumpIfFalseOnce))
                return false;

            body = GetBody(code, end);

            return true;
        }

        private bool IsPlayer(ReadOnlySpan<ScriptInstruction> code, int index) => IsNumber(code, index, 0) && _flagman.IsExternAt(code, index + 1);

        private bool IsPlayerWithin(ReadOnlySpan<ScriptInstruction> code, int index, out TriggerArea area, out int end)
        {
            area = default;
            end = -1;
            if (!IsPlayer(code, index) || !IsNumber(code, index + 2) || !IsNumber(code, index + 3))
                return false;

            int call = _sizeTo.SkipDefaults(code, index + 4);
            if (!_sizeTo.IsExternAt(code, call) || !IsNumber(code, call + 1) || code[call + 1].Operand < 0 || !HasOpcode(code, call + 2, ScriptOpcode.Less))
                return false;

            area = new TriggerArea(new Point(code[index + 2].Operand, code[index + 3].Operand), code[call + 1].Operand);
            end = call + 3;

            return true;
        }

        private bool HasLockedDoorsAtStart(ReadOnlySpan<ScriptInstruction> code)
        {
            for (int i = 0; i + 1 < code.Length; i++)
            {
                if (IsNumber(code, i, 1) && HasOpcode(code, i + 1, ScriptOpcode.JumpIfFalseOnce))
                    return IsNumberAssigned(GetBody(code, i + 1), _doorsOpen, 0);
            }

            return false;
        }
    }
}
