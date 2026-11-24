# Builds the Rust core from vendor/buccanet for Windows and generates the C# bindings.
# Output is rebuilt, never committed.
$ErrorActionPreference = "Stop"
$App = $PSScriptRoot
$Core = Join-Path $App "vendor/buccanet"
$Built = if ($env:CARGO_TARGET_DIR) { $env:CARGO_TARGET_DIR } else { Join-Path $Core "target" }
$Dll = Join-Path $Built "x86_64-pc-windows-msvc/release/buccanet_ffi.dll"
$Generated = Join-Path $App "Buccanet.Windows/Generated"
Push-Location $Core
try {
    cargo build -p buccanet-ffi --release --target x86_64-pc-windows-msvc
} finally {
    Pop-Location
}
cargo install --locked uniffi-bindgen-cs --git https://github.com/NordSecurity/uniffi-bindgen-cs --tag v0.12.0+v0.32.0
New-Item -ItemType Directory -Force $Generated | Out-Null
uniffi-bindgen-cs --library $Dll --config (Join-Path $Core "core/buccanet-ffi/uniffi.toml") --out-dir $Generated
Copy-Item $Dll (Join-Path $App "Buccanet.Windows/buccanet_ffi.dll")
Write-Host "built the Windows core and C# bindings"
