// SPDX-License-Identifier: GPL-3.0-or-later
using Android.OS;
using Android.Views;
using Android.Widget;
using Google.Android.Material.AppBar;
using Google.Android.Material.Button;
using Google.Android.Material.MaterialSwitch;
using Google.Android.Material.Slider;
using Fragment = AndroidX.Fragment.App.Fragment;

namespace RaceDock.Mobile.Ui;

/// <summary>A titled, scrolling page with the row types the settings pages are made of.</summary>
public abstract class PageFragment : Fragment
{
    protected LinearLayout Page => View!.FindViewById<LinearLayout>(Resource.Id.page)!;
    protected abstract string Title { get; }

    public override View? OnCreateView(LayoutInflater inflater, ViewGroup? container, Bundle? savedInstanceState) =>
        inflater.Inflate(Resource.Layout.fragment_page, container, false);

    public override void OnViewCreated(View view, Bundle? savedInstanceState)
    {
        base.OnViewCreated(view, savedInstanceState);
        var toolbar = view.FindViewById<MaterialToolbar>(Resource.Id.toolbar)!;
        toolbar.Title = Title;
        Look.InsetTop(view.FindViewById(Resource.Id.app_bar)!);
        if (ParentFragmentManager.BackStackEntryCount > 0)
        {
            toolbar.SetNavigationIcon(Resource.Drawable.ic_back);
            toolbar.SetNavigationContentDescription(Resource.String.back);
            toolbar.NavigationClick += (_, _) => RequireActivity().OnBackPressedDispatcher.OnBackPressed();
        }
        Build();
    }

    protected abstract void Build();

    protected void Rebuild()
    {
        if (View is null) return;
        Page.RemoveAllViews();
        Build();
    }

    protected void Open(Fragment page) => ((MainActivity)RequireActivity()).Push(page);

    protected void Heading(string text)
    {
        var context = Context!;
        var label = Look.Label(context, Resource.Style.TextAppearance_Material3_TitleSmall, GravityFlags.Start);
        label.Text = text;
        label.SetTextColor(context.ThemeColor(Resource.Attribute.colorPrimary));
        label.SetPadding(context.Dp(16), context.Dp(20), context.Dp(16), context.Dp(4));
        AndroidX.Core.View.ViewCompat.SetAccessibilityHeading(label, true);
        Page.AddView(label);
    }

    protected View Row(string title, string? description = null, Action? open = null)
    {
        var row = LayoutInflater!.Inflate(Resource.Layout.item_setting, Page, false)!;
        row.FindViewById<TextView>(Resource.Id.title)!.Text = title;
        var text = row.FindViewById<TextView>(Resource.Id.description)!;
        text.Text = description;
        text.Visibility = string.IsNullOrEmpty(description) ? ViewStates.Gone : ViewStates.Visible;
        if (open is not null) row.Click += (_, _) => open();
        Page.AddView(row);
        return row;
    }

    protected static LinearLayout Controls(View row) => row.FindViewById<LinearLayout>(Resource.Id.controls)!;

    /// <summary>A row with a switch. Tapping the row toggles it, unless the row opens a page of its own.</summary>
    protected MaterialSwitch Toggle(string title, string? description, bool value, Action<bool> changed, Action? open = null)
    {
        var row = Row(title, description, open);
        var toggle = new MaterialSwitch(Context!) { Checked = value, ContentDescription = title };
        // Views made in code share no saved state, or every switch on the page would restore the last one's value.
        toggle.SaveEnabled = false;
        toggle.CheckedChange += (_, e) => changed(e.IsChecked);
        if (open is not null)
        {
            // The switch and the row do different things here, so a line separates them.
            var divider = new View(Context!) { Background = new Android.Graphics.Drawables.ColorDrawable(Context!.ThemeColor(Resource.Attribute.colorOutlineVariant)) };
            Controls(row).AddView(divider, new LinearLayout.LayoutParams(Context!.Dp(1), Context!.Dp(32)) { RightMargin = Context!.Dp(16) });
        }
        Controls(row).AddView(toggle);
        if (open is null)
        {
            row.Click += (_, _) => toggle.Toggle();
            row.ImportantForAccessibility = ImportantForAccessibility.No;
        }
        return toggle;
    }

    protected void Slide(string title, Func<int, string> describe, int value, int from, int to, int step, Action<int> changed)
    {
        var context = Context!;
        var row = Row(title, describe(value));
        row.Background = null;
        var text = row.FindViewById<TextView>(Resource.Id.description)!;
        var slider = new Slider(context) { ValueFrom = from, ValueTo = to, StepSize = step, Value = value, ContentDescription = title };
        slider.SaveEnabled = false;
        slider.Change += (_, e) =>
        {
            if (!e.P2) return;
            text.Text = describe((int)e.P1);
            changed((int)e.P1);
        };
        Page.AddView(slider, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = context.Dp(8), RightMargin = context.Dp(8)
        });
    }

    protected MaterialButton IconButton(int icon, string description, Action click)
    {
        var button = new MaterialButton(Context!, null, Resource.Attribute.materialIconButtonStyle) { ContentDescription = description };
        button.SetIconResource(icon);
        button.Click += (_, _) => click();
        return button;
    }
}
