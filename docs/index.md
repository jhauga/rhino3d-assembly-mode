# Assembly Mode

<img src="logo.svg" alt="Assembly Mode logo" width="240">

A Rhino 8 plugin for assembly modeling: parts become components, mates join their faces, edges and points, and a built-in solver keeps every mate true, from a dockable panel or the command line.

![A base plate with a block seated on it and two pins](images/demo-assembled.png)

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

## What it does

- **Components.** A part becomes a component: a block that the assembly knows about. Make one from selected objects, or place a part file.
- **Mates.** A mate is a rule between two components, such as "these two faces touch" or "this pin sits in that hole". There are nine kinds: Coincident, Concentric, Distance, Angle, Parallel, Perpendicular, Tangent, Insert and Lock.
- **A solver that keeps the rules.** Add a mate and the parts move so that it holds. Move a part with Rhino's own Move, Rotate or gumball and the parts mated to it follow.
- **Dragging.** Drag a component and it moves only the way its mates allow: a pin that can only spin spins.
- **Tools.** See how each component can still move, find parts that overlap, spread the assembly apart to show how it goes together, and list the parts with their quantities.
- **A panel and commands.** Everything is a button in the Assembly Mode panel and also a command you can type or put in a macro. The assembly is saved inside the Rhino model, and every step can be undone.

## Pages

- [Installation](installation.md): what you need, and how to build and load the plugin.
- [Quick start](quick-start.md): build a small assembly of four parts, step by step.
- [Components](components.md): making, placing, grounding and removing components.
- [Mates](mates.md): each kind of mate, what to pick for it, and what it leaves free.
- [Commands](commands.md): every command, its button, its options and its form in a macro.
- [Tools](tools.md): freedom, interference, explode and the bill of materials.
- [Scripting](scripting.md): the object scripts and other plug-ins call.
- [How it works](how-it-works.md): how the assembly is stored and how the solver works.
- [Limitations](limitations.md): what this version does not do.
- [Roadmap](https://github.com/jhauga/rhino3d-assembly-mode/blob/main/TODO.md)
- [Changelog](https://github.com/jhauga/rhino3d-assembly-mode/blob/main/CHANGELOG.md)
