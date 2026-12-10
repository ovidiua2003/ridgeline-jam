#!/usr/bin/env bash
# Installs Ridgeline Jam for the current user (no root needed): game files, menu entry, icon,
# and a "ridgeline-jam" command. Run with:  bash install.sh
set -e
here="$(cd "$(dirname "$0")" && pwd)"
data="${XDG_DATA_HOME:-$HOME/.local/share}"
dest="$data/ridgeline-jam"
apps="$data/applications"
icons="$data/icons/hicolor/256x256/apps"
bin="$HOME/.local/bin"

echo "Installing Ridgeline Jam to $dest"
rm -rf "$dest"
mkdir -p "$dest" "$apps" "$icons" "$bin"
cp -r "$here/game/." "$dest/"
chmod +x "$dest/RidgelineJam.x86_64"
cp "$here/ridgeline-jam.png" "$icons/ridgeline-jam.png"
cp "$here/uninstall.sh" "$dest/uninstall.sh"
chmod +x "$dest/uninstall.sh"

cat > "$bin/ridgeline-jam" <<EOS
#!/usr/bin/env bash
exec "$dest/RidgelineJam.x86_64" "\$@"
EOS
chmod +x "$bin/ridgeline-jam"

cat > "$apps/ridgeline-jam.desktop" <<EOD
[Desktop Entry]
Type=Application
Name=Ridgeline Jam
Comment=Haul the cargo, land it clean
Exec="$dest/RidgelineJam.x86_64"
Path=$dest
Icon=ridgeline-jam
Terminal=false
Categories=Game;ActionGame;
EOD
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$apps" >/dev/null 2>&1 || true

echo "Done. Start Ridgeline Jam from your applications menu, or run: ridgeline-jam"
echo "To remove it later: bash \"$dest/uninstall.sh\""
