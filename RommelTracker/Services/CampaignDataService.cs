using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RommelTracker.Models;

namespace RommelTracker.Services;

public class CampaignDataService
{
    public List<Commander> Commanders { get; private set; } = new();
    public List<Battle> Battles { get; private set; } = new();

    public DateTime MinDate => Commanders.SelectMany(c => c.Positions).Min(p => p.Date);
    public DateTime MaxDate => Commanders.SelectMany(c => c.Positions).Max(p => p.Date);

    public void Load(string dataDirectory)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        Commanders = new List<Commander>
        {
            LoadCommander(
                Path.Combine(dataDirectory, "rommel_positions.json"),
                id: "rommel",
                shortName: "Rommel",
                fullName: "Generalfeldmarschall Erwin Rommel",
                color: "#ff6b35",
                options),
            LoadCommander(
                Path.Combine(dataDirectory, "montgomery_positions.json"),
                id: "montgomery",
                shortName: "Montgomery",
                fullName: "General Bernard Montgomery",
                color: "#4a9eff",
                options)
        };

        var battlesJson = File.ReadAllText(Path.Combine(dataDirectory, "battles.json"));
        Battles = JsonSerializer.Deserialize<List<Battle>>(battlesJson, options)
                  ?? new List<Battle>();
    }

    private static Commander LoadCommander(
        string path, string id, string shortName, string fullName, string color,
        JsonSerializerOptions options)
    {
        var json = File.ReadAllText(path);
        var positions = JsonSerializer.Deserialize<List<CommanderPosition>>(json, options)
                        ?? new List<CommanderPosition>();
        return new Commander
        {
            Id = id,
            ShortName = shortName,
            FullName = fullName,
            Color = color,
            Positions = positions.OrderBy(p => p.Date).ToList()
        };
    }
}
