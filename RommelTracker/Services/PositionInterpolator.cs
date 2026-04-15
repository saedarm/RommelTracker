using System;
using System.Collections.Generic;
using System.Linq;
using RommelTracker.Models;

namespace RommelTracker.Services;

/// <summary>
/// Given a list of keyframe positions and an arbitrary date, returns the
/// commander's estimated position. Linear interpolation between adjacent
/// keyframes. Returns null for dates before the commander has any data.
/// </summary>
public class PositionInterpolator
{
    private readonly List<CommanderPosition> _positions;

    public PositionInterpolator(List<CommanderPosition> positions)
    {
        if (positions == null || positions.Count == 0)
            throw new ArgumentException("Must provide at least one position", nameof(positions));
        _positions = positions.OrderBy(p => p.Date).ToList();
    }

    public DateTime FirstDate => _positions.First().Date;
    public DateTime LastDate => _positions.Last().Date;

    /// <summary>
    /// Returns null if the date is before this commander's first known position.
    /// </summary>
    public InterpolatedPosition? GetPositionAt(DateTime date)
    {
        if (date < _positions.First().Date) return null;

        if (date >= _positions.Last().Date)
            return Exact(_positions.Last());

        // Find bracketing keyframes
        CommanderPosition? before = null;
        CommanderPosition? after = null;
        for (int i = 0; i < _positions.Count - 1; i++)
        {
            if (_positions[i].Date <= date && _positions[i + 1].Date >= date)
            {
                before = _positions[i];
                after = _positions[i + 1];
                break;
            }
        }

        if (before == null || after == null)
            return Exact(_positions.Last());

        if (before.Date == date) return Exact(before);
        if (after.Date == date) return Exact(after);

        var totalSpan = (after.Date - before.Date).TotalDays;
        var elapsed = (date - before.Date).TotalDays;
        var t = elapsed / totalSpan;

        var lat = before.Latitude + (after.Latitude - before.Latitude) * t;
        var lng = before.Longitude + (after.Longitude - before.Longitude) * t;

        return new InterpolatedPosition
        {
            Latitude = lat,
            Longitude = lng,
            IsInterpolated = true,
            Description = $"Between {before.LocationName} and {after.LocationName}",
            NearestKeyframe = elapsed < totalSpan / 2 ? before : after
        };
    }

    private static InterpolatedPosition Exact(CommanderPosition p) => new()
    {
        Latitude = p.Latitude,
        Longitude = p.Longitude,
        IsInterpolated = false,
        Description = $"{p.LocationName} — {p.Context}",
        NearestKeyframe = p
    };
}
