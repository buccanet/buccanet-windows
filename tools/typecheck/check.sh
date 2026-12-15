#!/bin/bash
# Checks the Windows app away from Windows: builds the core and its C# bindings, type checks the C# against the
# WinUI and Windows SDK references, checks the XAML against the WinUI metadata, and runs the rule tests.
# Everything it downloads or builds goes to the repository's .tmp folder. See README.md.
set -euo pipefail
APP="$(cd "$(dirname "$0")/../.." && pwd)"
TMP="$APP/.tmp"
mkdir -p "$TMP"
DOTNET="$TMP/dotnet/dotnet"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
if [ ! -x "$DOTNET" ]; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o "$TMP/dotnet-install.sh"
  bash "$TMP/dotnet-install.sh" --channel 9.0 --install-dir "$TMP/dotnet" > /dev/null
fi
if [ "${1:-}" = "--core" ] || [ ! -f "$TMP/generated/buccanet_ffi.cs" ]; then
  (cd "$APP/vendor/buccanet" && CARGO_TARGET_DIR="$TMP/target" cargo build -q -p buccanet-ffi --release \
    && uniffi-bindgen-cs --library "$TMP/target/release/libbuccanet_ffi.dylib" --config core/buccanet-ffi/uniffi.toml --out-dir "$TMP/generated")
fi
python3 "$APP/tools/typecheck/xamlstubs.py" "$APP/Buccanet.Windows" "$TMP/typecheck/XamlStubs.g.cs"
"$DOTNET" msbuild "$APP/tools/typecheck/Check.csproj" -restore -t:Compile -p:Platform=x64 -v:q -nologo -clp:NoSummary -warnaserror:nullable
WINUI="$(ls -d "$HOME"/.nuget/packages/microsoft.windowsappsdk.winui/*/lib/net6.0-windows10.0.17763.0 | tail -1)"
SDKNET="$(ls "$HOME"/.nuget/packages/microsoft.windows.sdk.net.ref/*/lib/net8.0/Microsoft.Windows.SDK.NET.dll | tail -1)"
CHECKED="$(ls "$APP"/tools/typecheck/obj/x64/Debug/*/win-x64/Check.dll | tail -1)"
"$DOTNET" build "$APP/tools/typecheck/xaml/XamlCheck.csproj" -v:q -nologo -clp:NoSummary > /dev/null
"$DOTNET" "$APP/tools/typecheck/xaml/bin/Debug/net9.0/XamlCheck.dll" "$APP/Buccanet.Windows" "$CHECKED" "$WINUI/Microsoft.WinUI.dll" "$SDKNET" \
  "$WINUI/Microsoft.WinUI/Themes/generic.xaml" "$APP/Buccanet.Windows/Strings/en-US/Resources.resw"
"$DOTNET" build "$APP/Buccanet.Windows.UiTests" -p:Platform=x64 -p:EnableWindowsTargeting=true -p:BindingsDir="$TMP/generated" -v:q -nologo -clp:NoSummary
"$DOTNET" test "$APP/tools/typecheck/RulesTests.csproj" -v:q -nologo
