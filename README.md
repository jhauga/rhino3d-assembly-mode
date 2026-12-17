# Assembly Mode

`Ctrl + click` to [read the docs](https://jhauga.github.io/rhino3d-assembly-mode/).

<img src="assets/logo.svg" alt="Assembly Mode logo" width="240">

A Rhino 8 plugin for assembly modeling: parts become components, mates join their faces, edges and points, and a built-in solver keeps every mate true, from a dockable panel or the command line.

## Getting Started

1. **Download.** Clone the repository:

   ```shell
   git clone https://github.com/jhauga/rhino3d-assembly-mode.git
   cd rhino3d-assembly-mode
   ```

2. **Install.** Install the [.NET SDK](https://dotnet.microsoft.com/download), version 8 or later, and Rhino 8 for Windows, service release 8.20 or later. Then build the plugin:

   ```shell
   dotnet build src/AssemblyMode/AssemblyMode.csproj -c Release
   ```

3. **Run.** Start Rhino 8 and drag `src/AssemblyMode/bin/Release/net8.0/AssemblyMode.rhp` onto the Rhino window.
4. **Check it works.** Type `AssemblyMode` on Rhino's command line and press Enter. The Assembly Mode panel opens, and its last line reads `Assembly Mode 1.0.0-alpha.0.0.0`.

## Documentation

The full documentation is on the [site](https://jhauga.github.io/rhino3d-assembly-mode/).

## License

MIT. See [LICENSE](LICENSE).
