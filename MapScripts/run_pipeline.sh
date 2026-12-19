#!/usr/bin/env bash
# Full map rebuild into a work folder, then a staged Unity export (never straight into Namche/).
# usage: run_pipeline.sh [W] [first step] [last step]     e.g.  run_pipeline.sh ~/.cache/namche-work 06b 07
# Steps: 01 02 03 04 05 05b 06 06b 07 08 11 14 (the render steps 09, 10, 12 and 13 are skipped).
# Needs python3 with numpy + OpenImageIO, and blender on PATH. Peak memory: about 4.3 GB for 03 and 04, 6.8 GB for 07.
# The DEM must already be in $W/dem/N27E086.hgt.gz:
#   curl -o "$W/dem/N27E086.hgt.gz" https://s3.amazonaws.com/elevation-tiles-prod/skadi/N27/N27E086.hgt.gz
# Afterwards: python3 25_merge_check.py "$W" <path to Namche>
set -euo pipefail
W=$(realpath -m "${1:-$HOME/.cache/namche-work}")
FROM=${2:-01}
TO=${3:-14}
S=$(dirname "$(realpath "$0")")
export NAMCHE_TOP="$W/top"            # 11 writes $NAMCHE_TOP/NamcheMap/UE5, 14 reads it from there
export NAMCHE_OUT="$W/unity_out"      # 14 writes the Unity package here
mkdir -p "$W/w" "$W/tex" "$W/dem" "$NAMCHE_TOP/NamcheMap/UE5" "$NAMCHE_OUT"
[[ -f "$W/dem/N27E086.hgt.gz" ]] || { echo "missing $W/dem/N27E086.hgt.gz (see header)"; exit 1; }

py() { python3 "$S/$1" "${@:2}"; }
bl() { blender -b --factory-startup -noaudio --python "$S/$1" -- "${@:2}"; }

before() { [[ $1 != "$2" && $(printf '%s\n' "$1" "$2" | sort -V | head -1) == "$1" ]]; }
dl() { py 01_download_polyhaven.py "$W/ph" | tee /dev/stderr | grep -q "failed: \[\]"; }      # fails if any file failed

run() {    # run <step> <command...>: only steps from $FROM to $TO, logs to $W/log_<step>.txt
    local step=$1; shift
    if before "$step" "$FROM" || before "$TO" "$step"; then return; fi
    echo "== $step  $(date +%T)"
    local t=$SECONDS
    "$@" > "$W/log_$step.txt" 2>&1 || { echo "step $step failed, see $W/log_$step.txt"; tail -20 "$W/log_$step.txt"; exit 1; }
    echo "   done in $((SECONDS - t)) s"
}

run 01  dl
run 02  py 02_rivers.py "$W"
run 03  py 03_terrain.py "$W"
run 04  py 04_layout.py "$W"
run 05  bl 05_assets.py "$W"
run 05b py 05b_terrain_textures.py "$W"
run 06  bl 06_buildings.py "$W"
run 06b bl 06b_landmarks.py "$W"
run 07  py 07_scatter.py "$W"
run 08  bl 08_water.py "$W"
run 11  bash -c "blender -b --factory-startup -noaudio --python '$S/11_export_ue.py' -- tex '$W' && blender -b --factory-startup -noaudio --python '$S/11_export_ue.py' -- mesh '$W'"
run 14  bl 14_export_unity.py all "$W"
echo "staged Unity package: $NAMCHE_OUT"
