#!/usr/bin/env bash
set -euo pipefail

APP_NAME="维刻 Vex"
SCRIPT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

die() { echo "Error: $*" >&2; exit 1; }

require_tool() {
  command -v "$1" >/dev/null 2>&1 || die "Missing tool: $1"
}

publish_app() {
  local rid="$1" output="$2"
  echo "==> publish $rid (NativeAOT)" >&2
  mkdir -p "$output" "$output/cli"
  dotnet publish "$SCRIPT_ROOT/src/Vex/Vex.csproj" -c Release -r "$rid" -p:PublishAot=true -o "$output"
  dotnet publish "$SCRIPT_ROOT/src/Vex.Console/Vex.Console.csproj" -c Release -r "$rid" -p:PublishAot=true -p:IlcSingleThreaded=true -o "$output/cli"
  [[ -x "$output/Vex" ]] || die "Missing publish output: $output/Vex"
  [[ -x "$output/cli/vex" ]] || die "Missing CLI output: $output/cli/vex"
}

create_app_bundle() {
  local rid="$1" version="$2"
  local publish_root="$SCRIPT_ROOT/temp_files/publish/$rid"
  local output_directory="$SCRIPT_ROOT/temp_files/packages"
  local stage_root="$output_directory/dmg-$rid"
  local app_root="$stage_root/$APP_NAME.app"

  echo "==> stage $APP_NAME.app" >&2
  rm -rf "$stage_root"
  mkdir -p "$app_root/Contents/MacOS" "$app_root/Contents/Resources"
  cp -R "$publish_root/." "$app_root/Contents/MacOS/"
  find "$app_root" -name '*.dSYM' -prune -exec rm -rf {} + 2>/dev/null || true
  find "$app_root" -name '*.pdb' -delete 2>/dev/null || true
  cat > "$app_root/Contents/Info.plist" <<PLIST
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
  echo "$app_root"
}

create_dmg() {
  local rid="$1" version="$2" app_dir="$3"
  local output_directory="$SCRIPT_ROOT/temp_files/packages"
  local stage_root="$(cd "$app_dir/.." && pwd)"
  local dmg_output="$output_directory/Vex-$version-$rid.dmg"

  echo "==> branded dmg" >&2
  declare -F codewf_create_branded_dmg >/dev/null || source "$SCRIPT_ROOT/scripts/installer/macos/create-branded-dmg.sh"
  if ! codewf_create_branded_dmg "$stage_root" "$APP_NAME" "$dmg_output" "$APP_NAME"; then
    die "branded dmg creation failed"
  fi

  echo "==> sha256" >&2
  shasum -a 256 "$dmg_output" > "$dmg_output.sha256"
  cat "$dmg_output.sha256" >&2
  rm -rf "$stage_root"
  echo "$dmg_output"
}

create_zip() {
  local rid="$1" version="$2"
  local publish_root="$SCRIPT_ROOT/temp_files/publish/$rid"
  local output_directory="$SCRIPT_ROOT/temp_files/packages"
  local zip_output="$output_directory/Vex-$version-$rid.zip"

  echo "==> portable zip" >&2
  rm -f "$zip_output"
  (cd "$publish_root" && zip -q -r "$zip_output" .)
  shasum -a 256 "$zip_output" > "$zip_output.sha256"
  cat "$zip_output.sha256" >&2
}

package_rid() {
  local rid="${1:-}"
  local version="${2:-}"
  case "$rid" in
    osx-x64|osx-arm64) ;;
    *) die "Usage: package_macos.sh <osx-x64|osx-arm64> [version]" ;;
  esac
  if [[ -z "$version" ]]; then
    version="$(python3 - "$SCRIPT_ROOT/Directory.Build.props" <<'PY'
import re, sys
text = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r"<Version>([^<]+)</Version>", text)
print(match.group(1) if match else "0.0.0")
PY
)"
  fi
  for tool in dotnet shasum zip; do
    require_tool "$tool"
  done

  local publish_root="$SCRIPT_ROOT/temp_files/publish/$rid"
  publish_app "$rid" "$publish_root"
  local app_dir
  app_dir="$(create_app_bundle "$rid" "$version")"
  create_dmg "$rid" "$version" "$app_dir" >/dev/null
  create_zip "$rid" "$version"
  echo "==> done: $SCRIPT_ROOT/temp_files/packages/Vex-$version-$rid.dmg" >&2
}

if [[ "${BASH_SOURCE[0]}" == "${0}" ]]; then
  package_rid "$@"
fi
