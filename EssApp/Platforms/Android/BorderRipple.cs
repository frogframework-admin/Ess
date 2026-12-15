using System.Runtime.CompilerServices;
using Android.Content.Res;
using Android.Graphics.Drawables;
using Android.Views;
using EssApp.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using AColor = Android.Graphics.Color;
using AView = Android.Views.View;

namespace EssApp;

/// <summary>
/// Memasang RippleDrawable (efek sentuh Material) sebagai foreground Border yang bisa diketuk.
/// Gesture tap MAUI memakan event sentuh sebelum View Android menyetel status "pressed",
/// jadi status pressed dan titik pusat ripple disetel sendiri dari event Touch.
/// </summary>
public static class BorderRipple
{
    private static readonly ConditionalWeakTable<AView, object> Hooked = new();

    public static void Register()
    {
        BorderHandler.Mapper.AppendToMapping("EssRipple", (handler, view) =>
        {
            if (view is not Border border || handler.PlatformView is not AView platformView)
                return;

            var wanted = Ripple.GetIsEnabled(border)
                         && border.GestureRecognizers.OfType<TapGestureRecognizer>().Any();
            if (!wanted)
                return;

            var context = platformView.Context;
            if (context is null)
                return;

            float radius = 0;
            if (border.StrokeShape is RoundRectangle rr)
                radius = (float)context.ToPixels(rr.CornerRadius.TopLeft);

            var isDark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
            var rippleColor = isDark ? AColor.Argb(48, 255, 255, 255) : AColor.Argb(31, 0, 0, 0);

            // Mask membatasi ripple di dalam sudut membulat Border.
            var mask = new GradientDrawable();
            mask.SetColor(AColor.White);
            mask.SetCornerRadius(radius);
            platformView.Foreground = new RippleDrawable(ColorStateList.ValueOf(rippleColor), null, mask);

            if (Hooked.TryGetValue(platformView, out _))
                return;
            Hooked.Add(platformView, new object());

            platformView.Touch += (_, e) =>
            {
                if (e.Event is not { } ev)
                    return;
                switch (ev.ActionMasked)
                {
                    case MotionEventActions.Down:
                        platformView.DrawableHotspotChanged(ev.GetX(), ev.GetY());
                        platformView.Pressed = true;
                        // Pengaman: lepaskan status pressed bila event Up tidak pernah tiba.
                        platformView.PostDelayed(() => platformView.Pressed = false, 1500);
                        break;
                    case MotionEventActions.Move:
                        platformView.DrawableHotspotChanged(ev.GetX(), ev.GetY());
                        break;
                    case MotionEventActions.Up:
                    case MotionEventActions.Cancel:
                        platformView.Pressed = false;
                        break;
                }
            };
        });
    }
}
