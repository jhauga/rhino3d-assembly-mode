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

## Features

- **Components.** Turn selected objects into a component, or place a part file. A component is a block the assembly knows about.
- **Mates.** Nine kinds of rule between two components: Coincident, Concentric, Distance, Angle, Parallel, Perpendicular, Tangent, Insert and Lock.
- **A built-in solver.** Add a mate and the parts move so that it holds. Move a part with Rhino's own Move, Rotate or gumball and the parts mated to it follow.
- **Dragging.** A dragged component moves only the way its mates allow.
- **Tools.** Remaining freedom, interference, an exploded view and a bill of materials.
- **A panel and 25 commands.** Every button is a command that can also be typed or put in a macro. The assembly is saved in the `.3dm` file and every step can be undone.

![A base plate with a block seated on it and two pins](docs/images/demo-assembled.png)

## Documentation

The full documentation is on the [site](https://jhauga.github.io/rhino3d-assembly-mode/). The same pages are in the `docs` folder:

- [Installation](docs/installation.md): what you need, and how to build and load the plugin.
- [Quick start](docs/quick-start.md): build a small assembly of four parts, step by step.
- [Components](docs/components.md): making, placing, grounding and removing components.
- [Mates](docs/mates.md): each kind of mate, what to pick for it, and what it leaves free.
- [Commands](docs/commands.md): every command, its button, its options and its form in a macro.
- [Tools](docs/tools.md): freedom, interference, explode and the bill of materials.
- [Scripting](docs/scripting.md): the object scripts and other plug-ins call.
- [How it works](docs/how-it-works.md): how the assembly is stored and how the solver works.
- [Limitations](docs/limitations.md): what this version does not do.

The [roadmap](TODO.md) lists what is planned, the [changelog](CHANGELOG.md) what has changed, and [tests/README.md](tests/README.md) how the test suites run.

## License

MIT. See [LICENSE](LICENSE).
