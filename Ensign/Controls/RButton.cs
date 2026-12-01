using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Ensign.Controls;

/// <summary>
/// G-Helper inspired dark button with optional icon glyph, subtle rest border, and glowing activated state.
/// </summary>
public class RButton : Button
{
    static RButton()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(RButton),
            new FrameworkPropertyMetadata(typeof(RButton)));
    }

    public static readonly DependencyProperty ActivatedProperty =
        DependencyProperty.Register(
            nameof(Activated),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool Activated
    {
        get => (bool)GetValue(ActivatedProperty);
        set => SetValue(ActivatedProperty, value);
    }

    public static readonly DependencyProperty AccentColorProperty =
        DependencyProperty.Register(
            nameof(AccentColor),
            typeof(Color),
            typeof(RButton),
            new PropertyMetadata(Color.FromRgb(0, 168, 255)));

    public Color AccentColor
    {
        get => (Color)GetValue(AccentColorProperty);
        set => SetValue(AccentColorProperty, value);
    }

    public static readonly DependencyProperty BorderRadiusProperty =
        DependencyProperty.Register(
            nameof(BorderRadius),
            typeof(CornerRadius),
            typeof(RButton),
            new PropertyMetadata(new CornerRadius(6)));

    public CornerRadius BorderRadius
    {
        get => (CornerRadius)GetValue(BorderRadiusProperty);
        set => SetValue(BorderRadiusProperty, value);
    }

    public static readonly DependencyProperty BorderlessProperty =
        DependencyProperty.Register(
            nameof(Borderless),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool Borderless
    {
        get => (bool)GetValue(BorderlessProperty);
        set => SetValue(BorderlessProperty, value);
    }

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(
            nameof(IconGlyph),
            typeof(string),
            typeof(RButton),
            new PropertyMetadata(string.Empty));

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public static readonly DependencyProperty CompactLayoutProperty =
        DependencyProperty.Register(
            nameof(CompactLayout),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool CompactLayout
    {
        get => (bool)GetValue(CompactLayoutProperty);
        set => SetValue(CompactLayoutProperty, value);
    }
}
