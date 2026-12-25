// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.Core.Graphics;
using AndroidX.Core.View;
using AndroidX.Core.Widget;
using Google.Android.Material.Color;
using RaceDock.Core;

namespace RaceDock.Mobile.Ui;

/// <summary>Sizes, theme colours, and the artwork shared by every screen.</summary>
internal static class Look
{
    private static readonly LruCache Bitmaps = new(160);

    public static int Dp(this Context context, float value) =>
        (int)Math.Round(value * context.Resources!.DisplayMetrics!.Density);

    /// <summary>A width that holds text, so it grows with the user's font size.</summary>
    public static int TextDp(this Context context, float value) =>
        context.Dp(value * Math.Max(1, context.Resources!.Configuration!.FontScale));

    public static Color ThemeColor(this Context context, int attribute) =>
        new(MaterialColors.GetColor(context, attribute, Color.Gray));

    public static bool IsNight(this Context context) =>
        (context.Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;

    public static Color Parse(string? color) =>
        color is ['#', ..] ? Color.ParseColor(color) : Color.Transparent;

    /// <summary>
    /// Core's timing colours are chosen for a dark taskbar. This moves one towards the theme's text colour only as
    /// far as it needs to go to be readable, so purple stays purple on a light surface.
    /// </summary>
    public static Color Readable(this Context context, string? color, double contrast = 3.5)
    {
        var background = context.ThemeColor(Resource.Attribute.colorSurface);
        var text = context.ThemeColor(Resource.Attribute.colorOnSurface);
        var result = (int)Parse(color);
        for (var step = 0; step < 8 && ColorUtils.CalculateContrast(result | unchecked((int)0xFF000000), background) < contrast; step++)
            result = ColorUtils.BlendARGB(result, text, 0.15f);
        return new Color(result);
    }

    /// <summary>Extends an app bar behind the status bar, so its colour change on scroll covers both.</summary>
    public static void InsetTop(View bar) => ViewCompat.SetOnApplyWindowInsetsListener(bar, new TopInset());

    private sealed class TopInset : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(View? view, WindowInsetsCompat? insets)
        {
            var top = insets!.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout())!.Top;
            view!.SetPadding(view.PaddingLeft, top, view.PaddingRight, view.PaddingBottom);
            return insets;
        }
    }

    public static Drawable Rounded(Color color, float radius)
    {
        var shape = new GradientDrawable();
        shape.SetColor(color);
        shape.SetCornerRadius(radius);
        return shape;
    }

    public static TextView Label(Context context, int appearance, GravityFlags gravity = GravityFlags.Center)
    {
        var label = new TextView(context) { Gravity = gravity };
        TextViewCompat.SetTextAppearance(label, appearance);
        label.SetTextColor(context.ThemeColor(Resource.Attribute.colorOnSurface));
        label.SetMaxLines(1);
        // Digits of one width keep a column of times from shifting as they change.
        label.FontFeatureSettings = "tnum";
        return label;
    }

    /// <summary>Draws a manufacturer mark, tinted like the desktop front ends unless it carries its own colours.</summary>
    public static void SetManufacturer(ImageView view, string? asset, string? darkAsset, string color, bool preserveColors)
    {
        var context = view.Context!;
        var name = darkAsset is not null && context.IsNight() ? darkAsset : asset;
        view.SetImageBitmap(name is null ? null : Load(context, "logos/" + PngName(name)));
        if (preserveColors) view.ClearColorFilter();
        else view.SetColorFilter(new PorterDuffColorFilter(context.Readable(color, 3), PorterDuff.Mode.SrcIn!));
    }

    public static void SetChampionship(ImageView view, string championship)
    {
        var context = view.Context!;
        var asset = Enum.TryParse<Championship>(championship, out var value) ? Mark(value) : null;
        var bitmap = asset is null ? null
            : (context.IsNight() ? Load(context, $"logos/championships/{asset}{DarkSuffix(value)}.png") : null)
              ?? Load(context, $"logos/championships/{asset}.png");
        view.SetImageBitmap(bitmap);
    }

    /// <summary>Artwork keeps its original extension, because some marks exist in two formats.</summary>
    private static string PngName(string asset) =>
        asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? asset : asset + ".png";

    private static string Mark(Championship championship) => championship switch
    {
        Championship.Formula1 => "f1-wide",
        Championship.Formula2 => "f2-wide",
        Championship.Formula3 => "f3-wide",
        Championship.F1Academy => "f1academy-wide",
        Championship.FormulaE => "formulae",
        Championship.MotoGp => "motogp-wide",
        Championship.Moto2 => "moto2",
        Championship.Moto3 => "moto3",
        Championship.WorldRallyChampionship => "wrc-wide",
        Championship.GtWorldChallengeEurope => "gtwc-wide",
        Championship.WorldEnduranceChampionship => "wec-wide",
        Championship.EuropeanLeMansSeries => "elms-wide",
        Championship.MichelinLeMansCup => "mlmc-wide",
        Championship.Imsa => "imsa-wide",
        Championship.Dtm => "dtm-wide-flat",
        Championship.IndyCar => "indycar-wide",
        _ => "nascar-wide"
    };

    /// <summary>The single-colour marks ship a light copy, and NASCAR's wordmark its own dark-theme file.</summary>
    private static string DarkSuffix(Championship championship) => championship switch
    {
        Championship.MotoGp or Championship.Moto2 or Championship.Moto3 or
            Championship.EuropeanLeMansSeries or Championship.MichelinLeMansCup => "-light",
        Championship.NascarCup or Championship.NascarXfinity or Championship.NascarTrucks => "-dark",
        _ => ""
    };

    private static Bitmap? Load(Context context, string path)
    {
        if (Bitmaps.Get(path) is Bitmap cached) return cached;
        try
        {
            using var stream = context.Assets!.Open(path);
            var bitmap = BitmapFactory.DecodeStream(stream);
            if (bitmap is not null) Bitmaps.Put(path, bitmap);
            return bitmap;
        }
        catch (Java.IO.IOException) { return null; }
    }
}
