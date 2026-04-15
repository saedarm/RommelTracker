namespace RommelTracker.Models;

/// <summary>
/// The computed position for a commander on any arbitrary date — either a real
/// documented position or an interpolation between two keyframes.
/// </summary>
public class InterpolatedPosition
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsInterpolated { get; set; }
    public string Description { get; set; } = "";
    public CommanderPosition? NearestKeyframe { get; set; }
}
