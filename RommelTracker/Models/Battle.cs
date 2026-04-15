using System;

namespace RommelTracker.Models;

/// <summary>
/// A battle or operation with a date range and a rough geographic extent.
/// Rendered as a semi-transparent polygon that's only visible when active.
/// </summary>
public class Battle
{
    public string Name { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    /// <summary>Rough bounding box in lat/lng — south, west, north, east.</summary>
    public double South { get; set; }
    public double West { get; set; }
    public double North { get; set; }
    public double East { get; set; }

    public string Summary { get; set; } = "";

    public bool IsActiveOn(DateTime date) => date >= StartDate && date <= EndDate;
}
