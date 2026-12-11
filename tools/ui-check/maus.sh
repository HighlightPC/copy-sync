#!/bin/bash
cd /tmp/h4; rm -f state.txt snap.req quit.req mouse_*.png; rm -rf /tmp/h5home; mkdir /tmp/h5home
Xvfb :77 -screen 0 2400x1800x24 >/dev/null 2>&1 & XP=$!
export DISPLAY=:77; sleep 1
HOME=/tmp/h5home mono m2.exe >/dev/null 2>&1 & MP=$!
for i in $(seq 1 40); do [ -f state.txt ] && break; sleep 0.5; done; sleep 1
get(){ grep "^$1 " state.txt; }
drag(){ xdotool mousemove $1 $2; sleep 0.3; xdotool mousedown 1; sleep 0.2; for k in 1 2 3 4 5; do xdotool mousemove $(( $1 + ($3-$1)*k/5 )) $(( $2 + ($4-$2)*k/5 )); sleep 0.15; done; xdotool mouseup 1; sleep 1.2; }
echo "vorher:"; cat state.txt
read id x y w h <<<"$(get opt)";  drag $((x+w/2)) $((y+h-4)) $((x+w/2)) $((y+h-4-120)); echo "Optionen Unterkante -120: $h -> $(get opt | cut -d' ' -f5)"
read id x y w h <<<"$(get paths)"; drag $((x+w/2)) $((y+h-4)) $((x+w/2)) $((y+h-4+50)); echo "Quelle/Ziel Unterkante +50: $h -> $(get paths | cut -d' ' -f5)"
read id x y w h <<<"$(get cmd)";   drag $((x+w/2)) $((y+h-4)) $((x+w/2)) $((y+h-4+60)); echo "Befehl Unterkante +60: $h -> $(get cmd | cut -d' ' -f5)"
read id x y w h <<<"$(get paths)"; drag $((x+w-4)) $((y+h/2+20)) $((x+w-4-200)) $((y+h/2+20)); echo "Quelle/Ziel rechter Rand -200: Breite $w -> $(get paths | cut -d' ' -f4)"
read id x y w h <<<"$(get out)";   drag $((x+4)) $((y+h/2)) $((x+4+120)) $((y+h/2)); echo "Ausgabe linker Rand +120: Breite $w -> $(get out | cut -d' ' -f4)"
read id x y w h <<<"$(get mode)";  drag $((x+w-4)) $((y+h-4)) $((x+w-4+60)) $((y+h-4+40)); echo "Modus Ecke +60/+40: $w x $h -> $(get mode | cut -d' ' -f4,5)"
touch snap.req; sleep 1.2
read id x y w h <<<"$(get opt)";  xdotool mousemove $((x+w/2)) $((y+h-4)); sleep 0.3; xdotool click --repeat 2 --delay 80 1; sleep 1.5; echo "Optionen Doppelklick Unterkante: $h -> $(get opt | cut -d' ' -f5)"
# Verschieben an der Titelzeile geht weiter
read id x y w h <<<"$(get cmd)"; read id2 x2 y2 w2 h2 <<<"$(get paths)"; drag $((x+150)) $((y+20)) $((x2+150)) $((y2+10)); echo "Befehl an Titel nach links oben gezogen: x $x -> $(get cmd | cut -d' ' -f2)"
touch snap.req; sleep 1.2; touch quit.req; sleep 1.5; kill $MP $XP 2>/dev/null; ls mouse_*.png
