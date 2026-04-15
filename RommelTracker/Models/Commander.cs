using System;
using System.Collections.Generic;
using System.Linq;

namespace RommelTracker.Models;

/// <summary>
/// Represents a tracked commander with their identity, display style,
/// and full set of documented positions.
/// </summary>
public class Commander
{
    public string Id { get; set; } = "";
    public string ShortName { get; set; } = "";
    public string FullName { get; set; } = "";

    /// <summary>Hex color for marker, traveled trail, and dots.</summary>
    public string Color { get; set; } = "#ffffff";

    public List<CommanderPosition> Positions { get; set; } = new();

    public DateTime FirstDate => Positions.Min(p => p.Date);
    public DateTime LastDate => Positions.Max(p => p.Date);

    /// <summary>True if this commander has any documented position by the given date.</summary>
    public bool IsActiveOn(DateTime date) => date >= FirstDate;
}
