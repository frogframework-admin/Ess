using Android.Content.Res;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Handlers;
using AColor = Android.Graphics.Color;
using AView = Android.Views.View;

namespace EssApp;

/// <summary>
/// Menghilangkan garis bawah bawaan Android (AppCompatEditText / Picker / DatePicker / TimePicker / SearchView)
/// agar input tampil bersih di dalam InputBorder Material 3.
/// </summary>
public static class BorderlessInputs
{
    public static void Register()
    {
        EntryHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var view = handler.PlatformView;
            ClearUnderline(view);
            view.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
            view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
        });

        EditorHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var view = handler.PlatformView;
            ClearUnderline(view);
            view.Gravity = GravityFlags.Top | GravityFlags.Start;
            view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
        });

        PickerHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var view = handler.PlatformView;
            ClearUnderline(view);
            view.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
            view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
        });

        DatePickerHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var view = handler.PlatformView;
            ClearUnderline(view);
            view.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
            view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
        });

        TimePickerHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var view = handler.PlatformView;
            ClearUnderline(view);
            view.Gravity = GravityFlags.CenterVertical | GravityFlags.Start;
            view.SetPadding(0, view.PaddingTop, 0, view.PaddingBottom);
        });

        SearchBarHandler.Mapper.AppendToMapping("EssBorderless", (handler, _) =>
        {
            var searchView = handler.PlatformView;
            ClearUnderline(searchView);

            var ctx = searchView.Context;
            if (ctx?.Resources is null) return;

            foreach (var idName in new[] { "search_plate", "submit_area", "search_src_text" })
            {
                var id = ctx.Resources.GetIdentifier(idName, "id", ctx.PackageName);
                if (id == 0)
                    id = ctx.Resources.GetIdentifier(idName, "id", "android");
                if (id != 0 && searchView.FindViewById(id) is AView child)
                    ClearUnderline(child);
            }

            if (searchView.FindViewById(ctx.Resources.GetIdentifier("search_src_text", "id", ctx.PackageName)) is EditText edit)
                edit.SetPadding(0, edit.PaddingTop, 0, edit.PaddingBottom);
        });
    }

    private static void ClearUnderline(AView view)
    {
        view.Background = null;
        view.SetBackgroundColor(AColor.Transparent);
        view.BackgroundTintList = ColorStateList.ValueOf(AColor.Transparent);
    }
}
