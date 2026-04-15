using Mapsui.Layers;
using Mapsui.Nts;

namespace RommelTracker;

/// <summary>
/// Bundles the four Mapsui layers and feature handles that belong to a
/// single commander: full route, traveled trail, keyframe dots, current marker.
/// </summary>
internal class CommanderLayers
{
    public required string CommanderId { get; init; }
    public required MemoryLayer FullPathLayer { get; init; }
    public required MemoryLayer TraveledPathLayer { get; init; }
    public required GeometryFeature TraveledPathFeature { get; init; }
    public required MemoryLayer KeyframeLayer { get; init; }
    public required MemoryLayer MarkerLayer { get; init; }
    public required GeometryFeature MarkerFeature { get; init; }
}
