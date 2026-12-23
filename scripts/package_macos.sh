#!/usr/bin/env bash
set -euo pipefail

rid="${1:-}"
version="${2:-}"
case "$rid" in
  osx-x64|osx-arm64) ;;
  *) echo "Usage: package_macos.sh <osx-x64|osx-arm64> [version]" >&2
     exit 2 ;;
esac

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ -z "$version" ]]; then
  version="$(/usr/bin/python3 - <<'PY'
import re
from pathlib import Path
text = Path("Directory.Build.props").read_text(encoding="utf-8")
match = re.search(r"<Version>([^<]+)</Version>", text)
print(match.group(1) if match else "0.0.0")
PY
)"
fi
publish_root="$repository_root/temp_files/publish/$rid"
output_directory="$repository_root/temp_files/packages"
stage_root="$output_directory/dmg-$rid"
app_name="维刻 Vex"
dmg_output="$output_directory/Vex-$version-$rid.dmg"

for tool in dotnet hdiutil shasum zip; do
  command -v "$tool" >/dev/null 2>&1 || { echo "Missing tool: $tool" >&2; exit 2; }
done

echo "==> publish $rid (NativeAOT)"
mkdir -p "$publish_root" "$output_directory"
dotnet publish "$repository_root/src/Vex/Vex.csproj" -c Release -r "$rid" -p:PublishAot=true -o "$publish_root"
dotnet publish "$repository_root/src/Vex.Console/Vex.Console.csproj" -c Release -r "$rid" -p:PublishAot=true -p:IlcSingleThreaded=true -o "$publish_root/cli"
[[ -x "$publish_root/Vex" ]] || { echo "Missing publish output: $publish_root/Vex" >&2; exit 2; }
[[ -x "$publish_root/cli/vex" ]] || { echo "Missing CLI output: $publish_root/cli/vex" >&2; exit 2; }

echo "==> stage $app_name.app"
rm -rf "$stage_root"
mkdir -p "$stage_root/$app_name.app/Contents/MacOS" "$stage_root/$app_name.app/Contents/Resources"
cp -R "$publish_root/." "$stage_root/$app_name.app/Contents/MacOS/"
cat > "$stage_root/$app_name.app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>Vex</string>
    <key>CFBundleDisplayName</key><string>维刻 Vex</string>
    <key>CFBundleIdentifier</key><string>com.dotnet9.vex</string>
    <key>CFBundleVersion</key><string>$version</string>
    <key>CFBundleShortVersionString</key><string>$version</string>
    <key>CFBundleExecutable</key><string>Vex</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>LSMinimumSystemVersion</key><string>11.0</string>
</dict>
</plist>
PLIST
ln -s /Applications "$stage_root/Applications"

echo "==> branded dmg"
source "$repository_root/scripts/installer/macos/create-branded-dmg.sh"
codewf_create_branded_dmg "$stage_root" "$app_name" "$dmg_output" "$app_name"

echo "==> sha256"
shasum -a 256 "$dmg_output" > "$dmg_output.sha256"
cat "$dmg_output.sha256"

echo "==> portable zip"
zip_output="$output_directory/Vex-$version-$rid.zip"
rm -f "$zip_output"
(cd "$publish_root" && zip -q -r "$zip_output" .)
shasum -a 256 "$zip_output" > "$zip_output.sha256"
cat "$zip_output.sha256"

echo "==> done: $dmg_output"
