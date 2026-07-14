# GPU-Accelerated Visualization of Historical Wildfire Propagation

Companion repository for the MethodsX article *"GPU-Accelerated Visualization of
Historical Wildfire Propagation with Temporal Geospatial Data Integration"*
(Jose et al.). It contains the complete Unity project implementing the method,
the datasets used in the article, and the analysis scripts behind its figures
and validation tables.

## Contents

- **Unity project** (Unity 6000.0.24f1, URP): `Assets/`, `ProjectSettings/`, `Packages/` -
  the `RealTerrain` scene, fire/ash VFX Graph assets, and all method scripts
  (`Assets/Scripts/Using/`).
- **Data** (`Assets/JSONS/`): fire ignition/extinction events (18,175 records),
  fire polygons, and the wind time series. Fire event and polygon data were
  provided by project collaborators and are published here with their permission.
  The wind dataset is publicly available. Source GeoTIFF rasters and the
  conversion script are in `Assets/tif converter/`.
  Note: 1,657 of the 18,175 extinction records carry times earlier than their
  ignition (a day/week wrap in the source export); the simulator extinguishes
  these immediately upon activation.
- **Spatial validation** (`SpatialValidation/`): the script that quantifies the
  coordinate-transformation error against WGS84 geodesic references (reported
  in the article) and its per-point output CSVs.
- **Performance analysis** (`PerformanceExports/`): the raw performance logs and
  the script that generates the article performance figures.

### Running the analysis scripts

The Python scripts in `SpatialValidation/` and `PerformanceExports/` require:

```
pip install pyproj pandas numpy matplotlib
```

Each script can then be run directly, e.g. `python spatial_error_validation.py`.

## Third-party assets

- `Assets/NaughtyAttributes/` - MIT License (Denis Rizov).
- Two particle textures from Unity Technologies' free Particle Pack, under the
  Unity Companion License.
- All other assets and code are by the authors.

---

# Fire Project

This Unity 6 project simulates the progression of wildfire using real geospatial and meteorological data. This manual provides a step-by-step guide to using the simulator correctly.

---

## Requirements

- Unity 6000.0.0.24f1 (URP)

---

## Project Structure Overview

- **Scene file:** `Assets/Scenes/RealTerrain.unity`
- **Main controller object:** `Fire Manager` (contains `FirePointFromJsonViewer`)
- **JSON files folder:** `Assets/JSONS/`
  - `fire_burn_start.json` *(required)*
  - `fire_burn_end.json` *(required)*
  - `wind_data.json` *(optional)*
  - `polygons_converted.json` *(optional)*

---

## Quick Start Checklist

✅ Open `RealTerrain` scene  
✅ Select `Fire Manager` object  
✅ Load `fire_burn_start.json`  
✅ Load `fire_burn_end.json`  
✅ Press Play to start simulation  

---

## Step 1 - Open the Scene

1. In the Unity Project window, navigate to `Assets/Scenes`.
2. Double-click the scene named `RealTerrain`.

![Open Scene](images/open_scene.png)



## Step 2 - Select the Fire Manager

1. In the Hierarchy window, locate the object named **Fire Manager**.
2. Ensure the `FirePointFromJsonViewer` script is visible in the Inspector.

![Fire Manager](images/fire_manager.png)

## Step 3 - Load Fire Ignition Data *(Required)*

1. In the Inspector, under `FirePointFromJsonViewer`, click the button **`Load Fire Ignition JSON`**.
2. In the file browser, navigate to `Assets/JSONS/` and select **`fire_burn_start.json`**.

This loads all fire points with their ignition times.

![Load Fire Ignition JSON](images/load_fire_ignition_json.png)

## Step 4 - Load Fire Extinction Data *(Required)*

1. Still in the `FirePointFromJsonViewer`, click **`Load Fire Extinction JSON`**.
2. Select the file **`fire_burn_end.json`** from `Assets/JSONS/`.

This sets when each fire point will be extinguished.

![Load Fire Extinction JSON](images/load_fire_extinction_json.png)

## Step 5 - Load Wind Data *(Optional)*

1. Click **`Load Wind JSON`**.
2. Choose **`wind_data.json`** from `Assets/JSONS/`.

Wind will influence the fire particle system if wind is enabled.

![Load Wind JSON](images/load_wind_json.png)

## Step 6 - Load Polygon Visualization *(Optional)*

To visualize polygon areas of fire spread:

1. Select the object with the `TerrainPolygonFromLatLngJsonWithID` script.
2. In the Inspector, click **`Load Polygon JSON`**.
3. Select **`polygons_converted.json`** from `Assets/JSONS/`.

This step is purely for visualization and not required for the fire point simulation.

![Load Polygon JSON](images/load_polygon_json.png)

## Step 7 - Configure Parameters *(Optional)*

All parameters can be configured via the Inspector before running the simulation.

### In `FirePointFromJsonViewer`:
- **`simulationMinuteToSeconds`**: Controls the simulation time scale.
- **`enableWind`**: Enables/disables wind influence.
- **`firePrefab`**, **`ashPrefab`**, **`ashDecalPrefab`**: Define visual prefabs.
- **Animation Curves** and **Durations**: Customize the speed and style of fire appearance/extinction.
- **`scaleMultiplier`**: Adjusts the size of the fire.

![FirePointFromJsonViewer Parameters](images/fire_point_parameters.png)

### In `LatLngAreaDrawer` (used for coordinate conversion):
- **`minLatitude`, `maxLatitude`**
- **`minLongitude`, `maxLongitude`**
- **`realWorldScale`** - defines how many real-world meters correspond to one Unity unit.  
  For example, if `realWorldScale = 100`, then **1 Unity unit = 100 meters** in the real world.

These values define the mapping from geographic coordinates (latitude/longitude) to positions on the Unity terrain.

![LatLngAreaDrawer Parameters](images/lat_lng_area_drawer.png)

---

## Starting the Simulation

1. Ensure both **ignition** and **extinction** JSON files have been loaded successfully
2. Press **Play** in the Unity Editor to begin the simulation
3. Monitor the **Simulation Timer** in the UI to track progress

> **Tip:** You can adjust the simulation speed in real-time by modifying `simulationMinuteToSeconds` during play mode.

---

## Resetting the Simulation

To reset the simulation or to visualize the gizmos again:

- Exit Play Mode
- Reload the scene or re-import the JSON files

This clears all visual instances and reloads data.
