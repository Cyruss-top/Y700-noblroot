using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace Y700FlashTool;

internal static class MotionEffects
{
    private static readonly UISettings UiSettings = new();
    private static readonly ConditionalWeakTable<DependencyObject, object> AttachedElements = new();
    private static readonly object Marker = new();

    private static bool AnimationsEnabled
    {
        get
        {
            try
            {
                return UiSettings.AnimationsEnabled;
            }
            catch
            {
                return true;
            }
        }
    }

    public static void AnimatePageEntrance(Panel? pageContainer)
    {
        if (pageContainer == null || !AnimationsEnabled) return;

        int index = 0;
        foreach (UIElement child in pageContainer.Children)
        {
            if (child.Visibility != Visibility.Visible) continue;
            AnimateSlideFadeIn(child, offsetY: 16f, durationMs: 260, delayMs: Math.Min(index, 6) * 32);
            index++;
        }
    }

    public static void AnimateDialogEntrance(Panel? container)
    {
        if (container == null || !AnimationsEnabled) return;

        int index = 0;
        foreach (UIElement child in container.Children)
        {
            if (child.Visibility != Visibility.Visible) continue;
            AnimateSlideFadeIn(child, offsetY: 12f, durationMs: 220, delayMs: Math.Min(index, 5) * 36);
            index++;
        }
    }

    public static void AnimateSlideFadeIn(UIElement element, float offsetY = 12f, int durationMs = 220, int delayMs = 0)
    {
        if (!AnimationsEnabled) return;

        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(element, true);
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            Compositor compositor = visual.Compositor;

            CubicBezierEasingFunction ease = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.1f, 0.9f),
                new Vector2(0.2f, 1.0f));

            ScalarKeyFrameAnimation slideAnim = compositor.CreateScalarKeyFrameAnimation();
            slideAnim.InsertKeyFrame(0f, offsetY);
            slideAnim.InsertKeyFrame(1f, 0f, ease);
            slideAnim.Duration = TimeSpan.FromMilliseconds(durationMs);
            if (delayMs > 0) slideAnim.DelayTime = TimeSpan.FromMilliseconds(delayMs);

            ScalarKeyFrameAnimation fadeAnim = compositor.CreateScalarKeyFrameAnimation();
            fadeAnim.InsertKeyFrame(0f, 0f);
            fadeAnim.InsertKeyFrame(1f, 1f, ease);
            fadeAnim.Duration = TimeSpan.FromMilliseconds(Math.Max(140, durationMs - 40));
            if (delayMs > 0) fadeAnim.DelayTime = TimeSpan.FromMilliseconds(delayMs);

            visual.StopAnimation("Translation.Y");
            visual.StopAnimation("Opacity");
            visual.StartAnimation("Translation.Y", slideAnim);
            visual.StartAnimation("Opacity", fadeAnim);
        }
        catch
        {
        }
    }

    public static void AttachInteractiveEffects(DependencyObject root)
    {
        AttachCardHoverEffects(root);
        AttachButtonSpringEffects(root);
    }

    public static void AttachCardHoverEffects(DependencyObject root)
    {
        Style? cardStyle = Application.Current?.Resources["SettingsCardStyle"] as Style;
        if (cardStyle == null) return;

        foreach (Border border in FindDescendants<Border>(root))
        {
            if (!ReferenceEquals(border.Style, cardStyle)) continue;
            if (AttachedElements.TryGetValue(border, out _)) continue;
            AttachedElements.Add(border, Marker);

            ElementCompositionPreview.SetIsTranslationEnabled(border, true);
            border.PointerEntered += (_, _) =>
            {
                if (!AnimationsEnabled) return;
                AnimateTranslationY(border, -2.0f, 160);
            };
            border.PointerExited += (_, _) =>
            {
                if (!AnimationsEnabled) return;
                AnimateTranslationY(border, 0f, 180);
            };
        }
    }

    public static void AttachButtonSpringEffects(DependencyObject root)
    {
        foreach (Button btn in FindDescendants<Button>(root))
        {
            if (AttachedElements.TryGetValue(btn, out _)) continue;
            AttachedElements.Add(btn, Marker);

            btn.SizeChanged += (s, _) =>
            {
                if (s is FrameworkElement fe)
                {
                    Visual v = ElementCompositionPreview.GetElementVisual(fe);
                    v.CenterPoint = new Vector3((float)(fe.ActualWidth * 0.5), (float)(fe.ActualHeight * 0.5), 0f);
                }
            };

            btn.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler((s, _) =>
            {
                if (s is Button b && b.IsEnabled && AnimationsEnabled)
                {
                    AnimateScaleSpring(b, 1.018f, 0.72f, 55);
                }
            }), handledEventsToo: true);

            btn.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((s, _) =>
            {
                if (s is Button b && AnimationsEnabled)
                {
                    AnimateScaleSpring(b, 1.0f, 0.72f, 55);
                }
            }), handledEventsToo: true);

            btn.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, _) =>
            {
                if (s is Button b && b.IsEnabled && AnimationsEnabled)
                {
                    AnimateScaleSpring(b, 0.975f, 0.65f, 45);
                }
            }), handledEventsToo: true);

            btn.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((s, _) =>
            {
                if (s is Button b && AnimationsEnabled)
                {
                    AnimateScaleSpring(b, b.IsPointerOver && b.IsEnabled ? 1.018f : 1.0f, 0.65f, 55);
                }
            }), handledEventsToo: true);

            btn.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((s, _) =>
            {
                if (s is Button b && AnimationsEnabled)
                {
                    AnimateScaleSpring(b, 1.0f, 0.72f, 55);
                }
            }), handledEventsToo: true);
        }
    }

    public static void SetPulseAnimation(UIElement element, bool enabled)
    {
        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            visual.StopAnimation("Opacity");
            if (!enabled || !AnimationsEnabled)
            {
                visual.Opacity = 1.0f;
                return;
            }

            Compositor compositor = visual.Compositor;
            ScalarKeyFrameAnimation pulse = compositor.CreateScalarKeyFrameAnimation();
            pulse.InsertKeyFrame(0f, 1.0f);
            pulse.InsertKeyFrame(0.5f, 0.28f);
            pulse.InsertKeyFrame(1f, 1.0f);
            pulse.Duration = TimeSpan.FromMilliseconds(1300);
            pulse.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation("Opacity", pulse);
        }
        catch
        {
        }
    }

    public static void PulsePop(FrameworkElement element, float peakScale = 1.035f)
    {
        if (!AnimationsEnabled) return;

        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            visual.CenterPoint = new Vector3((float)(element.ActualWidth * 0.5), (float)(element.ActualHeight * 0.5), 0f);
            Compositor compositor = visual.Compositor;

            SpringVector3NaturalMotionAnimation spring = compositor.CreateSpringVector3Animation();
            spring.InitialValue = new Vector3(0.95f, 0.95f, 1f);
            spring.FinalValue = new Vector3(1.0f, 1.0f, 1f);
            spring.InitialVelocity = new Vector3(peakScale - 1.0f, peakScale - 1.0f, 0f);
            spring.DampingRatio = 0.62f;
            spring.Period = TimeSpan.FromMilliseconds(55);
            visual.StartAnimation("Scale", spring);
        }
        catch
        {
        }
    }

    public static void AnimateBadgePop(FrameworkElement badge)
    {
        if (!AnimationsEnabled) return;

        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(badge);
            visual.CenterPoint = new Vector3((float)(badge.ActualWidth * 0.5), (float)(badge.ActualHeight * 0.5), 0f);
            Compositor compositor = visual.Compositor;

            SpringVector3NaturalMotionAnimation spring = compositor.CreateSpringVector3Animation();
            spring.InitialValue = new Vector3(0.4f, 0.4f, 1f);
            spring.FinalValue = new Vector3(1.0f, 1.0f, 1f);
            spring.DampingRatio = 0.52f;
            spring.Period = TimeSpan.FromMilliseconds(60);
            visual.StartAnimation("Scale", spring);
        }
        catch
        {
        }
    }

    public static void AnimateRotationDegrees(FrameworkElement element, float fromDeg, float toDeg, int durationMs = 260)
    {
        if (!AnimationsEnabled) return;

        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            visual.CenterPoint = new Vector3((float)(element.ActualWidth * 0.5), (float)(element.ActualHeight * 0.5), 0f);
            Compositor compositor = visual.Compositor;
            CubicBezierEasingFunction ease = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.2f, 0.9f),
                new Vector2(0.3f, 1.0f));

            ScalarKeyFrameAnimation rot = compositor.CreateScalarKeyFrameAnimation();
            rot.InsertKeyFrame(0f, fromDeg);
            rot.InsertKeyFrame(1f, toDeg, ease);
            rot.Duration = TimeSpan.FromMilliseconds(durationMs);
            rot.StopBehavior = AnimationStopBehavior.SetToFinalValue;

            visual.StopAnimation("RotationAngleInDegrees");
            visual.StartAnimation("RotationAngleInDegrees", rot);
        }
        catch
        {
        }
    }

    private static void AnimateTranslationY(UIElement element, float targetY, int durationMs)
    {
        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(element, true);
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            Compositor compositor = visual.Compositor;
            CubicBezierEasingFunction ease = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.15f, 0.85f),
                new Vector2(0.25f, 1.0f));

            ScalarKeyFrameAnimation anim = compositor.CreateScalarKeyFrameAnimation();
            anim.InsertKeyFrame(1f, targetY, ease);
            anim.Duration = TimeSpan.FromMilliseconds(durationMs);
            visual.StartAnimation("Translation.Y", anim);
        }
        catch
        {
        }
    }

    private static void AnimateScaleSpring(FrameworkElement element, float targetScale, float damping, int periodMs)
    {
        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(element);
            if (element.ActualWidth > 0 && element.ActualHeight > 0)
            {
                visual.CenterPoint = new Vector3((float)(element.ActualWidth * 0.5), (float)(element.ActualHeight * 0.5), 0f);
            }
            Compositor compositor = visual.Compositor;

            SpringVector3NaturalMotionAnimation spring = compositor.CreateSpringVector3Animation();
            spring.FinalValue = new Vector3(targetScale, targetScale, 1f);
            spring.DampingRatio = damping;
            spring.Period = TimeSpan.FromMilliseconds(periodMs);
            visual.StartAnimation("Scale", spring);
        }
        catch
        {
        }
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                yield return match;
            }
            foreach (T nested in FindDescendants<T>(child))
            {
                yield return nested;
            }
        }
    }
}
