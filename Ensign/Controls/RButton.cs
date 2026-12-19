using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Ensign.Controls;

/// <summary>
/// G-Helper inspired dark button with optional icon glyph, subtle rest border, glowing activated state,
/// hold-to-confirm fill, and morphable progress-bar mode.
/// </summary>
public class RButton : Button
{
    private Border? _fillBorder;
    private FrameworkElement? _contentHost;
    private TextBlock? _leftGlyph;
    private TextBlock? _topGlyph;
    private FrameworkElement? _downloadArrow;
    private TranslateTransform? _downloadArrowTranslate;
    private TranslateTransform? _downloadTrayTranslate;
    private QuadraticBezierSegment? _downloadTrayCurve;
    private FrameworkElement? _powerBar;
    private TranslateTransform? _powerBarTranslate;
    private TranslateTransform? _powerArcTranslate;
    private QuadraticBezierSegment? _powerArcBottom;
    private System.Windows.Shapes.Path? _crossStroke1;
    private System.Windows.Shapes.Path? _crossStroke2;
    private RotateTransform? _trashLidRotate;
    private TranslateTransform? _trashLidTranslate;
    private ScaleTransform? _trashBinScale;
    private RotateTransform? _trashBinRotate;
    private TranslateTransform? _sunriseSunTranslate;
    private FrameworkElement? _sunriseRays;
    private ScaleTransform? _sunriseRaysScale;
    private bool _holdTriggered;
    private bool _isHolding;
    private bool _playingConfirmedReset;
    private int _holdGeneration;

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

    public static readonly DependencyProperty FillProgressProperty =
        DependencyProperty.Register(
            nameof(FillProgress),
            typeof(double),
            typeof(RButton),
            new PropertyMetadata(0.0, OnFillAppearanceChanged));

    public double FillProgress
    {
        get => (double)GetValue(FillProgressProperty);
        set => SetValue(FillProgressProperty, value);
    }

    public static readonly DependencyProperty FillOpacityProperty =
        DependencyProperty.Register(
            nameof(FillOpacity),
            typeof(double),
            typeof(RButton),
            new PropertyMetadata(0.45, OnFillAppearanceChanged));

    public double FillOpacity
    {
        get => (double)GetValue(FillOpacityProperty);
        set => SetValue(FillOpacityProperty, value);
    }

    public static readonly DependencyProperty HoldToConfirmProperty =
        DependencyProperty.Register(
            nameof(HoldToConfirm),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool HoldToConfirm
    {
        get => (bool)GetValue(HoldToConfirmProperty);
        set => SetValue(HoldToConfirmProperty, value);
    }

    public static readonly DependencyProperty UseAnimatedDownloadIconProperty =
        DependencyProperty.Register(
            nameof(UseAnimatedDownloadIcon),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool UseAnimatedDownloadIcon
    {
        get => (bool)GetValue(UseAnimatedDownloadIconProperty);
        set => SetValue(UseAnimatedDownloadIconProperty, value);
    }

    public static readonly DependencyProperty UseAnimatedPowerIconProperty =
        DependencyProperty.Register(
            nameof(UseAnimatedPowerIcon),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool UseAnimatedPowerIcon
    {
        get => (bool)GetValue(UseAnimatedPowerIconProperty);
        set => SetValue(UseAnimatedPowerIconProperty, value);
    }

    public static readonly DependencyProperty UseAnimatedCrossIconProperty =
        DependencyProperty.Register(
            nameof(UseAnimatedCrossIcon),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool UseAnimatedCrossIcon
    {
        get => (bool)GetValue(UseAnimatedCrossIconProperty);
        set => SetValue(UseAnimatedCrossIconProperty, value);
    }

    public static readonly DependencyProperty UseAnimatedTrashIconProperty =
        DependencyProperty.Register(
            nameof(UseAnimatedTrashIcon),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool UseAnimatedTrashIcon
    {
        get => (bool)GetValue(UseAnimatedTrashIconProperty);
        set => SetValue(UseAnimatedTrashIconProperty, value);
    }

    public static readonly DependencyProperty UseAnimatedSunriseIconProperty =
        DependencyProperty.Register(
            nameof(UseAnimatedSunriseIcon),
            typeof(bool),
            typeof(RButton),
            new PropertyMetadata(false));

    public bool UseAnimatedSunriseIcon
    {
        get => (bool)GetValue(UseAnimatedSunriseIconProperty);
        set => SetValue(UseAnimatedSunriseIconProperty, value);
    }

    public static readonly DependencyProperty HoldDurationMsProperty =
        DependencyProperty.Register(
            nameof(HoldDurationMs),
            typeof(int),
            typeof(RButton),
            new PropertyMetadata(650));

    public int HoldDurationMs
    {
        get => (int)GetValue(HoldDurationMsProperty);
        set => SetValue(HoldDurationMsProperty, value);
    }

    public event RoutedEventHandler? HoldConfirmed;
    public event Action<double>? FillProgressChanged;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _fillBorder = GetTemplateChild("FillBorder") as Border;
        _contentHost = GetTemplateChild("ContentHost") as FrameworkElement;
        _leftGlyph = GetTemplateChild("LeftGlyph") as TextBlock;
        _topGlyph = GetTemplateChild("TopGlyph") as TextBlock;
        _downloadArrow = GetTemplateChild("DownloadArrow") as FrameworkElement;
        _downloadArrowTranslate = GetTemplateChild("DownloadArrowTranslate") as TranslateTransform;
        _downloadTrayTranslate = GetTemplateChild("DownloadTrayTranslate") as TranslateTransform;
        _downloadTrayCurve = GetTemplateChild("DownloadTrayCurve") as QuadraticBezierSegment;
        _powerBar = GetTemplateChild("PowerBar") as FrameworkElement;
        _powerBarTranslate = GetTemplateChild("PowerBarTranslate") as TranslateTransform;
        _powerArcTranslate = GetTemplateChild("PowerArcTranslate") as TranslateTransform;
        _powerArcBottom = GetTemplateChild("PowerArcBottom") as QuadraticBezierSegment;
        _crossStroke1 = GetTemplateChild("CrossStroke1") as System.Windows.Shapes.Path;
        _crossStroke2 = GetTemplateChild("CrossStroke2") as System.Windows.Shapes.Path;
        _trashLidRotate = GetTemplateChild("TrashLidRotate") as RotateTransform;
        _trashLidTranslate = GetTemplateChild("TrashLidTranslate") as TranslateTransform;
        _trashBinScale = GetTemplateChild("TrashBinScale") as ScaleTransform;
        _trashBinRotate = GetTemplateChild("TrashBinRotate") as RotateTransform;
        _sunriseSunTranslate = GetTemplateChild("SunriseSunTranslate") as TranslateTransform;
        _sunriseRays = GetTemplateChild("SunriseRays") as FrameworkElement;
        _sunriseRaysScale = GetTemplateChild("SunriseRaysScale") as ScaleTransform;
        UpdateFillBrush();
    }

    public void RotateIconOnce(int durationMs = 480)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not RotateTransform rotate)
        {
            rotate = new RotateTransform(0);
            glyph.RenderTransform = rotate;
        }

        rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation
        {
            From = 0.0,
            To = 360.0,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        });
    }

    public void AnimateDownloadBounce(int durationMs = 480)
    {
        if (UseAnimatedDownloadIcon &&
            _downloadArrow is not null &&
            _downloadArrowTranslate is not null &&
            _downloadTrayTranslate is not null &&
            _downloadTrayCurve is not null)
        {
            var arrowY = new DoubleAnimationUsingKeyFrames();
            arrowY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            arrowY.KeyFrames.Add(new EasingDoubleKeyFrame(10.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.38)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            arrowY.KeyFrames.Add(new DiscreteDoubleKeyFrame(-10.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.41))));
            arrowY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            _downloadArrowTranslate.BeginAnimation(TranslateTransform.YProperty, arrowY);

            var arrowOpacity = new DoubleAnimationUsingKeyFrames();
            arrowOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            arrowOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.38))));
            arrowOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.41))));
            arrowOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.72))));
            arrowOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
            _downloadArrow.BeginAnimation(OpacityProperty, arrowOpacity);

            var trayCurveAnim = new PointAnimationUsingKeyFrames();
            trayCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(7, 11.8), KeyTime.FromTimeSpan(TimeSpan.Zero)));
            trayCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(7, 15.6), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.30)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            trayCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(7, 11.0), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.62)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
            trayCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(7, 11.8), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.88)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            _downloadTrayCurve.BeginAnimation(QuadraticBezierSegment.Point1Property, trayCurveAnim);

            var trayYAnim = new DoubleAnimationUsingKeyFrames();
            trayYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            trayYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.30)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            trayYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.62)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
            trayYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.88)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            _downloadTrayTranslate.BeginAnimation(TranslateTransform.YProperty, trayYAnim);
            return;
        }

        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not TranslateTransform translate)
        {
            translate = new TranslateTransform(0, 0);
            glyph.RenderTransform = translate;
        }

        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(3.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.30)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(-1.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.56)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.78)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        translate.BeginAnimation(TranslateTransform.YProperty, anim);
    }

    public void AnimateVolumeWave(int durationMs = 440)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        string baseGlyph = IconGlyph;
        var glyphAnim = new StringAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop
        };
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE993", KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE994", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.22))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE995", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.44))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE994", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.68))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame(baseGlyph, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
        BeginAnimation(IconGlyphProperty, glyphAnim);

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not ScaleTransform scale)
        {
            scale = new ScaleTransform(1.0, 1.0);
            glyph.RenderTransform = scale;
        }

        var scaleAnim = new DoubleAnimationUsingKeyFrames();
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.14, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.45)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
    }

    public void AnimateIconPulse(double peakScale = 1.22, int durationMs = 360)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not ScaleTransform scale)
        {
            scale = new ScaleTransform(1.0, 1.0);
            glyph.RenderTransform = scale;
        }

        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(peakScale, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.38)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.94, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.72)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    public void AnimateIconWiggle(double maxAngle = 11.0, int durationMs = 380)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not RotateTransform rotate)
        {
            rotate = new RotateTransform(0);
            glyph.RenderTransform = rotate;
        }

        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(-maxAngle, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.22)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(maxAngle * 0.82, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.48)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(-maxAngle * 0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.74)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        rotate.BeginAnimation(RotateTransform.AngleProperty, anim);
    }

    public void AnimateIconQuarterTurn(int durationMs = 340)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not RotateTransform rotate)
        {
            rotate = new RotateTransform(0);
            glyph.RenderTransform = rotate;
        }

        rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation
        {
            From = 0.0,
            To = 90.0,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }

    public void AnimateWifiWave(int durationMs = 440)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        string baseGlyph = IconGlyph;
        var glyphAnim = new StringAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop
        };
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE872", KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE873", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.25))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE874", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.50))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame(baseGlyph, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
        BeginAnimation(IconGlyphProperty, glyphAnim);

        AnimateIconPulse(1.14, durationMs);
    }

    public void AnimatePowerPassThrough(int durationMs = 480)
    {
        if (!UseAnimatedPowerIcon ||
            _powerBar is null ||
            _powerBarTranslate is null ||
            _powerArcTranslate is null ||
            _powerArcBottom is null)
            return;

        var barY = new DoubleAnimationUsingKeyFrames();
        barY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        barY.KeyFrames.Add(new EasingDoubleKeyFrame(-10.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.38)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        barY.KeyFrames.Add(new DiscreteDoubleKeyFrame(11.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.41))));
        barY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        _powerBarTranslate.BeginAnimation(TranslateTransform.YProperty, barY);

        var barOpacity = new DoubleAnimationUsingKeyFrames();
        barOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        barOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.38))));
        barOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.41))));
        barOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.70))));
        barOpacity.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
        _powerBar.BeginAnimation(OpacityProperty, barOpacity);

        var arcCurveAnim = new PointAnimationUsingKeyFrames();
        arcCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(8, 14.9), KeyTime.FromTimeSpan(TimeSpan.Zero)));
        arcCurveAnim.KeyFrames.Add(new DiscretePointKeyFrame(new Point(8, 14.9), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.42))));
        arcCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(8, 14.2), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.64)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        arcCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(8, 15.05), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.84)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        arcCurveAnim.KeyFrames.Add(new EasingPointKeyFrame(new Point(8, 14.9), KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        _powerArcBottom.BeginAnimation(QuadraticBezierSegment.Point1Property, arcCurveAnim);

        var arcYAnim = new DoubleAnimationUsingKeyFrames();
        arcYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        arcYAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.42))));
        arcYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.64)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        arcYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.84)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        arcYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        _powerArcTranslate.BeginAnimation(TranslateTransform.YProperty, arcYAnim);
    }

    public void AnimateSunrise(int durationMs = 460)
    {
        if (!UseAnimatedSunriseIcon ||
            _sunriseSunTranslate is null ||
            _sunriseRays is null ||
            _sunriseRaysScale is null)
            return;

        var sunY = new DoubleAnimationUsingKeyFrames();
        sunY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        sunY.KeyFrames.Add(new EasingDoubleKeyFrame(4.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.28)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        sunY.KeyFrames.Add(new EasingDoubleKeyFrame(-1.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.72)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        sunY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        Timeline.SetDesiredFrameRate(sunY, 120);
        _sunriseSunTranslate.BeginAnimation(TranslateTransform.YProperty, sunY);

        var raysScale = new DoubleAnimationUsingKeyFrames();
        raysScale.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        raysScale.KeyFrames.Add(new EasingDoubleKeyFrame(0.55, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.28)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        raysScale.KeyFrames.Add(new EasingDoubleKeyFrame(1.18, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.72)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        raysScale.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        Timeline.SetDesiredFrameRate(raysScale, 120);
        _sunriseRaysScale.BeginAnimation(ScaleTransform.ScaleXProperty, raysScale);
        _sunriseRaysScale.BeginAnimation(ScaleTransform.ScaleYProperty, raysScale);

        var raysOpacity = new DoubleAnimationUsingKeyFrames();
        raysOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        raysOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(0.20, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.28))));
        raysOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.75)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(raysOpacity, 120);
        _sunriseRays.BeginAnimation(OpacityProperty, raysOpacity);
    }

    public void AnimateLockToggle(int durationMs = 420)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        string baseGlyph = IconGlyph;
        var glyphAnim = new StringAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop
        };
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE785", KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame(baseGlyph, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.52))));
        BeginAnimation(IconGlyphProperty, glyphAnim);

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        if (glyph.RenderTransform is not TranslateTransform translate)
        {
            translate = new TranslateTransform(0, 0);
            glyph.RenderTransform = translate;
        }

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-2.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.25)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.58)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        translate.BeginAnimation(TranslateTransform.YProperty, yAnim);
    }

    public void AnimateCrossDraw(int durationMs = 360)
    {
        if (!UseAnimatedCrossIcon || _crossStroke1 is null || _crossStroke2 is null)
            return;

        _crossStroke1.StrokeDashOffset = 10.0;
        _crossStroke2.StrokeDashOffset = 10.0;

        int strokeMs = (int)(durationMs * 0.55);
        int secondDelayMs = (int)(durationMs * 0.38);

        _crossStroke1.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation
        {
            From = 10.0,
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(strokeMs),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });

        _crossStroke2.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation
        {
            From = 10.0,
            To = 0.0,
            BeginTime = TimeSpan.FromMilliseconds(secondDelayMs),
            Duration = TimeSpan.FromMilliseconds(strokeMs),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    public void AnimateBatteryFill(int durationMs = 480)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        string baseGlyph = IconGlyph;
        var glyphAnim = new StringAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop
        };
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE850", KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE852", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.20))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE854", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.40))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE856", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.60))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame("\uE858", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.80))));
        glyphAnim.KeyFrames.Add(new DiscreteStringKeyFrame(baseGlyph, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
        BeginAnimation(IconGlyphProperty, glyphAnim);

        AnimateIconPulse(1.16, durationMs);
    }

    public void AnimateElectricSpark(int durationMs = 360)
    {
        var glyph = CompactLayout ? _leftGlyph : _topGlyph;
        if (glyph is null)
            return;

        var opacityAnim = new DoubleAnimationUsingKeyFrames();
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.20, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.16))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.34))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.28, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.52))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.72))));
        glyph.BeginAnimation(OpacityProperty, opacityAnim);

        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        var group = new TransformGroup();
        var scale = new ScaleTransform(1.0, 1.0);
        var rotate = new RotateTransform(0.0);
        group.Children.Add(scale);
        group.Children.Add(rotate);
        glyph.RenderTransform = group;

        var scaleAnim = new DoubleAnimationUsingKeyFrames();
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.32, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.25)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.55)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.16, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.76)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        scaleAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);

        var rotAnim = new DoubleAnimationUsingKeyFrames();
        rotAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        rotAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-12.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.22))));
        rotAnim.KeyFrames.Add(new EasingDoubleKeyFrame(11.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.50))));
        rotAnim.KeyFrames.Add(new EasingDoubleKeyFrame(-5.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.76))));
        rotAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs))));
        rotate.BeginAnimation(RotateTransform.AngleProperty, rotAnim);
    }

    public void SetProgressMode(bool active, double expandedHeight = 32.0, double barHeight = 10.0)
    {
        if (active)
        {
            IsHitTestVisible = false;
            FillOpacity = 0.92;
            BorderRadius = new CornerRadius(barHeight / 2.0);
            BeginAnimation(HeightProperty, new DoubleAnimation
            {
                To = barHeight,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
            _contentHost?.BeginAnimation(OpacityProperty, new DoubleAnimation
            {
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(110)
            });
        }
        else
        {
            BeginAnimation(FillProgressProperty, new DoubleAnimation
            {
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(140)
            });
            BorderRadius = new CornerRadius(6);
            BeginAnimation(HeightProperty, new DoubleAnimation
            {
                To = expandedHeight,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
            _contentHost?.BeginAnimation(OpacityProperty, new DoubleAnimation
            {
                To = 1.0,
                BeginTime = TimeSpan.FromMilliseconds(70),
                Duration = TimeSpan.FromMilliseconds(150)
            });
            IsHitTestVisible = true;
        }
    }

    public void AnimateFillProgress(double targetProgress, int durationMs = 110)
    {
        double clamped = Math.Clamp(targetProgress, 0.0, 1.0);
        BeginAnimation(FillProgressProperty, new DoubleAnimation
        {
            To = clamped,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!HoldToConfirm)
        {
            base.OnPreviewMouseLeftButtonDown(e);
            return;
        }

        if (!IsEnabled)
        {
            e.Handled = true;
            return;
        }

        e.Handled = true;
        _holdTriggered = false;
        _isHolding = true;
        _playingConfirmedReset = false;
        int gen = ++_holdGeneration;
        Focus();
        CaptureMouse();

        if (_fillBorder is not null)
        {
            _fillBorder.BeginAnimation(OpacityProperty, null);
            _fillBorder.Opacity = 1.0;
        }
        BeginAnimation(FillProgressProperty, null);
        FillProgress = 0.0;

        var anim = new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(Math.Max(100, HoldDurationMs))
        };
        anim.Completed += (_, _) =>
        {
            if (gen != _holdGeneration || !_isHolding || _holdTriggered || FillProgress < 0.99)
                return;

            _holdTriggered = true;
            _isHolding = false;
            if (IsMouseCaptured)
                ReleaseMouseCapture();

            if (UseAnimatedTrashIcon &&
                _trashLidRotate is not null &&
                _trashLidTranslate is not null &&
                _trashBinScale is not null &&
                _trashBinRotate is not null)
            {
                PlayConfirmedTrashResetAnimation();
            }
            else
            {
                BeginAnimation(FillProgressProperty, null);
                FillProgress = 0.0;
            }

            HoldConfirmed?.Invoke(this, new RoutedEventArgs(ClickEvent, this));
        };
        BeginAnimation(FillProgressProperty, anim);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!HoldToConfirm)
        {
            base.OnPreviewMouseLeftButtonUp(e);
            return;
        }

        e.Handled = true;
        CancelHoldAndDrain();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (HoldToConfirm)
            CancelHoldAndDrain();
    }

    private void CancelHoldAndDrain()
    {
        if (!_isHolding)
            return;

        _holdGeneration++;
        _isHolding = false;
        if (IsMouseCaptured)
            ReleaseMouseCapture();

        if (_holdTriggered)
            return;

        double current = Math.Clamp(FillProgress, 0.0, 1.0);
        if (current <= 0.001)
        {
            BeginAnimation(FillProgressProperty, null);
            FillProgress = 0.0;
            return;
        }

        double drainMs = Math.Max(120.0, current * 320.0);
        BeginAnimation(FillProgressProperty, new DoubleAnimation
        {
            From = current,
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(drainMs),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    private static void OnFillAppearanceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RButton btn)
            btn.UpdateFillBrush();
    }

    private void UpdateFillBrush()
    {
        double p = Math.Clamp(FillProgress, 0.0, 1.0);
        UpdateTrashIconProgress(p);
        FillProgressChanged?.Invoke(p);

        if (_fillBorder is null)
            return;

        if (p <= 0.001)
        {
            _fillBorder.Background = Brushes.Transparent;
            return;
        }

        byte alpha = (byte)Math.Clamp((int)Math.Round(FillOpacity * 255.0), 0, 255);
        Color accent = AccentColor;
        Color fill = Color.FromArgb(alpha, accent.R, accent.G, accent.B);

        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0)
        };
        brush.GradientStops.Add(new GradientStop(fill, 0.0));
        brush.GradientStops.Add(new GradientStop(fill, p));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, p));
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
        _fillBorder.Background = brush;
    }

    private void UpdateTrashIconProgress(double p)
    {
        if (_playingConfirmedReset ||
            !UseAnimatedTrashIcon ||
            _trashLidRotate is null ||
            _trashLidTranslate is null ||
            _trashBinScale is null ||
            _trashBinRotate is null)
            return;

        if (p <= 0.001)
        {
            _trashLidRotate.Angle = 0.0;
            _trashLidTranslate.X = 0.0;
            _trashLidTranslate.Y = 0.0;
            _trashBinScale.ScaleX = 1.0;
            _trashBinScale.ScaleY = 1.0;
            _trashBinRotate.Angle = 0.0;
            return;
        }

        double openEase = Math.Sin(p * Math.PI * 0.5);
        double pulse = Math.Sin(p * Math.PI);

        _trashLidRotate.Angle = 32.0 * openEase;
        _trashLidTranslate.X = 0.4 * openEase;
        _trashLidTranslate.Y = -1.4 * openEase;

        _trashBinScale.ScaleX = 1.0 + (0.06 * pulse);
        _trashBinScale.ScaleY = 1.0 + (0.06 * pulse);
        _trashBinRotate.Angle = -3.0 * pulse;
    }

    private void PlayConfirmedTrashResetAnimation()
    {
        if (_trashLidRotate is null ||
            _trashLidTranslate is null ||
            _trashBinScale is null ||
            _trashBinRotate is null)
            return;

        _playingConfirmedReset = true;

        if (_fillBorder is not null)
        {
            var fadeFill = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            Timeline.SetDesiredFrameRate(fadeFill, 120);
            _fillBorder.BeginAnimation(OpacityProperty, fadeFill);
        }

        var lidAngle = new DoubleAnimationUsingKeyFrames();
        lidAngle.KeyFrames.Add(new EasingDoubleKeyFrame(32.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        lidAngle.KeyFrames.Add(new EasingDoubleKeyFrame(-5.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        lidAngle.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(lidAngle, 120);
        _trashLidRotate.BeginAnimation(RotateTransform.AngleProperty, lidAngle);

        var lidY = new DoubleAnimationUsingKeyFrames();
        lidY.KeyFrames.Add(new EasingDoubleKeyFrame(-1.4, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        lidY.KeyFrames.Add(new EasingDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        lidY.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(lidY, 120);
        _trashLidTranslate.BeginAnimation(TranslateTransform.YProperty, lidY);

        var lidX = new DoubleAnimation(0.4, 0.0, TimeSpan.FromMilliseconds(110))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        Timeline.SetDesiredFrameRate(lidX, 120);
        _trashLidTranslate.BeginAnimation(TranslateTransform.XProperty, lidX);

        var binScaleX = new DoubleAnimationUsingKeyFrames();
        binScaleX.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        binScaleX.KeyFrames.Add(new EasingDoubleKeyFrame(1.08, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        binScaleX.KeyFrames.Add(new EasingDoubleKeyFrame(0.97, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(175)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        binScaleX.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(binScaleX, 120);
        _trashBinScale.BeginAnimation(ScaleTransform.ScaleXProperty, binScaleX);

        var binScaleY = new DoubleAnimationUsingKeyFrames();
        binScaleY.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        binScaleY.KeyFrames.Add(new EasingDoubleKeyFrame(0.86, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        binScaleY.KeyFrames.Add(new EasingDoubleKeyFrame(1.05, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(175)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        binScaleY.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(binScaleY, 120);

        var binRotate = new DoubleAnimationUsingKeyFrames();
        binRotate.KeyFrames.Add(new EasingDoubleKeyFrame(-3.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        binRotate.KeyFrames.Add(new EasingDoubleKeyFrame(1.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(125)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        binRotate.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        Timeline.SetDesiredFrameRate(binRotate, 120);
        _trashBinRotate.BeginAnimation(RotateTransform.AngleProperty, binRotate);

        binScaleY.Completed += (_, _) =>
        {
            if (!_playingConfirmedReset)
                return;

            _playingConfirmedReset = false;
            _trashLidRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            _trashLidRotate.Angle = 0.0;
            _trashLidTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            _trashLidTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            _trashLidTranslate.X = 0.0;
            _trashLidTranslate.Y = 0.0;
            _trashBinScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _trashBinScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _trashBinScale.ScaleX = 1.0;
            _trashBinScale.ScaleY = 1.0;
            _trashBinRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            _trashBinRotate.Angle = 0.0;

            if (_fillBorder is not null)
            {
                _fillBorder.BeginAnimation(OpacityProperty, null);
                _fillBorder.Opacity = 1.0;
            }

            BeginAnimation(FillProgressProperty, null);
            FillProgress = 0.0;
        };
        _trashBinScale.BeginAnimation(ScaleTransform.ScaleYProperty, binScaleY);
    }
}
