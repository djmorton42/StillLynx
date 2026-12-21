# StillLynx

Makes a finish image of a FinishLynx race with its own overlays: a vertical line at each skater's finish time, labelled with the lane and the time. See [architecture.md](architecture.md) for the design and [packaging/README.txt](packaging/README.txt) for the operators.

- `./run.sh`: build and run.
- `./test.sh`: run the tests.
- `./build.sh [version]`: build the Windows and macOS packages in `dist/`.
- A release: GitHub > Actions > Build and Release > Run workflow, with major, minor or patch. It tags the next version and attaches both packages to the release.

Needs the .NET 10 SDK. Runs on Windows 10 and 11 and on macOS (Apple Silicon).
