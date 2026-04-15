# North Africa Campaign Tracker

An interactive WPF map of the North Africa Campaign, **February 1941 –
May 1943**, tracking both Erwin Rommel and Bernard Montgomery day by day.
Drag the slider, hit play, or click a battle name to jump — the map shows
where each commander was, the trail behind them, and which battles were
raging at that moment.

Built in C# / .NET 8 with [Mapsui 5](https://mapsui.com) and OpenStreetMap
tiles via MapTiler. Runs on Windows.

## Getting started

1. **Get a free MapTiler API key** at [maptiler.com/cloud](https://www.maptiler.com/cloud/) — the free tier includes 100k tile requests per month, plenty for development.
2. **Create a `.env` file** in the project folder (next to `RommelTracker.csproj`) with:
   ```
   MAPTILER_API_KEY=your_key_here
   ```
3. Open `RommelTracker.sln` in Rider (or Visual Studio)
4. Restore NuGet packages — Rider will prompt automatically
5. Run — the target is `net8.0-windows`, WPF

The first build pulls `Mapsui.Wpf 5.0.2`, `Mapsui.Nts 5.0.2`, and `DotNetEnv`. Everything else comes from the .NET 8 base.

### About the basemap

This app uses [MapTiler](https://www.maptiler.com/) for basemap tiles rather than OpenStreetMap directly. OSM's tile server has strict usage policies and aggressively rate-limits unidentified clients — early versions of this app saw frequent 503 errors with `OpenStreetMap.CreateTileLayer()`. MapTiler's free tier solves that, gives you several styles to choose from, and uses OSM data anyway under the hood.

The tile style is set in `MainWindow.CreateMapTilerLayer()`. The default is `backdrop`, which is intentionally muted so the commander trails and battle polygons stand out. Other options worth trying by changing the `style` constant:

- `topo-v2` — terrain-shaded with elevation contours, good for showing the desert geography
- `satellite` — actual satellite imagery; striking but anachronistic
- `basic-v2` — clean OSM-like styling
- `landscape` — terrain-focused with a softer palette

### Keeping your key out of source control

The `.env` file should never be committed. The project's `.gitignore` excludes it, and `Env.TraversePath().Load()` in `CreateMapTilerLayer` reads the file at startup. If the key is missing, the app throws an `InvalidOperationException` with a clear message rather than silently failing with a 401 from MapTiler an hour later.

## What you'll see

- **Rommel** in orange (`#ff6b35`), **Montgomery** in blue (`#4a9eff`)
- Each commander gets four map layers stacked together:
  - **Full route** — faint dashed line showing the entire campaign path
  - **Traveled trail** — bright solid line that grows behind the marker as
    the slider advances
  - **Keyframe dots** — small clickable markers at every documented position
  - **Current marker** — large dot at the commander's position on the
    selected date
- **Battle polygons** in semi-transparent tan, only visible when the current
  date falls inside the battle's date range
- **Side panel** showing date, location, and context for both commanders,
  plus a list of any battles active on the current date
- **Playback controls** — start, step back, play/pause, step forward, end,
  with a speed selector (1, 7, 14, or 30 days per second)
- **Jump menu** — a row of buttons across the bottom that snap the slider
  to the start of any major battle
- **Click any keyframe dot** to jump the slider to that date

## Architecture

```
RommelTracker/
├── Models/                              ← plain POCOs, no Mapsui dependency
│   ├── CommanderPosition.cs             ← a keyframe: date + lat/lng + metadata
│   ├── Commander.cs                     ← identity, color, position list
│   ├── InterpolatedPosition.cs          ← result type from the interpolator
│   └── Battle.cs                        ← battle: name, date range, bbox
├── Services/                            ← pure logic, also no Mapsui
│   ├── CampaignDataService.cs           ← loads commanders + battles from JSON
│   └── PositionInterpolator.cs          ← linear interp, returns null pre-arrival
├── Data/                                ← campaign data as editable JSON
│   ├── rommel_positions.json            ← 66 keyframes Feb 1941 – Mar 1943
│   ├── montgomery_positions.json        ← 44 keyframes Aug 1942 – May 1943
│   └── battles.json                     ← 11 major battles with bbox + summary
├── CommanderLayers.cs                   ← bundles Mapsui layers per commander
├── App.xaml / App.xaml.cs               ← WPF app entry point
└── MainWindow.xaml / .xaml.cs           ← all UI wiring + Mapsui integration
```

The deliberate split: anything Mapsui-touching lives only in `MainWindow`
and `CommanderLayers`. The Models and Services folders are plain POCOs and
LINQ — they don't import Mapsui at all. This means the interpolator can be
unit tested without spinning up a window, and the Mapsui v4 → v5 upgrade
only required edits in one file.

## How the pieces fit

**`CampaignDataService`** loads every JSON file in `Data/` on startup and
hands back a list of `Commander` objects plus a list of `Battle` objects.
Adding a third commander (Auchinleck, von Arnim, etc.) means dropping a
new JSON file and adding one line in `CampaignDataService.Load`.

**`PositionInterpolator`** takes a sorted keyframe list and answers "where
was this commander on date X?" Linear interpolation between adjacent
keyframes. Returns `null` for dates before the commander's first known
position — this is how Montgomery stays off the map until he arrives in
Egypt on 13 August 1942.

**`MainWindow`** is the only file that knows about Mapsui. On startup it
builds one `CommanderLayers` bundle per commander (4 layers each) plus a
single battle layer. On every slider tick it asks each interpolator for
the current position, updates the marker geometry, regenerates the
traveled trail line, refreshes the active-battles list, and toggles the
per-feature style on each battle polygon based on whether it's active.

**The jump menu** is data-driven: it reads `battles.json` at startup and
generates one button per battle. Add a battle to the JSON, get a button.
Labels are abbreviated (`"Battle of Gazala"` → `"Gazala"`,
`"Operation Crusader"` → `"Crusader"`) so the row stays compact.

## Data — what's in and where it came from

### Rommel: 66 keyframes
Drawn primarily from *The Rommel Papers* (Liddell Hart edition), with
context from the standard campaign histories — Playfair's official British
history, Barr's *Pendulum of War*, and general knowledge of Afrika Korps
movements. Confidence ratings reflect how specific the sources tend to be:

- **High** — directly mentioned in primary source for that exact date
- **Medium** — inferred from unit positions or adjacent dated entries
- **Low** — educated guess based on movement patterns

Coverage is densest during the active battle phases: 8 keyframes for the
March-April 1941 first offensive, 7 for the Battle of Gazala alone
(including distinct entries for the Cauldron, Bir Hakeim, and Knightsbridge),
11 for the long retreat from Alamein to Tunisia. Sparser during the static
phases of the Tobruk siege and the spring 1942 buildup.

### Montgomery: 44 keyframes
From his memoirs and Nigel Hamilton's three-volume biography *Monty*. His
track only starts on 13 August 1942 (when he took command of Eighth Army)
and runs through the German surrender at Tunis on 13 May 1943. Coverage is
densest during Second Alamein (5 keyframes for the rhythm of Lightfoot →
crumbling → Supercharge), the Mareth battle (5 keyframes including the
Tebaga Gap left hook), and the November 1942 pursuit through Libya.

### Battles: 11 entries
Each battle is a name, date range, rough geographic bounding box, and
short summary:

1. **Siege of Tobruk** (Apr–Nov 1941)
2. **Operation Battleaxe** (Jun 1941)
3. **Operation Crusader** (Nov–Dec 1941)
4. **Battle of Gazala** (May–Jun 1942)
5. **Fall of Tobruk** (Jun 1942)
6. **First Battle of El Alamein** (Jul 1942)
7. **Battle of Alam el Halfa** (Aug–Sep 1942)
8. **Second Battle of El Alamein** (Oct–Nov 1942)
9. **Battle of Kasserine Pass** (Feb 1943)
10. **Battle of Medenine** (Mar 1943)
11. **Battle of the Mareth Line** (Mar 1943)

The bounding boxes are loose — they enclose the rough area where the
fighting happened, not tactical accuracy. For tighter polygons, the
`Battle` model would need to swap from a bbox to a real vertex list, but
the rendering code mostly stays the same.

### A note on historical accuracy

This is a high-quality scaffold, not a primary source. For a serious
historical product you would cross-reference these positions against the
Panzerarmee Afrika *Kriegstagebuch* entries at the
Bundesarchiv-Militärarchiv in Freiburg and the Eighth Army war diaries at
the National Archives in Kew. Treat anything marked "low" confidence as a
genuine guess — the Christmas 1942 entries for both commanders are the
weakest in the dataset, since I know neither was at Tripoli yet but
neither memoir pins an exact location.

## Notable design decisions

**The 4-layer-per-commander pattern** lets each commander have their own
visual identity (color, line weight, marker scale) without any branching
logic. Adding a commander is a JSON file plus one line.

**Linear interpolation between keyframes** is the right starting point but
its weakness shows when keyframes are far apart along the coast — a long
straight line between Tobruk and Tripoli will clip through the
Mediterranean. The fix is road-snapping along the Via Balbia (the coastal
road, which is genuinely where most movement happened), but that requires
hand-digitizing the road as a polyline first.

**Battle polygons rebuild their per-feature style on every tick** rather
than maintaining persistent state. With 11 battles this is instant; if you
ever push to 100+ battles you'd want to cache styles and only update the
ones that crossed an active/inactive boundary on this tick.

**The traveled-trail line is regenerated from scratch** on every slider
tick rather than appending a single segment. With 60-70 keyframes this is
also instant. Past 1000 keyframes you'd want to cache the historical
geometry and only recompute the live tail segment.

**Click-to-jump uses Mapsui's Tag-based hit testing** — keyframe layers
are marked with `Tag = "keyframes"`, and the click handler asks
`e.GetMapInfo()` for hit-tested features only on tagged layers. Adding
other clickable layer groups later (battle polygons, frontlines, unit
markers) would just mean tagging them differently and dispatching in the
handler.

## Mapsui 5 notes

This project was originally built against Mapsui 4 and migrated to 5.0.2.
Three things changed at the v4 → v5 boundary:

1. **`Map.Home` was removed.** Replaced with calling
   `Map.Navigator.ZoomToBox(...)` directly after assigning the map to the
   control. The navigator postpones the call internally until the
   MapControl is initialized.
2. **`MemoryLayer.IsMapInfoLayer` was removed.** Hit-testable layers are
   now marked via the `Tag` property and filtered by tag when calling
   `GetMapInfo`.
3. **The `Info` event is gone.** Replaced by `Map.Tapped` (and friends),
   which give you a `MapEventArgs` with a `GetMapInfo(layers)` method to
   call yourself. You pass exactly which layers should be hit-tested,
   which is actually a nicer design than the v4 implicit version.

## What's next

The natural extensions, roughly in order of impact-per-effort:

1. **Auto-zoom on jump menu clicks** — when you click "Gazala", also pan
   and zoom the map to the battle's bounding box. Maybe 20 lines of code,
   makes the jump menu feel much more powerful.
2. **Confidence visualization** — render interpolated markers as fuzzy
   circles whose radius scales with the gap to the nearest keyframe.
   Honest about uncertainty.
3. **A third commander** — Auchinleck would be the most historically
   interesting since he covers the gap before Monty (commanding through
   First Alamein in July 1942). Architecturally trivial: one JSON file
   plus one line in `CampaignDataService`.
4. **Road-snapped interpolation along the Via Balbia** — the highest-impact
   accuracy improvement. Hand-digitize the coastal road as a polyline,
   then project interpolated points onto the nearest segment.
5. **More keyframes** — both datasets have room to roughly double in
   density before diminishing returns set in. Pure data work.
6. **Frontline overlay** — the Axis/Allied line on each date as a
   morphing polyline. The hardest feature because the data doesn't exist
   in clean form anywhere — you'd have to digitize it from historical maps.
7. **Period-appropriate basemap** — swap OSM for georeferenced WW2 Army
   Map Service tiles (public domain, available from the UT Austin PCL
   collection).
8. **Unit strength sidebar** — Panzerarmee Afrika and Eighth Army tank
   counts as a small chart that updates with the date. The data exists
   in unit returns and would visualize the dramatic erosion through 1942.

## License & credits

Personal hobby project. Basemap tiles served by [MapTiler](https://www.maptiler.com/), with underlying data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright) (ODbL). Mapping powered by [Mapsui](https://mapsui.com). Environment variable loading via [DotNetEnv](https://github.com/tonerdo/dotnet-env). Historical positions and context drawn from the published memoirs and secondary sources noted above — no primary archival research has gone into this dataset.