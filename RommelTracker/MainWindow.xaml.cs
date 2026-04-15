using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BruTile.Predefined;
using BruTile.Web;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling.Layers;
using Mapsui.UI;
using NetTopologySuite.Geometries;
using RommelTracker.Models;
using RommelTracker.Services;
using Brush = Mapsui.Styles.Brush;
using Color = Mapsui.Styles.Color;
using Pen = Mapsui.Styles.Pen;
using Point = NetTopologySuite.Geometries.Point;
using DotNetEnv;
namespace RommelTracker;

public partial class MainWindow : Window
{
    private readonly CampaignDataService _data = new();
    private readonly Dictionary<string, PositionInterpolator> _interpolators = new();
    private readonly Dictionary<string, CommanderLayers> _layers = new();

    private MemoryLayer? _battleLayer;

    // Playback
    private readonly DispatcherTimer _playbackTimer = new();
    private bool _isPlaying;
    private double _daysPerTick = 7;
    private const int TimerIntervalMs = 100;

    /// <summary>View model for a single jump-menu button.</summary>
    private record JumpMenuItem(string Label, double Days, string Tooltip);

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Send Mapsui's logs to the debug pane instead of painting them on the map
        Mapsui.Logging.Logger.LogDelegate = (level, message, ex) =>
            System.Diagnostics.Debug.WriteLine($"[Mapsui {level}] {message}");

        // Load data
        var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
        _data.Load(dataDir);

        foreach (var commander in _data.Commanders)
            _interpolators[commander.Id] = new PositionInterpolator(commander.Positions);

        // Build map
        var map = new Map();
        map.Layers.Add(CreateMapTilerLayer());

        // Battle polygons sit just above the basemap so commander layers stay readable
        _battleLayer = BuildBattleLayer();
        map.Layers.Add(_battleLayer);

        // One set of layers per commander, in declared order so Rommel renders under Monty
        foreach (var commander in _data.Commanders)
        {
            var bundle = BuildCommanderLayers(commander);
            _layers[commander.Id] = bundle;
            map.Layers.Add(bundle.FullPathLayer);
            map.Layers.Add(bundle.TraveledPathLayer);
            map.Layers.Add(bundle.KeyframeLayer);
            map.Layers.Add(bundle.MarkerLayer);
        }

        // Zoom to North Africa (covers Tripoli to Alamein, with some Tunisia headroom)
        // Mapsui 5 removed Map.Home — call the Navigator directly after the map is assigned.
        // The Navigator postpones the call internally until the MapControl is initialized.
        var (minX, minY) = SphericalMercator.FromLonLat(8.0, 28.0);
        var (maxX, maxY) = SphericalMercator.FromLonLat(32.0, 36.0);

        MapControl.Map = map;
        map.Navigator.ZoomToBox(new MRect(minX, minY, maxX, maxY));

        // Mapsui 5 replaced the Info event with pointer events that expose GetMapInfo()
        MapControl.Map.Tapped += MapControl_Tapped;

        // Slider scale
        var span = (_data.MaxDate - _data.MinDate).TotalDays;
        TimeSlider.Maximum = span;
        TimeSlider.Value = 0;

        MinDateText.Text = _data.MinDate.ToString("MMM yyyy");
        MaxDateText.Text = _data.MaxDate.ToString("MMM yyyy");

        BuildJumpMenu();

        _playbackTimer.Interval = TimeSpan.FromMilliseconds(TimerIntervalMs);
        _playbackTimer.Tick += PlaybackTimer_Tick;

        UpdateForSliderValue(0);
    }

    /// <summary>
    /// Generates jump-menu buttons from the battle list. Labels are kept short
    /// (battle name with "Battle of" / "Operation" stripped) so the row fits.
    /// </summary>
    private void BuildJumpMenu()
    {
        var items = new List<JumpMenuItem>
        {
            // Always include "Start" as the first button
            new("Start", 0, $"Jump to start of campaign ({_data.MinDate:d MMM yyyy})")
        };

        foreach (var battle in _data.Battles.OrderBy(b => b.StartDate))
        {
            var label = ShortLabelFor(battle.Name);
            var days = (battle.StartDate - _data.MinDate).TotalDays;
            var tooltip = $"{battle.Name} — begins {battle.StartDate:d MMM yyyy}";
            items.Add(new JumpMenuItem(label, days, tooltip));
        }

        JumpMenu.ItemsSource = items;
    }

    private static string ShortLabelFor(string battleName)
    {
        // Disambiguate the two Alameins before generic trimming
        if (battleName == "First Battle of El Alamein") return "Alamein I";
        if (battleName == "Second Battle of El Alamein") return "Alamein II";

        // Trim common prefixes so buttons stay narrow
        return battleName
            .Replace("Battle of the ", "")
            .Replace("Battle of ", "")
            .Replace("Operation ", "")
            .Replace("Siege of ", "Siege: ");
    }

    private void JumpButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        if (btn.Tag is null) return;

        if (!double.TryParse(btn.Tag.ToString(), out var days)) return;

        Pause();
        TimeSlider.Value = Math.Clamp(days, 0, TimeSlider.Maximum);
    }

    // -------- Layer construction --------

    private CommanderLayers BuildCommanderLayers(Commander commander)
    {
        var color = Color.FromString(commander.Color);
        var darkOutline = Color.FromString("#1a1a1a");

        // Full route — dashed faint line showing the entire path
        var fullCoords = commander.Positions
            .Select(p =>
            {
                var (x, y) = SphericalMercator.FromLonLat(p.Longitude, p.Latitude);
                return new Coordinate(x, y);
            })
            .ToArray();
        var fullPathFeature = new GeometryFeature { Geometry = new LineString(fullCoords) };
        var fullPathLayer = new MemoryLayer
        {
            Name = $"{commander.ShortName} route",
            Features = new[] { fullPathFeature },
            Style = new VectorStyle
            {
                Line = new Pen(WithAlpha(color, 90), 1.5) { PenStyle = PenStyle.Dash }
            }
        };

        // Traveled trail — bright solid line that grows during playback
        var traveledFeature = new GeometryFeature();
        var traveledLayer = new MemoryLayer
        {
            Name = $"{commander.ShortName} traveled",
            Features = new[] { traveledFeature },
            Style = new VectorStyle { Line = new Pen(color, 3) }
        };

        // Keyframe dots — small clickable markers at each documented position
        var keyframeFeatures = new List<IFeature>();
        for (int i = 0; i < commander.Positions.Count; i++)
        {
            var p = commander.Positions[i];
            var (x, y) = SphericalMercator.FromLonLat(p.Longitude, p.Latitude);
            var f = new GeometryFeature { Geometry = new Point(x, y) };
            f["commander_id"] = commander.Id;
            f["keyframe_index"] = i;
            keyframeFeatures.Add(f);
        }
        var keyframeLayer = new MemoryLayer
        {
            Name = $"{commander.ShortName} keyframes",
            Features = keyframeFeatures,
            // Mapsui 5 removed IsMapInfoLayer; we mark hit-testable layers via Tag instead
            Tag = "keyframes",
            Style = new SymbolStyle
            {
                SymbolScale = 0.55,
                Fill = new Brush(color),
                Outline = new Pen(darkOutline, 1)
            }
        };

        // Current-position marker
        var markerFeature = new GeometryFeature();
        var markerLayer = new MemoryLayer
        {
            Name = $"{commander.ShortName} marker",
            Features = new[] { markerFeature },
            Style = new SymbolStyle
            {
                SymbolScale = 1.2,
                Fill = new Brush(color),
                Outline = new Pen(darkOutline, 2)
            }
        };

        return new CommanderLayers
        {
            CommanderId = commander.Id,
            FullPathLayer = fullPathLayer,
            TraveledPathLayer = traveledLayer,
            TraveledPathFeature = traveledFeature,
            KeyframeLayer = keyframeLayer,
            MarkerLayer = markerLayer,
            MarkerFeature = markerFeature
        };
    }

    private MemoryLayer BuildBattleLayer()
    {
        var features = new List<IFeature>();
        foreach (var battle in _data.Battles)
        {
            var (x1, y1) = SphericalMercator.FromLonLat(battle.West, battle.South);
            var (x2, y2) = SphericalMercator.FromLonLat(battle.East, battle.North);

            var ring = new LinearRing(new[]
            {
                new Coordinate(x1, y1),
                new Coordinate(x2, y1),
                new Coordinate(x2, y2),
                new Coordinate(x1, y2),
                new Coordinate(x1, y1)
            });
            var poly = new Polygon(ring);

            var feature = new GeometryFeature { Geometry = poly };
            feature["battle_name"] = battle.Name;
            features.Add(feature);
        }

        return new MemoryLayer
        {
            Name = "Battles",
            Features = features,
            // Style is computed per-feature in the slider update so we can show/hide
            // based on whether the battle is active on the current date
            Style = null
        };
    }

    private static Color WithAlpha(Color c, int alpha) =>
        new Color(c.R, c.G, c.B, alpha);

    /// <summary>
    /// MapTiler tile source with a proper User-Agent. The "backdrop" style is
    /// muted on purpose so the commander trails and battle polygons stand out.
    /// Try "topo-v2" for terrain/elevation, "satellite" for imagery, or
    /// "basic-v2" for an OSM-like look.
    /// </summary>
    private static TileLayer CreateMapTilerLayer()
    {
        // Load .env from the application's working directory (next to the executable).
        // TraversePath lets it also walk up the directory tree, useful in dev where
        // bin/Debug/net8.0-windows is several levels below the project root.
        Env.TraversePath().Load();

        var apiKey = Environment.GetEnvironmentVariable("MAPTILER_API_KEY")
                     ?? throw new InvalidOperationException(
                         "MAPTILER_API_KEY not found. Add it to a .env file in the project root.");

        const string style = "backdrop";
        var url = $"https://api.maptiler.com/maps/{style}/{{z}}/{{x}}/{{y}}.png?key={apiKey}";

        var tileSource = new HttpTileSource(
            new GlobalSphericalMercator(0, 20),
            url,
            name: $"MapTiler {style}",
            configureHttpRequestMessage: request =>
            {
                request.Headers.UserAgent.ParseAdd("RommelTracker/1.0 (hobby project)");
            });

        return new TileLayer(tileSource) { Name = "Basemap" };
    }
    // -------- Slider / update loop --------

    private void TimeSlider_ValueChanged(object sender,
        System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateForSliderValue(e.NewValue);
    }

    private void UpdateForSliderValue(double days)
    {
        var date = _data.MinDate.AddDays(days);
        DateText.Text = date.ToString("d MMMM yyyy");

        UpdateCommander(date, "rommel",
            RommelLocationText, RommelContextText, RommelStatusText);
        UpdateCommander(date, "montgomery",
            MontyLocationText, MontyContextText, MontyStatusText);

        UpdateBattles(date);

        MapControl.Refresh();
    }

    private void UpdateCommander(DateTime date, string commanderId,
        TextBlock locationText, TextBlock contextText, TextBlock statusText)
    {
        var commander = _data.Commanders.First(c => c.Id == commanderId);
        var interpolator = _interpolators[commanderId];
        var bundle = _layers[commanderId];

        var pos = interpolator.GetPositionAt(date);

        if (pos == null)
        {
            // Not yet in theater — hide marker, hide trail, blank the panel
            bundle.MarkerFeature.Geometry = null;
            bundle.TraveledPathFeature.Geometry = null;
            bundle.MarkerLayer.DataHasChanged();
            bundle.TraveledPathLayer.DataHasChanged();

            locationText.Text = "—";
            contextText.Text = $"Not yet in theater (arrives {commander.FirstDate:d MMM yyyy})";
            statusText.Text = "";
            return;
        }

        var (mx, my) = SphericalMercator.FromLonLat(pos.Longitude, pos.Latitude);
        bundle.MarkerFeature.Geometry = new Point(mx, my);
        UpdateTraveledPath(commander, bundle, date, mx, my);

        bundle.MarkerLayer.DataHasChanged();
        bundle.TraveledPathLayer.DataHasChanged();

        locationText.Text = pos.NearestKeyframe?.LocationName ?? "Unknown";
        contextText.Text = pos.NearestKeyframe?.Context ?? "";
        statusText.Text = pos.IsInterpolated
            ? "◇ Interpolated position"
            : "● Documented position";
    }

    private static void UpdateTraveledPath(Commander commander, CommanderLayers bundle,
        DateTime upTo, double currentX, double currentY)
    {
        var coords = new List<Coordinate>();
        foreach (var p in commander.Positions)
        {
            if (p.Date > upTo) break;
            var (x, y) = SphericalMercator.FromLonLat(p.Longitude, p.Latitude);
            coords.Add(new Coordinate(x, y));
        }
        coords.Add(new Coordinate(currentX, currentY));

        bundle.TraveledPathFeature.Geometry = coords.Count >= 2
            ? new LineString(coords.ToArray())
            : null;
    }

    private void UpdateBattles(DateTime date)
    {
        if (_battleLayer == null) return;

        // Collect active battles for the side panel
        var active = _data.Battles.Where(b => b.IsActiveOn(date)).ToList();
        ActiveBattlesList.ItemsSource = active;
        NoBattlesText.Visibility = active.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Toggle each battle polygon's per-feature style based on whether it's active
        foreach (var feature in _battleLayer.Features)
        {
            if (feature is not GeometryFeature gf) continue;
            if (gf["battle_name"] is not string name) continue;

            var battle = _data.Battles.FirstOrDefault(b => b.Name == name);
            if (battle == null) continue;

            gf.Styles.Clear();
            if (battle.IsActiveOn(date))
            {
                gf.Styles.Add(new VectorStyle
                {
                    Fill = new Brush(new Color(212, 165, 116, 60)),  // soft tan, semi-transparent
                    Outline = new Pen(new Color(212, 165, 116, 220), 2)
                });
            }
        }

        _battleLayer.DataHasChanged();
    }

    // -------- Click-to-jump --------

    private void MapControl_Tapped(object? sender, MapEventArgs e)
    {
        // Mapsui 5: ask for hit-tested features by passing the layers we care about.
        // We tagged keyframe layers with Tag = "keyframes" when building them.
        var keyframeLayers = e.Map.Layers
            .Where(l => l.Tag is string s && s == "keyframes")
            .ToList();

        var mapInfo = e.GetMapInfo(keyframeLayers);
        var feature = mapInfo?.Feature;
        if (feature == null) return;

        if (feature["commander_id"] is not string commanderId) return;
        if (feature["keyframe_index"] is not int idx) return;

        var commander = _data.Commanders.First(c => c.Id == commanderId);
        var keyframe = commander.Positions[idx];
        var days = (keyframe.Date - _data.MinDate).TotalDays;

        // Hop back to the UI thread in case the event arrives on a different one
        Dispatcher.Invoke(() =>
        {
            TimeSlider.Value = Math.Max(0, days);
        });
    }

    // -------- Playback controls --------

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isPlaying) Pause(); else Play();
    }

    private void Play()
    {
        if (TimeSlider.Value >= TimeSlider.Maximum)
            TimeSlider.Value = 0;
        _isPlaying = true;
        PlayPauseButton.Content = "⏸ Pause";
        _playbackTimer.Start();
    }

    private void Pause()
    {
        _isPlaying = false;
        PlayPauseButton.Content = "▶ Play";
        _playbackTimer.Stop();
    }

    private void PlaybackTimer_Tick(object? sender, EventArgs e)
    {
        var increment = _daysPerTick * (TimerIntervalMs / 1000.0);
        var next = TimeSlider.Value + increment;
        if (next >= TimeSlider.Maximum)
        {
            TimeSlider.Value = TimeSlider.Maximum;
            Pause();
        }
        else
        {
            TimeSlider.Value = next;
        }
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        Pause();
        TimeSlider.Value = 0;
    }

    private void EndButton_Click(object sender, RoutedEventArgs e)
    {
        Pause();
        TimeSlider.Value = TimeSlider.Maximum;
    }

    private void StepBackButton_Click(object sender, RoutedEventArgs e)
    {
        Pause();
        TimeSlider.Value = Math.Max(0, TimeSlider.Value - 1);
    }

    private void StepForwardButton_Click(object sender, RoutedEventArgs e)
    {
        Pause();
        TimeSlider.Value = Math.Min(TimeSlider.Maximum, TimeSlider.Value + 1);
    }

    private void SpeedCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpeedCombo.SelectedItem is ComboBoxItem item &&
            item.Tag is string tag &&
            double.TryParse(tag, out var dps))
        {
            _daysPerTick = dps;
        }
    }
}