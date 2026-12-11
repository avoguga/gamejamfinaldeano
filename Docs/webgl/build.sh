#!/bin/bash
# Build WebGL do LEVANTA, BOI! numa COPIA do projeto (scratchpad/webgl/proj), pela fila do unity.lock (hold longo autorizado: 40 min).
# uso: build.sh [--no-lock-copy-library]
S="C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad"
W="$S/webgl"; LK="$S/locks"; LOCK="$LK/unity.lock"; FILA="$LK/fila_unity.txt"
REAL="C:/Users/User/Documents/MANGO - Projetos e documentos/LevantaBoi-Unity"
PROJ="$W/proj"; OUT="$REAL/Builds/WebGL"
UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Unity.exe"
ME=webgl

first() { grep -v '^\s*$' "$FILA" 2>/dev/null | head -1 | awk '{print $1}'; }
grep -q "^$ME " "$FILA" 2>/dev/null || echo "$ME $(date -Iseconds)" >> "$FILA"
echo "na fila: $(cat "$FILA" | tr '\n' '|')"
while :; do
  if [ "$(first)" = "$ME" ] && [ ! -f "$LOCK" ]; then
    if ( set -o noclobber; echo "webgl LONG BUILD $(date -Iseconds) (ate 40 min, autorizado pelo team-lead)" > "$LOCK" ) 2>/dev/null; then break; fi
  fi
  sleep 15
done
grep -v "^$ME " "$FILA" > "$FILA.tmp"; mv "$FILA.tmp" "$FILA"
T0=$(date +%s); echo "LOCK pego $(date +%T)"
release() { rm -f "$LOCK"; echo "LOCK solto $(date +%T) ($(( $(date +%s) - T0 )) s)"; }
trap release EXIT

# 1) copia (sem os 14 stems grandes; a copia usa os premix de Audio/Web)
BIG=$(python -c "import json;print(' '.join('MUS_'+s['id']+'.wav MUS_'+s['id']+'.wav.meta' for s in json.load(open(r'$REAL/Assets/_Project/Audio/song.json',encoding='utf-8'))['stems']))")
WREAL=$(cygpath -w "$REAL"); WPROJ=$(cygpath -w "$PROJ")
robocopy "$WREAL\\Assets" "$WPROJ\\Assets" //MIR //NFL //NDL //NJH //NJS //NP //R:1 //W:1 //XF $BIG > "$W/robocopy.log"; echo "robocopy Assets rc=$?"
robocopy "$WREAL\\Packages" "$WPROJ\\Packages" //MIR //NFL //NDL //NJH //NJS //NP > /dev/null; echo "robocopy Packages rc=$?"
robocopy "$WREAL\\ProjectSettings" "$WPROJ\\ProjectSettings" //MIR //NFL //NDL //NJH //NJS //NP > /dev/null; echo "robocopy ProjectSettings rc=$?"
if [ ! -d "$PROJ/Library" ]; then
  robocopy "$WREAL\\Library" "$WPROJ\\Library" //E //NFL //NDL //NJH //NJS //NP //XD Bee PlayerDataCache Temp > /dev/null; echo "robocopy Library rc=$?"
fi
cp -r "$W/overlay/." "$PROJ/"
python "$W/patch_conductor.py" "$PROJ/Assets/_Project/Scripts/Rhythm/Audio/SongConductor.cs"
echo "copia pronta em $(( $(date +%s) - T0 )) s"

# 2) build (corta em 38 min)
timeout 2280 "$UNITY" -batchmode -quit -nographics -buildTarget WebGL -projectPath "$PROJ" -executeMethod LevantaBoi.EditorTools.BuildWeb.Build -lbwebout "$OUT" -logFile "$W/build.log"
RC=$?; echo "Unity rc=$RC em $(( $(date +%s) - T0 )) s"
grep -a "\[BuildWeb\]\|error CS\|Build Finished\|Exception" "$W/build.log" | head -60
exit $RC
