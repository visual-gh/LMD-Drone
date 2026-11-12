using UnityEngine;

namespace LMDDrone.Flight;

/// <summary>
/// A mode's camera tilt, which is its setting: the D-pad changes the setting itself (a tap is one step, a hold repeats it after a moment, on the Mods page's 5° steps), saved when let go, so
/// the Mods page shows it and the next flight starts there, and a change made on the Mods page shows at once. Select / Delete flips between the default and
/// the player's own value, LMD Alt Camera's way. The shown angle eases there on Alt Camera's zoom curve. Degrees, up positive.
/// </summary>
internal sealed class CameraTilt
{
    private const float StepSize = 5f;
    private const float HoldDelay = 0.25f;

    /// <summary>Seconds between a hold's steps: with the delay, a 90° range in about a second and a quarter.</summary>
    private const float RepeatEvery = 1f / 18f;

    /// <summary>Alt Camera's ViewMath.EaseZoom, its rate and where it lands.</summary>
    private const float Ease = 6f;
    private const float Landed = 0.001f;

    private readonly string _label;
    private readonly Func<float> _get;
    private readonly Action<float> _set;
    private readonly Action _save;
    private float _held;
    private int _stepped;
    private float? _mine;
    private bool _unsaved;

    public CameraTilt(string label, float lowest, float highest, float @default, Func<float> get, Action<float> set, Action save)
    {
        _label = label;
        Lowest = lowest;
        Highest = highest;
        Default = @default;
        _get = get;
        _set = set;
        _save = save;
    }

    public float Lowest { get; }

    public float Highest { get; }

    public float Default { get; }

    /// <summary>The setting, within the range.</summary>
    public float Target => Mathf.Clamp(_get(), Lowest, Highest);

    public float Shown { get; private set; }

    public void Begin()
    {
        Shown = Target;
        _held = 0f;
    }

    /// <summary>The default, and again the player's own value back; a change in between makes the new value theirs.</summary>
    public void Toggle()
    {
        if (!Mathf.Approximately(Target, Default))
        {
            _mine = Target;
            _set(Default);
        }
        else if (_mine is float mine)
        {
            _set(mine);
            _mine = null;
        }

        _save();
        Report();
    }

    /// <summary>As LMD Mod Menu's Show Values puts it, when on: the value only.</summary>
    public string Text => Mathf.Approximately(Target, Default) ? $"{_label}: default" : FormattableString.Invariant($"{_label} {Target:0}°");

    private void Report() => Game.OtherMods.ShowValue(Text);

    /// <summary>The next 5° value that way: a value between steps (an older hold's) lands on the grid.</summary>
    public static float NextStep(float value, float direction) => direction > 0f
        ? (Mathf.Floor(value / StepSize + 0.001f) + 1f) * StepSize
        : (Mathf.Ceil(value / StepSize - 0.001f) - 1f) * StepSize;

    public void Step(float stick, float dt)
    {
        var before = Mathf.Round(Target);
        if (stick == 0f)
        {
            _held = 0f;
            _stepped = 0;
            if (_unsaved)
            {
                _unsaved = false;
                _save();
            }
        }
        else
        {
            var value = Target;
            var due = 1 + Mathf.FloorToInt(Mathf.Max(0f, _held - HoldDelay) / RepeatEvery);
            for (; _stepped < due; _stepped++)
            {
                value = Mathf.Clamp(NextStep(value, stick), Lowest, Highest);
            }

            _held += dt;
            if (value != Target)
            {
                _set(value);
                _mine = null;
                _unsaved = true;
            }
        }

        if (Mathf.Round(Target) != before)
        {
            Report();
        }

        var next = Mathf.Lerp(Shown, Target, 1f - Mathf.Exp(-dt * Ease));
        Shown = Mathf.Abs(next - Target) < Landed ? Target : next;
    }
}
