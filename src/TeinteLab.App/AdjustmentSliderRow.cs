using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Globalization.NumberFormatting;

namespace TeinteLab.App;

/// <summary>
/// One adjustment row: a header, an exact numeric entry on the same line, a
/// reset-to-default icon button and a slider underneath. Built in code rather
/// than XAML because the single-file WinUI build mishandles XAML-instantiated
/// controls that set numeric properties. The row works in display units
/// (percent, kelvin, gamma…); the window converts to the model units.
/// </summary>
public sealed class AdjustmentSliderRow : Grid
{
    private readonly TextBlock _label;
    private readonly Slider _slider;
    private readonly NumberBox _entry;
    private readonly Button _resetButton;
    private readonly double _entryIncrement;
    private readonly double _defaultValue;
    private readonly int _decimals;
    private bool _syncing;
    private double _value;

    /// <summary>Raised when the user moves the slider or commits an entry.</summary>
    public event EventHandler? ValueChanged;

    public AdjustmentSliderRow(
        string header,
        double minimum,
        double maximum,
        double step,
        double pageStep,
        int decimals,
        double entryIncrement,
        double initialValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(header);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minimum, maximum);

        _entryIncrement = entryIncrement > 0.0 ? entryIncrement : step;
        _decimals = decimals;
        _value = Math.Clamp(initialValue, minimum, maximum);
        _defaultValue = _value;

        Margin = new Thickness(0, 2, 0, 0);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _label = new TextBlock
        {
            Text = header,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // System Body typography from the Fluent theme resources.
        try
        {
            if (Application.Current.Resources.TryGetValue(
                    "BodyTextBlockStyle", out var style) && style is Style bodyStyle)
            {
                _label.Style = bodyStyle;
            }
        }
        catch
        {
            // Fall back to the default TextBlock appearance.
        }
        SetRow(_label, 0);
        SetColumn(_label, 0);
        Children.Add(_label);

        _entry = new NumberBox
        {
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = _entryIncrement,
            LargeChange = _entryIncrement * 10.0,
            Value = _value,
            Width = 108,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden,
            NumberFormatter = CreateFormatter(decimals, _entryIncrement),
        };
        AutomationProperties.SetName(_entry, header);
        SetRow(_entry, 0);
        SetColumn(_entry, 1);
        Children.Add(_entry);

        // Per-row undo: brings this adjustment back to its neutral value, which
        // is not always zero (100 % saturation, 2.2 gamma, 6500 K, 1.00 gain…).
        _resetButton = new Button
        {
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Content = new FontIcon { Glyph = "\uE7A7", FontSize = 12 },
            IsEnabled = false,
        };
        ToolTipService.SetToolTip(_resetButton, Loc.ResetTooltip(_defaultValue, _decimals));
        AutomationProperties.SetName(_resetButton, Loc.Get("RowReset", header));
        _resetButton.Click += ResetButton_Click;
        SetRow(_resetButton, 0);
        SetColumn(_resetButton, 2);
        Children.Add(_resetButton);

        _slider = new Slider
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = _value,
            StepFrequency = step,
            SmallChange = step,
            LargeChange = pageStep,
            Margin = new Thickness(0, 0, 0, 2),
        };
        AutomationProperties.SetName(_slider, header);
        SetRow(_slider, 1);
        SetColumn(_slider, 0);
        SetColumnSpan(_slider, 3);
        Children.Add(_slider);

        _slider.ValueChanged += Slider_ValueChanged;
        _entry.ValueChanged += Entry_ValueChanged;
    }

    /// <summary>
    /// The row's header text. Setting it re-localizes the label and the
    /// automation names when the interface language changes.
    /// </summary>
    public string Header
    {
        get => _label.Text;
        set
        {
            _label.Text = value;
            AutomationProperties.SetName(_entry, value);
            AutomationProperties.SetName(_slider, value);
            AutomationProperties.SetName(_resetButton, Loc.Get("RowReset", value));
            ToolTipService.SetToolTip(_resetButton, Loc.ResetTooltip(_defaultValue, _decimals));
        }
    }

    /// <summary>Current value in display units.</summary>
    public double Value => _value;

    /// <summary>
    /// Sets the row from the model without raising <see cref="ValueChanged"/>.
    /// The value is rounded to the entry precision so the text box and the
    /// slider never disagree.
    /// </summary>
    public void SetValue(double value)
    {
        var rounded = RoundToIncrement(value);

        _syncing = true;
        try
        {
            _value = Math.Clamp(rounded, _slider.Minimum, _slider.Maximum);
            _entry.Value = _value;
            _slider.Value = _value;
        }
        finally
        {
            _syncing = false;
        }

        UpdateResetState();
    }

    private void Slider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_syncing)
        {
            return;
        }

        // The slider is authoritative for pointer/keyboard input. Snap to the
        // entry precision so the readout never disagrees with the numeric box,
        // then keep the box in step without re-entering this handler.
        var rounded = Math.Clamp(RoundToIncrement(e.NewValue), _slider.Minimum, _slider.Maximum);
        if (Math.Abs(rounded - _value) < 1e-9)
        {
            return;
        }

        _value = rounded;

        _syncing = true;
        try
        {
            _entry.Value = _value;
        }
        finally
        {
            _syncing = false;
        }

        UpdateResetState();
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Entry_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        // The box raises NaN when the user clears it and commits nothing useful.
        if (_syncing || double.IsNaN(args.NewValue))
        {
            return;
        }

        var rounded = RoundToIncrement(args.NewValue);
        if (Math.Abs(rounded - _value) < 1e-9)
        {
            return;
        }

        // The text box is authoritative for exact entry: values finer than the
        // slider step are kept, so typing 37,3 % while the step is 0,5 % works.
        _value = Math.Clamp(rounded, _slider.Minimum, _slider.Maximum);

        _syncing = true;
        try
        {
            _slider.Value = _value;
        }
        finally
        {
            _syncing = false;
        }

        UpdateResetState();
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (Math.Abs(_value - _defaultValue) < 1e-9)
        {
            return;
        }

        _value = _defaultValue;

        _syncing = true;
        try
        {
            _entry.Value = _value;
            _slider.Value = _value;
        }
        finally
        {
            _syncing = false;
        }

        UpdateResetState();

        // Goes through the window's handler so the model and the live preview
        // follow the reset.
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateResetState()
    {
        _resetButton.IsEnabled = Math.Abs(_value - _defaultValue) > 1e-9;
    }

    private double RoundToIncrement(double value) =>
        Math.Round(value / _entryIncrement, MidpointRounding.AwayFromZero) * _entryIncrement;

    private static DecimalFormatter CreateFormatter(int decimals, double increment)
    {
        var formatter = new DecimalFormatter
        {
            IntegerDigits = 1,
            FractionDigits = decimals,
            IsGrouped = false,
            NumberRounder = new IncrementNumberRounder
            {
                Increment = increment,
                RoundingAlgorithm = RoundingAlgorithm.RoundHalfUp,
            },
        };

        return formatter;
    }
}
