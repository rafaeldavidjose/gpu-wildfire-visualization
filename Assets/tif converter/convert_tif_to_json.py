import tifffile
import json
import sys
import os

# Limites geográficos da imagem TIFF
min_lat = 39.041882006208965
max_lat = 39.045150478704464
min_lon = -9.182478423506565
max_lon = -9.18079450441449

if len(sys.argv) < 2:
    print("Usage:")
    print("  python convert_tif_to_json.py <burn_end.tif>                # full conversion")
    print("  python convert_tif_to_json.py <fire_start.json> <burn_end.tif>  # match IDs only")
    sys.exit(1)

# Modo 1: Apenas TIF
if len(sys.argv) == 2:
    tif_path = sys.argv[1]
    json_path = None
else:
    # Modo 2: JSON + TIF
    json_path = sys.argv[1]
    tif_path = sys.argv[2]

tif_name = os.path.splitext(os.path.basename(tif_path))[0]
output_filename = f"fire_{tif_name}.json"

# Carregar IDs do JSON (se fornecido)
valid_ids = set()
if json_path:
    with open(json_path, 'r') as f:
        fire_start_data = json.load(f)
        valid_ids = set(fire_start_data.keys())

# Lê TIF
image = tifffile.imread(tif_path)
height, width = image.shape

data = {}
id_counter = 1

for y in range(height):
    for x in range(width):
        lat = max_lat - (y / (height - 1)) * (max_lat - min_lat)
        lon = min_lon + (x / (width - 1)) * (max_lon - min_lon)

        id_str = str(id_counter)
        if valid_ids and id_str not in valid_ids:
            id_counter += 1
            continue

        total_minutes = int(image[y, x])
        hours = total_minutes // 60
        minutes = abs(total_minutes) % 60
        time_string = f"{hours}H:{minutes}M"

        entry = {
            "time": time_string,
            "polygon": [ { "lat": lat, "long": lon } ]
        }

        data[id_str] = entry
        id_counter += 1

# Guarda JSON
with open(output_filename, 'w') as f:
    json.dump(data, f, indent=2)

print(f"Saved to {output_filename}")