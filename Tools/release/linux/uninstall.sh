#!/usr/bin/env bash
# Removes Ridgeline Jam installed by install.sh. Best times and ghosts stay in ~/.config/unity3d.
data="${XDG_DATA_HOME:-$HOME/.local/share}"
rm -rf "$data/ridgeline-jam"
rm -f "$data/applications/ridgeline-jam.desktop" "$data/icons/hicolor/256x256/apps/ridgeline-jam.png" "$HOME/.local/bin/ridgeline-jam"
echo "Ridgeline Jam removed."
