# Buccanet for Windows

The native Windows app in WinUI 3 and C#. The Rust core is built from `vendor/buccanet` with C# bindings, and the device keys are sealed with DPAPI.

## Build

On Windows, with Rust (`x86_64-pc-windows-msvc`) and the .NET 9 SDK:

```
git submodule update --init
./build-core.ps1
dotnet test Buccanet.Windows.Tests -p:Platform=x64   # against a relay on 8758
dotnet build Buccanet.Windows -c Release -p:Platform=x64
```

The `windows` workflow does the same on a GitHub runner, with a relay built from `buccanet-relay`. While the repositories are private it needs the `BUCCANET_READ_TOKEN` secret: a token with read access to `buccanet/buccanet` and `buccanet/buccanet-relay`.

This app has not been built or run yet.

## License

Proprietary. Copyright 2026 Ilan Ohayon. All rights reserved.
