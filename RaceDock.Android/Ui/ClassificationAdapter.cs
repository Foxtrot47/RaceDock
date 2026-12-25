// SPDX-License-Identifier: GPL-3.0-or-later
using Android.Views;
using AndroidX.RecyclerView.Widget;
using RaceDock.Core.Presentation;

namespace RaceDock.Mobile.Ui;

internal sealed class ClassificationAdapter : RecyclerView.Adapter
{
    private readonly HashSet<string> _expanded = [];
    private IReadOnlyList<RaceDockRow> _rows = [];
    private IReadOnlyList<RaceDockSplitPoint> _splits = [];
    private ColumnPlan? _plan;
    private int _planVersion;

    public override int ItemCount => _plan is null ? 0 : _rows.Count;

    /// <summary>A new plan is a new kind of row, so the recycler never hands an old one its values.</summary>
    public override int GetItemViewType(int position) => _planVersion;

    public void Show(RaceDockFlyoutState state, ColumnPlan plan)
    {
        var previous = _rows;
        _rows = state.Rows;
        _splits = state.SplitPoints;
        if (_plan?.Key != plan.Key)
        {
            _plan = plan;
            _planVersion++;
            NotifyDataSetChanged();
            return;
        }
        var shared = Math.Min(previous.Count, _rows.Count);
        // Only rows whose values moved are drawn again; most of a field is unchanged between two updates.
        for (var index = 0; index < shared; index++)
            if (!RowsEqual(previous[index], _rows[index])) NotifyItemChanged(index);
        if (_rows.Count > shared) NotifyItemRangeInserted(shared, _rows.Count - shared);
        else if (previous.Count > shared) NotifyItemRangeRemoved(shared, previous.Count - shared);
    }

    public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
    {
        var view = new ClassificationRowView(parent.Context!, _plan!, _splits);
        var holder = new RowHolder(view);
        if (_plan!.Expands) view.Click += (_, _) => Toggle(holder.BindingAdapterPosition);
        return holder;
    }

    public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
    {
        var row = _rows[position];
        ((ClassificationRowView)holder.ItemView).Bind(row, _expanded.Contains(Identity(row)));
    }

    private void Toggle(int position)
    {
        if (position < 0 || position >= _rows.Count) return;
        var identity = Identity(_rows[position]);
        if (!_expanded.Remove(identity)) _expanded.Add(identity);
        NotifyItemChanged(position);
    }

    /// <summary>Open details follow the driver, not the position.</summary>
    private static string Identity(RaceDockRow row) => $"{row.Code}\n{row.Name}";

    /// <summary>Records compare their lists by reference, and every snapshot builds new ones.</summary>
    internal static bool RowsEqual(RaceDockRow left, RaceDockRow right)
    {
        return Flat(left) == Flat(right)
            && left.Splits.SequenceEqual(right.Splits)
            && (left.Tyre?.Wheels ?? []).SequenceEqual(right.Tyre?.Wheels ?? [])
            && left.Sectors.Count == right.Sectors.Count
            && left.Sectors.Zip(right.Sectors).All(pair =>
                pair.First with { MiniSectors = NoMiniSectors } == pair.Second with { MiniSectors = NoMiniSectors }
                && pair.First.MiniSectors.SequenceEqual(pair.Second.MiniSectors));

        static RaceDockRow Flat(RaceDockRow row) => row with
        {
            Sectors = NoSectors,
            Splits = NoSplits,
            Tyre = row.Tyre is null ? null : row.Tyre with { Wheels = NoWheels }
        };
    }

    private static readonly RaceDockSector[] NoSectors = [];
    private static readonly RaceDockMiniSector[] NoMiniSectors = [];
    private static readonly RaceDockSplit[] NoSplits = [];
    private static readonly RaceDockTyreWheel[] NoWheels = [];

    private sealed class RowHolder(View view) : RecyclerView.ViewHolder(view);
}
