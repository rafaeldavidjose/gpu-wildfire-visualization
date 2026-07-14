# -*- coding: utf-8 -*-
"""
Quantitative spatial validation of the geodetic coordinate transformation
(reviewer comment D).

For every record in the fire ignition dataset and the polygon dataset, this
script computes:

1. The metric position produced by the system's transformation, replicating
   the Unity implementation bit-for-bit: single-precision (float32)
   arithmetic, the latitude-dependent meters-per-degree series evaluated at
   the fixed mean latitude of the simulation domain, and offsets relative to
   the configured domain origin (LatLngAreaDrawer / FirePointFromJsonViewer).

2. A double-precision reference position for the same record, computed with
   geodesic forward/inverse calculations on the WGS84 ellipsoid (pyproj.Geod),
   expressed in a local east/north frame anchored at the same domain origin.

It reports the planar displacement between (1) and (2): mean, RMSE, median,
95th percentile, and maximum, and writes per-point errors to CSV.

To isolate the contribution of single-precision quantization, the same
formula is also evaluated in float64 ("linearization-only" error).

Optionally verifies equivalence against a CSV exported from the Unity Editor
("Export Transformed Coordinates CSV" button on FirePointFromJsonViewer).

Usage:  python spatial_error_validation.py [--unity-csv exported.csv]
"""
import argparse
import csv
import json
import math
import os

import numpy as np
from pyproj import Geod

HERE = os.path.dirname(os.path.abspath(__file__))
JSONS = os.path.normpath(os.path.join(HERE, "..", "Assets", "JSONS"))

# Scene parameters (Assets/Scenes/RealTerrain.unity, LatLngAreaDrawer)
MIN_LAT = 39.04188
MAX_LAT = 39.04515
MIN_LNG = -9.182478
MAX_LNG = -9.180795
REAL_WORLD_SCALE = 100.0  # 1 Unity unit = 100 m

GEOD = Geod(ellps="WGS84")

F32 = np.float32
DEG2RAD_F32 = F32(math.pi / 180.0)  # Unity Mathf.Deg2Rad


def cos32(x32):
    """Unity Mathf.Cos: float argument widened to double, cos in double,
    result cast back to float32."""
    return F32(math.cos(float(x32)))


def unity_transform_f32(lat, lng):
    """Replicates FirePointFromJsonViewer.ConvertLatLngToUnity horizontal
    math in float32. Returns metric (x_east, z_north) relative to the domain
    origin, in meters."""
    lat32, lng32 = F32(lat), F32(lng)
    min_lat32, max_lat32 = F32(MIN_LAT), F32(MAX_LAT)
    min_lng32 = F32(MIN_LNG)

    delta_lat = F32(lat32 - min_lat32)
    delta_lng = F32(lng32 - min_lng32)

    lat_mean = F32(F32(min_lat32 + max_lat32) / F32(2.0))
    lat_rad = F32(DEG2RAD_F32 * lat_mean)

    m_per_deg_lat = F32(F32(F32(F32(111132.92) - F32(F32(559.82) * cos32(F32(2) * lat_rad)))
                        + F32(F32(1.175) * cos32(F32(4) * lat_rad)))
                        - F32(F32(0.0023) * cos32(F32(6) * lat_rad)))
    m_per_deg_lon = F32(F32(F32(F32(111412.84) * cos32(lat_rad))
                        - F32(F32(93.5) * cos32(F32(3) * lat_rad)))
                        + F32(F32(0.118) * cos32(F32(5) * lat_rad)))

    scale = F32(REAL_WORLD_SCALE)
    x_units = F32(F32(delta_lng * m_per_deg_lon) / scale)
    z_units = F32(F32(delta_lat * m_per_deg_lat) / scale)
    return float(x_units) * REAL_WORLD_SCALE, float(z_units) * REAL_WORLD_SCALE


def linearized_transform_f64(lat, lng):
    """Same formula evaluated in double precision (isolates the series /
    fixed-mean-latitude linearization error from float32 quantization)."""
    lat_mean = (MIN_LAT + MAX_LAT) / 2.0
    lat_rad = math.radians(lat_mean)
    m_per_deg_lat = (111132.92 - 559.82 * math.cos(2 * lat_rad)
                     + 1.175 * math.cos(4 * lat_rad)
                     - 0.0023 * math.cos(6 * lat_rad))
    m_per_deg_lon = (111412.84 * math.cos(lat_rad)
                     - 93.5 * math.cos(3 * lat_rad)
                     + 0.118 * math.cos(5 * lat_rad))
    return (lng - MIN_LNG) * m_per_deg_lon, (lat - MIN_LAT) * m_per_deg_lat


def reference_east_north(lat, lng):
    """Double-precision local east/north of (lat, lng) relative to the domain
    origin, from the WGS84 geodesic azimuth/distance (azimuthal equidistant
    decomposition; sub-mm ambiguity at this domain size)."""
    az, _, dist = GEOD.inv(MIN_LNG, MIN_LAT, lng, lat)
    az_rad = math.radians(az)
    return dist * math.sin(az_rad), dist * math.cos(az_rad)


def iter_vertices(path):
    with open(path, encoding="utf-8") as f:
        root = json.load(f)
    for rec_id, rec in root.items():
        poly = rec.get("polygon") or []
        for v, vert in enumerate(poly):
            yield rec_id, v, float(vert["lat"]), float(vert["long"])


def stats(errors):
    a = np.asarray(errors)
    return dict(n=len(a), mean=a.mean(), rmse=math.sqrt((a ** 2).mean()),
                median=np.median(a), p95=np.percentile(a, 95), max=a.max())


def fmt(s):
    return (f"n={s['n']}  mean={s['mean']:.3f} m  RMSE={s['rmse']:.3f} m  "
            f"median={s['median']:.3f} m  P95={s['p95']:.3f} m  max={s['max']:.3f} m")


def run_dataset(name, json_path, out_csv, first_vertex_only):
    rows, err32, err64 = [], [], []
    for rec_id, v, lat, lng in iter_vertices(json_path):
        if first_vertex_only and v > 0:
            continue
        x32, z32 = unity_transform_f32(lat, lng)
        x64, z64 = linearized_transform_f64(lat, lng)
        east, north = reference_east_north(lat, lng)
        d32 = math.hypot(x32 - east, z32 - north)
        d64 = math.hypot(x64 - east, z64 - north)
        err32.append(d32)
        err64.append(d64)
        rows.append((rec_id, v, repr(lat), repr(lng),
                     f"{x32:.6f}", f"{z32:.6f}", f"{east:.6f}", f"{north:.6f}",
                     f"{d32:.6f}", f"{d64:.6f}"))

    with open(out_csv, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["id", "vertex", "lat", "lng", "x_impl_m", "z_impl_m",
                    "east_ref_m", "north_ref_m", "displacement_m",
                    "displacement_float64_m"])
        w.writerows(rows)

    s32, s64 = stats(err32), stats(err64)
    print(f"\n{name}")
    print(f"  implementation (float32) : {fmt(s32)}")
    print(f"  same formula in float64  : {fmt(s64)}")
    print(f"  per-point errors written to {out_csv}")
    return s32, s64


def verify_unity_csv(path):
    """Compare a CSV exported from the Unity Editor against the replicated
    float32 transform; reports the maximum absolute coordinate difference."""
    max_diff = 0.0
    n = 0
    with open(path, newline="", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            x32, z32 = unity_transform_f32(float(row["lat"]), float(row["lng"]))
            max_diff = max(max_diff, abs(x32 - float(row["x_m"])),
                           abs(z32 - float(row["z_m"])))
            n += 1
    print(f"\nUnity export verification ({n} rows): "
          f"max |replicated - exported| = {max_diff:.9f} m")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--unity-csv", help="CSV exported from the Unity Editor "
                    "to verify replication equivalence")
    args = ap.parse_args()

    print(f"Domain origin: ({MIN_LAT}, {MIN_LNG}); scale {REAL_WORLD_SCALE}")
    run_dataset("Ignition points (fire_burn_start.json)",
                os.path.join(JSONS, "fire_burn_start.json"),
                os.path.join(HERE, "spatial_errors_ignition.csv"),
                first_vertex_only=True)
    run_dataset("Polygon vertices (polygons_converted.json)",
                os.path.join(JSONS, "polygons_converted.json"),
                os.path.join(HERE, "spatial_errors_polygons.csv"),
                first_vertex_only=False)

    if args.unity_csv:
        verify_unity_csv(args.unity_csv)


if __name__ == "__main__":
    main()
