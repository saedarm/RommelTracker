# North Africa Campaign Tracker

Interactive WPF map of the North Africa Campaign, February 1941 – May 1943.
Tracks both Erwin Rommel and Bernard Montgomery, with battle overlays that
appear when their date ranges are active.

## Getting started

1. Open `RommelTracker.sln` in Rider
2. Restore NuGet packages (Mapsui.Wpf and Mapsui.Nts)
3. Run — target is `net8.0-windows`, WPF

## Project layout

```
RommelTracker/
├── Models/
│   ├── CommanderPosition.cs       # A keyframe: date + lat/lng + metadata
│   ├── Commander.cs               # Identity, color, full position list
│   ├── InterpolatedPosition.cs    # Result type from the interpolator
│   └── Battle.cs                  # Battle: name, date range, bounding box
├── Services/
│   ├── CampaignDataService.cs     # Loads commanders + battles from JSON
│   └── PositionInterpolator.cs    # Linear interp, returns null pre-arrival
├── Data/
│   ├── rommel_positions.json      # 27 keyframes Feb 1941 – Mar 1943
│   ├── montgomery_positions.json  # 17 keyframes Aug 1942 – May 1943
│   └── battles.json               # 11 major battles with bbox + summary
├── CommanderLayers.cs             # Bundles Mapsui layers per commander
├── App.xaml / App.xaml.cs
└── MainWindow.xaml / .xaml.cs     # UI wiring
```

## What you'll see

- **Rommel** in orange (`#ff6b35`)
- **Montgomery** in blue (`#4a9eff`)
- Each commander has four map layers: full route (faint dashed), traveled trail
  (bright solid), keyframe dots (clickable), current marker (large)
- **Battle polygons** in tan, semi-transparent, only visible when the current
  date falls inside their date range
- Side panel shows current location and context for both commanders, plus a
  list of any battles active on the current date
- Montgomery's marker is hidden before 13 August 1942 (when he took command of
  Eighth Army) — his panel shows "Not yet in theater" instead

## Architecture notes

The two-commander system is generic — `Commander` and `PositionInterpolator`
don't know anything about Rommel or Monty specifically. Adding Auchinleck,
O'Connor, von Arnim, or anyone else is now just: drop a JSON file in `Data/`
and add one entry to `CampaignDataService.Load`.

The interpolator returns `null` for dates before a commander's first known
position, which `MainWindow.UpdateCommander` handles by hiding the marker
and trail. This is how Monty stays off the map for the first 18 months.

Battle polygons are simple lat/lng bounding boxes. They're not tactical
accuracy — they're "this is roughly where the fighting was happening." The
per-feature style is rebuilt on each slider tick: active battles get a
semi-transparent tan fill, inactive battles have no style and don't render.

## Battles included

1. Siege of Tobruk (Apr–Nov 1941)
2. Operation Battleaxe (Jun 1941)
3. Operation Crusader (Nov–Dec 1941)
4. Battle of Gazala (May–Jun 1942)
5. Fall of Tobruk (Jun 1942)
6. First Battle of El Alamein (Jul 1942)
7. Battle of Alam el Halfa (Aug–Sep 1942)
8. Second Battle of El Alamein (Oct–Nov 1942)
9. Battle of Kasserine Pass (Feb 1943)
10. Battle of Medenine (Mar 1943)
11. Battle of the Mareth Line (Mar 1943)

## Notes on Montgomery's data

Monty arrived in Egypt on 13 August 1942 to take command of Eighth Army.
His track therefore covers only the second half of the campaign. The 17
keyframes are drawn from his memoirs and Nigel Hamilton's three-volume
biography. Confidence is generally high through the documented battles
and lower during the long pursuit phase (Nov 1942 – Jan 1943) where his
exact daily positions are less well recorded.

## Next steps to consider

- **Key moments jump menu** — buttons that snap the slider to "Crusader,"
  "Gazala," "Alamein I," "Alamein II," "Kasserine," "Mareth"
- **Road-snapped interpolation** — paths follow the Via Balbia rather than
  cutting through the Mediterranean
- **More commanders** — Auchinleck (until Aug 1942), O'Connor (Compass and
  capture), von Arnim (Tunisia)
- **Frontline overlay** — the Axis/Allied line as a polyline that morphs
  through time. Hardest feature to source data for.
- **Period basemap** — replace OSM with georeferenced WW2 Army Map Service
  sheets (public domain, UT Austin PCL collection)
- **Confidence visualization** — interpolated marker rendered as a fuzzy
  circle scaled by gap-to-nearest-keyframe
- **Unit strength sidebar** — Panzerarmee Afrika and Eighth Army tank
  counts as a small chart that updates with the date
