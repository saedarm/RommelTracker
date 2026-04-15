using System;

namespace RommelTracker.Models;

/// <summary>
/// A single documented position of a commander at a specific point in time.
/// </summary>
public class CommanderPosition
{
    public DateTime Date { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string LocationName { get; set; } = "";
    public string Context { get; set; } = "";
    public string Source { get; set; } = "";

    /// <summary>
    /// "high" = documented in primary source for that exact date.
    /// "medium" = inferred from unit position or adjacent entries.
    /// "low" = best guess based on known movement patterns.
    /// </summary>
    public string Confidence { get; set; } = "medium";
}
