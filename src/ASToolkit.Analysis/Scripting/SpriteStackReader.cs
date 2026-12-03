using System.Drawing;
using System.Numerics;
using ASToolkit.Core;
using ASToolkit.Formats;

namespace ASToolkit.Analysis.Scripting;

internal sealed class SpriteStackReader
{
    private const int SelfTarget = -1;
    private const int MusicVariable = 1;
    private const int ExperienceVariable = 2;
    private const int MoneyVariable = 3;
    private const int ItemVariable = 4;
    private const int KillObjectsVariable = 5;
    private const int ShopVariable = 6;
    private const int WinVariable = 8;
    private const int InstantWinVariable = 9;

    private readonly MergedMapSprite _sprite;
    private readonly ObjectTable _objects;
    private readonly List<ScriptMarker> _markers;
    private readonly List<StackEffect> _effects = [];
    private TriggerArea? _area;

    public SpriteStackReader(MergedMapSprite sprite, ObjectTable objects, List<ScriptMarker> markers)
    {
        _sprite = sprite;
        _objects = objects;
        _markers = markers;
    }

    public void ReadStack(ReadOnlySpan<StackAction> stack)
    {
        for (int i = stack.Length - 1; i >= 0; i--)
        {
            if (!ReadAction(stack[i]))
                break;
        }

        AddMarkerForEffects();
    }

    private bool ReadAction(StackAction action)
    {
        switch ((ActionCode)action.Act)
        {
            case ActionCode.FlagmanTrigger:
                AddMarkerForEffects();
                _area = new TriggerArea(new Point(action.Var1, action.Var2), action.Var3);
                return true;
            case ActionCode.StopStack:
            case ActionCode.GotoStack:
                return false;
            case ActionCode.BuildUnit:
                AddEffect(ScriptMarkerKind.Spawn, $"build {GetObjectName(action.Var1)}");
                return true;
            case ActionCode.ScriptVar:
                AddVariableEffect(action.Var1, action.Var2, action.Var3);
                return true;
            case ActionCode.ScriptEvent:
                AddEffect(ScriptMarkerKind.Other, $"call ScriptEvent{action.Var1}");
                return true;
            case ActionCode.DestroyUnit:
                AddEffect(ScriptMarkerKind.Other, action.Var1 == SelfTarget ? "remove itself" : $"destroy {GetObjectName(action.Var1)} near ({action.Var2}, {action.Var3})");
                return true;
            case ActionCode.ChangeVid:
                AddEffect(ScriptMarkerKind.Other, $"turn into {GetObjectName(action.Var1)}");
                return true;
            case ActionCode.SetInvisible:
                AddEffect(ScriptMarkerKind.Other, action.Var1 != 0 ? "hide the sprite" : "show the sprite");
                return true;
            case ActionCode.SetArmy:
                AddEffect(ScriptMarkerKind.Other, $"join army {action.Var1}");
                return true;
            default:
                if (action.Act is >= 0 and <= (int)SpriteAnimation.Death2)
                {
                    AddAnimationEffect(action);
                }

                return true;
        }
    }

    private void AddVariableEffect(int variable, int value, int adds)
    {
        switch (variable)
        {
            case MusicVariable:
                AddEffect(ScriptMarkerKind.Other, $"play music {value}");
                break;
            case ExperienceVariable:
                AddEffect(ScriptMarkerKind.Other, $"give {value} experience");
                break;
            case MoneyVariable:
                AddEffect(ScriptMarkerKind.Other, $"give {value} money");
                break;
            case ItemVariable:
                AddEffect(ScriptMarkerKind.Other, $"give item {value}");
                break;
            case KillObjectsVariable:
                AddEffect(ScriptMarkerKind.Other, $"remove the objects named h{value}");
                break;
            case ShopVariable:
                AddEffect(ScriptMarkerKind.Other, "open the shop");
                break;
            case WinVariable:
            case InstantWinVariable:
                AddEffect(ScriptMarkerKind.Exit, "win the level");
                break;
            default:
                AddEffect(ScriptMarkerKind.Other, adds == 1 ? $"add {value} to Action{variable}" : $"set Action{variable} to {value}");
                break;
        }
    }

    private void AddAnimationEffect(StackAction action)
    {
        var animation = (SpriteAnimation)action.Act;
        bool other = action.Var1 > 0 && _objects.TryFind((KnownObject)action.Var1, out _);
        bool nearby = action is { Var2: 0, Var3: 0 };
        string subject = !other ? "" : nearby ? $" {GetObjectName(action.Var1)} nearby" : $" {GetObjectName(action.Var1)} near ({action.Var2}, {action.Var3})";
        var target = other ? (KnownObject)action.Var1 : _sprite.Id;
        if (target == KnownObject.RespawnPost && animation is SpriteAnimation.Death or SpriteAnimation.Death2)
        {
            AddEffect(ScriptMarkerKind.Checkpoint, "set the respawn point");
        }
        else
        {
            AddEffect(ScriptMarkerKind.Other, $"play {animation}" + (other ? $" on{subject}" : ""));
        }
    }

    private string GetObjectName(int id)
    {
        if (!_objects.TryFind((KnownObject)id, out _))
            return $"object {id}";

        string name = _objects.GetName((KnownObject)id);
        int colon = name.LastIndexOf(':');
        return $"{name[(colon + 1)..].Trim()} ({id})";
    }

    private void AddEffect(ScriptMarkerKind kind, string text) => _effects.Add(new StackEffect(kind, text));

    private void AddMarkerForEffects()
    {
        if (_effects.Count == 0)
        {
            return;
        }

        var kind = ScriptMarkerKind.Other;
        foreach (var effect in _effects)
        {
            if (effect.Kind > kind)
            {
                kind = effect.Kind;
            }
        }

        string label = GetObjectName((int)_sprite.Id);
        if (_area is not null)
        {
            label += $", when the player comes within {_area.Value.Radius} px";
        }

        label += $": {string.Join("; ", _effects.GroupBy(effect => effect.Text).Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key))}";
        var place = _area is null ? _sprite.Position : new Vector3(_area.Value.Center.ToVector2(), 0);
        _markers.Add(new ScriptMarker(kind, place, _area?.Radius ?? 0, _sprite.Position, label));
        _effects.Clear();
    }
}
