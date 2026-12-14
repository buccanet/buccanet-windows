# Buccanet for Windows

The native Windows app in WinUI 3 and C#. The Rust core is built from `vendor/buccanet` with C# bindings, and the device keys are sealed with DPAPI.

## Build

On Windows, with Rust (`x86_64-pc-windows-msvc`) and the .NET 9 SDK:

```
git submodule update --init
./build-core.ps1
dotnet test Buccanet.Windows.Tests -p:Platform=x64   # rules, and the session against a relay on 8758
msbuild Buccanet.Windows -restore -p:Configuration=Release -p:Platform=x64
```

The `windows` workflow does the same on a GitHub runner, with a relay built from `buccanet-relay` that seals its keys under a `RELAY_KEYS_SECRET` the job draws, and with `LIMITS_SCALE=200` for the tests. The core and the relay are public, so the job checks them out with its own token and needs no secret.

Away from Windows, `tools/typecheck/check.sh` type checks its C# against the WinUI and Windows SDK references, checks its XAML, and runs the rule tests (see `tools/typecheck/README.md`). The Windows build and the app's tests run in the workflow.

## License

Copyright 2026 Ilan Ohayon. Licensed under the GNU Affero General Public License 3.0 ([LICENSE](LICENSE)).
