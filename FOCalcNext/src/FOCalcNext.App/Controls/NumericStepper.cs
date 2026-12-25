namespace FOCalcNext.App.Controls;

/// <summary>
/// Clean replacement for legacy NumUpDownExt. Emits explicit StepRequested events
/// instead of relying on mutable valueIsChanged/isIncrement flags.
/// </summary>
public sealed class NumericStepper : NumericUpDown
{
    public event EventHandler<bool>? StepRequested;

    public NumericStepper()
    {
        ReadOnly = true;
        InterceptArrowKeys = false;
        TextAlign = HorizontalAlignment.Center;
        Minimum = 1;
        Maximum = 15;
        Value = 5;
    }

    public override void UpButton()
    {
        StepRequested?.Invoke(this, true);
    }

    public override void DownButton()
    {
        StepRequested?.Invoke(this, false);
    }

    public void SetDisplayValue(int value)
    {
        decimal clamped = Math.Clamp(value, Minimum, Maximum);
        if (Value != clamped)
            Value = clamped;
    }
}
