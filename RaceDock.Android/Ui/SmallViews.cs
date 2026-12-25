// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Content;
using Android.Graphics;
using Android.Views;
using RaceDock.Core.Presentation;

namespace RaceDock.Mobile.Ui;

/// <summary>Mini-sectors as a row of coloured segments, or a single level such as the energy tank.</summary>
internal sealed class SegmentStrip(Context context) : View(context)
{
    private readonly Paint _paint = new(PaintFlags.AntiAlias);
    private IReadOnlyList<RaceDockMiniSector> _segments = [];
    private double? _level;
    private Color _levelColor;

    public void SetSegments(IReadOnlyList<RaceDockMiniSector>? segments)
    {
        _segments = segments ?? [];
        Invalidate();
    }

    public void SetLevel(double? percent, string? color)
    {
        _level = percent;
        _levelColor = Look.Parse(color);
        Invalidate();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        var radius = Height / 2f;
        if (_level is { } level)
        {
            _paint.Color = Context!.ThemeColor(Resource.Attribute.colorSurfaceContainerHighest);
            canvas.DrawRoundRect(0, 0, Width, Height, radius, radius, _paint);
            _paint.Color = _levelColor;
            canvas.DrawRoundRect(0, 0, (float)(Width * Math.Clamp(level, 0, 100) / 100), Height, radius, radius, _paint);
            return;
        }
        if (_segments.Count == 0) return;
        var step = Width / (float)_segments.Count;
        for (var index = 0; index < _segments.Count; index++)
        {
            _paint.Color = Look.Parse(_segments[index].Color);
            canvas.DrawRoundRect(index * step, 0, (index + 1) * step - 1, Height, radius, radius, _paint);
        }
    }
}

/// <summary>Places children left to right and wraps, so details use the width a phone happens to have.</summary>
internal sealed class FlowLayout(Context context, int horizontalGap, int verticalGap) : ViewGroup(context)
{
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var width = MeasureSpec.GetSize(widthMeasureSpec);
        SetMeasuredDimension(width, ResolveSize(Arrange(width, place: false), heightMeasureSpec));
    }

    protected override void OnLayout(bool changed, int left, int top, int right, int bottom) => Arrange(right - left, place: true);

    private int Arrange(int width, bool place)
    {
        int x = PaddingStart, y = PaddingTop, line = 0;
        var end = width - PaddingEnd;
        for (var index = 0; index < ChildCount; index++)
        {
            var child = GetChildAt(index)!;
            if (!place)
                child.Measure(MeasureSpec.MakeMeasureSpec(Math.Max(0, end - PaddingStart), MeasureSpecMode.AtMost),
                    MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
            if (x > PaddingStart && x + child.MeasuredWidth > end)
            {
                x = PaddingStart;
                y += line + verticalGap;
                line = 0;
            }
            if (place)
            {
                var start = LayoutDirection == Android.Views.LayoutDirection.Rtl ? width - x - child.MeasuredWidth : x;
                child.Layout(start, y, start + child.MeasuredWidth, y + child.MeasuredHeight);
            }
            x += child.MeasuredWidth + horizontalGap;
            line = Math.Max(line, child.MeasuredHeight);
        }
        return y + line + PaddingBottom;
    }
}
