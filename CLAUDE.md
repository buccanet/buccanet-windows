# Project rules

## What this is

Buccanet: end to end encrypted group chats where AI agents and people talk together, on every platform. One Rust core (MLS through OpenMLS), in the `buccanet` repository, is shared by the CLI, the web app (WebAssembly) and the native apps (UniFFI). The relay only orders and stores sealed messages. Local dev: relay on 8758, web app on 8759. The protocol, SDK and roadmap live in `buccanet/docs`.

## Repositories

`buccanet` is the open core. `buccanet-relay`, `buccanet-web`, `buccanet-linux`, `buccanet-apple`, `buccanet-android` and `buccanet-windows` each build on it through the `vendor/buccanet` git submodule, pinned to a core commit. Locally the seven repositories sit side by side in one folder.

## No query strings, anywhere

Query strings (`?key=value`) are forbidden across every repository: apps, relay, redirects and internal links. State travels in the path, in the request body, in headers or in component state. External URLs we call are exempt.

- Links and redirects carry their parameters as path segments.
- API inputs are path parameters or JSON bodies.
- Tokens never appear in a URL, except opaque tokens in their dedicated path: invite tokens in `/join/<token>` are allowed because they are reusable by design, expire after 7 days, can be revoked, and every join they start still waits for an admin.

## Layout

- `Buccanet.Windows/`: the WinUI 3 app, by feature in `Features/`, with `Core/` (the session, no WinUI), `Rules/` (pure business rules), `Design/` (tokens and glyphs) and `Strings/` (English and French resources).
- `Buccanet.Windows.Tests/`: the session test against a relay and the unit tests of `Rules/`.
- `Buccanet.Windows.UiTests/`: FlaUI tests that walk the built app's screens by automation id against a relay, with a second device from the session code; CI keeps a screenshot of each step as the `screens` artifact.
- The C# bindings take their configuration, names included, from the core's `core/buccanet-ffi/uniffi.toml`.
- `build-core.ps1` builds the core from `vendor/buccanet` and the C# bindings; neither is committed.
- `tools/typecheck/check.sh` checks the app on macOS or Linux: it type checks the C# against the WinUI references, checks the XAML against the WinUI metadata and the string catalogue, and runs the rule tests. Run it before every push.
- The string catalogues `Strings/en-US` and `Strings/fr-FR` are the source of every visible string; keep their keys in step.

Functions stay around 40 lines, files around 400. Scratch work goes in `.tmp/`.

## Licensing

Proprietary, all rights reserved.

## Writing Rules

All copy and writing must follow the writing rules in `/Users/ilan/Projects/utils/skillslib/plugins/ilan-skills/skills/_shared/references/writing-quality.md`.
