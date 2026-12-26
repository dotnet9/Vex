#!/usr/bin/env bash
set -euo pipefail
source "$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/package_macos.sh"

fixture_root="$(mktemp -d "${CODEWF_TEST_TMP:-${TMPDIR:-/tmp}}/vex-macos-test-XXXXXX")"
[[ "$fixture_root" == */vex-macos-test-* ]] || die "Unexpected test directory."
FAKE_PUBLISH="$SCRIPT_ROOT/temp_files/publish/osx-x64"
trap 'rm -rf "$fixture_root" "$SCRIPT_ROOT/temp_files/publish" "$SCRIPT_ROOT/temp_files/packages"' EXIT
mkdir -p "$FAKE_PUBLISH/cli" "$FAKE_PUBLISH/i18n" "$FAKE_PUBLISH/fixture.dSYM/Contents"
printf '#!/bin/sh\nexit 0\n' >"$FAKE_PUBLISH/Vex"
chmod +x "$FAKE_PUBLISH/Vex"
printf '#!/bin/sh\nexit 0\n' >"$FAKE_PUBLISH/cli/vex"
chmod +x "$FAKE_PUBLISH/cli/vex"
printf '{}' >"$FAKE_PUBLISH/i18n/Vex_zh-CN.json"
printf 'symbols' >"$FAKE_PUBLISH/fixture.dSYM/Contents/data"
printf 'symbols' >"$FAKE_PUBLISH/fixture.pdb"
for project in Vex.Core Vex.Git; do
  for culture in zh-CN zh-Hant en-US ja-JP; do
    printf '{}' >"$FAKE_PUBLISH/i18n/${project}_${culture}.json"
  done
done

dotnet() {
  local project="" output=""
  while [[ $# -gt 0 ]]; do
    case "$1" in
      -o) output="$2"; shift 2 ;;
      *) shift ;;
    esac
  done
  [[ -n "$output" ]] || { echo "dotnet stub expects -o" >&2; return 1; }
  mkdir -p "$output"
  printf '#!/bin/sh\nexit 0\n' >"$output/Vex"
  printf '#!/bin/sh\nexit 0\n' >"$output/cli/vex"
  cp -R "$FAKE_PUBLISH/i18n" "$output/i18n"
  printf 'symbols' >"$output/fixture.pdb"
  cp -R "$FAKE_PUBLISH/fixture.dSYM" "$output/fixture.dSYM"
}
shasum() { sha256sum "${!#}"; }
zip() { :; }
codewf_create_branded_dmg() {
  [[ "${simulate_failure:-0}" == "0" ]] || return 28
  local stage="" name="" output="" volume=""
  local a
  while [[ $# -gt 0 ]]; do
    case "$1" in
      *) if [ -z "$stage" ]; then stage="$1"; elif [ -z "$name" ]; then name="$1"; elif [ -z "$output" ]; then output="$1"; else volume="$1"; fi ;;
    esac
    shift
  done
  [[ -d "$stage/$name.app" ]] || { echo "stage missing app bundle" >&2; return 3; }
  printf 'fixture dmg' >"$output"
  echo "DMG fixture created at $output"
}
ln() { printf '/Applications' >"${!#}"; }

app_dir="$(create_app_bundle osx-x64 1.5.5)"
[[ -f "$app_dir/Contents/MacOS/Vex" ]] || die "Executable missing."
[[ -f "$app_dir/Contents/Info.plist" ]] || die "Info.plist missing."
[[ -x "$app_dir/Contents/MacOS/cli/vex" ]] || die "CLI output missing from bundle."
[[ ! -e "$app_dir/Contents/MacOS/fixture.pdb" ]] || die "Debug symbols entered the bundle."
[[ ! -e "$app_dir/Contents/MacOS/fixture.dSYM" ]] || die "Debug directory entered the bundle."
[[ -f "$FAKE_PUBLISH/fixture.pdb" ]] || die "Source symbols must be retained."
[[ -f "$app_dir/../Applications" ]] || die "Applications shortcut missing."


simulate_failure=1
if (package_rid osx-x64 1.5.5) >"$fixture_root/failure.log" 2>&1; then
  die "A failed DMG command reported success."
fi
if grep -q 'DMG fixture created' "$fixture_root/failure.log"; then
  die "A failed DMG command printed a success message."
fi
rm -f "$SCRIPT_ROOT/temp_files/packages/Vex-1.5.5-osx-x64.dmg.sha256"
echo "PASS: publish stubbing, app staging, debug symbol exclusion, Applications link and DMG failure propagation."
