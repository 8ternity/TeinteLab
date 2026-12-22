using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TeinteLab.Windows.Displays;
using Windows.Graphics;

namespace TeinteLab.App;

/// <summary>
/// Full-monitor overlay used to identify which physical screen is which. It is
/// placed over the selected monitor, shows the display number and the monitor
/// model, and closes on click or after a few seconds.
/// </summary>
public sealed class IdentifyOverlayWindow : Window
{
    private readonly RectInt32 _bounds;
    private bool _started;

    public IdentifyOverlayWindow(int number, DisplayInfo display, RectInt32 bounds)
    {
        _bounds = bounds;
        Title = "TeinteLab";

        Content = BuildContent(number, display);
        Activated += OnActivated;

        Activate();
    }

    private void OnActivated(object? sender, WindowActivatedEventArgs e)
    {
        if (_started)
        {
            return;
        }

        _started = true;

        if (_bounds.Width > 0 && _bounds.Height > 0)
        {
            // AppWindow coordinates are physical pixels, the same space as
            // GetMonitorInfo rectangles.
            AppWindow.MoveAndResize(_bounds);
        }

        // Auto-dismiss so the overlay never traps the user on a monitor.
        var timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(4);
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        timer.Start();
    }

    private Grid BuildContent(int number, DisplayInfo display)
    {
        var backdrop = new Grid
        {
            Background = new SolidColorBrush(global::Microsoft.UI.Colors.Black) { Opacity = 0.88 },
        };

        backdrop.PointerPressed += (_, _) => Close();

        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 8,
        };

        panel.Children.Add(new TextBlock
        {
            Text = Loc.Get("DisplayNumber", number),
            FontSize = 72,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(global::Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        panel.Children.Add(new TextBlock
        {
            Text = display.FriendlyName,
            FontSize = 28,
            Foreground = new SolidColorBrush(global::Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 900,
        });

        panel.Children.Add(new TextBlock
        {
            Text = $"{display.GdiDeviceName} · {display.Id}",
            FontSize = 16,
            Foreground = new SolidColorBrush(global::Microsoft.UI.Colors.LightGray),
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        panel.Children.Add(new TextBlock
        {
            Text = Loc.Get("ClickToClose"),
            FontSize = 14,
            Foreground = new SolidColorBrush(global::Microsoft.UI.Colors.Gray),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 24, 0, 0),
        });

        backdrop.Children.Add(panel);
        return backdrop;
    }
}
