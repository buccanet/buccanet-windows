# Type checks away from Windows

WinUI 3 builds only on Windows, in the `windows` workflow. On macOS or Linux, `./check.sh` catches most mistakes
before a push:

1. It builds the core from `vendor/buccanet` and generates the C# bindings into `.tmp/generated` (again with `--core`).
2. It compiles the app's C# against the WinUI and Windows SDK reference assemblies, with stand ins for what the XAML
   compiler generates (named elements, `InitializeComponent`) and a check that every event handler the XAML names exists.
3. It checks every XAML element, attribute, attached property, enum value, resource key and `x:Uid` against the WinUI
   metadata, its `generic.xaml` and the English string catalogue.
4. It compiles the UI tests, which run only on Windows.
5. It runs the unit tests of `Rules/` and of the message window.

It needs Rust, `uniffi-bindgen-cs` and Python 3; it installs the .NET 9 SDK into `.tmp/dotnet` when missing.
