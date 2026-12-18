# Installation

<!-- explain-like-i-am-5 -->

Assembly Mode is a plugin (an add-on that gives Rhino new commands and a new panel). This version is not in Rhino's package manager yet, so you build it from its source once and then load the built file into Rhino. That takes about ten minutes.

## Before you start

You need:

- **Rhino 8 for Windows**, service release 8.20 or later. To see your version, open Rhino's **Help** menu and choose **About Rhinoceros**.
- **The .NET SDK**, version 8 or later. It is the free Microsoft tool that turns the source into the plugin file. Get it from the [.NET download page](https://dotnet.microsoft.com/download).
- **Git**, to download the source. If you do not have Git, use the **Code** button on the repository's page and choose **Download ZIP** instead, then unpack the ZIP file.

Rhino for Mac has not been tried with this version. See [Limitations](limitations.md).

## Download and build

1. Open a terminal: press the Windows key, type `cmd`, and press Enter.
2. Download the source:

   ```shell
   git clone https://github.com/jhauga/rhino3d-assembly-mode.git
   ```

3. Go into the new folder:

   ```shell
   cd rhino3d-assembly-mode
   ```

4. Build the plugin:

   ```shell
   dotnet build src/AssemblyMode/AssemblyMode.csproj -c Release
   ```

   The last lines read `Build succeeded` with `0 Error(s)`. The plugin file is now at `src/AssemblyMode/bin/Release/net8.0/AssemblyMode.rhp`.

## Load it into Rhino

1. Start Rhino 8.
2. Open the folder `src/AssemblyMode/bin/Release/net8.0` in File Explorer.
3. Drag `AssemblyMode.rhp` onto the Rhino window.
4. Type `AssemblyMode` on Rhino's command line and press Enter.

The Assembly Mode panel opens. Its last line reads `Assembly Mode 1.0.0-alpha.0.0.0`.

You only do this once. Rhino remembers the plugin and loads it each time it starts.

![The Assembly Mode panel with a small assembly in it](images/panel.png)

## Open the panel later

Type `AssemblyMode` and press Enter. The command opens the panel and turns assembly mode on for the model you have open.

## Update to a newer version

1. In the terminal, go to the `rhino3d-assembly-mode` folder.
2. Get the newer source:

   ```shell
   git pull
   ```

3. Build it again with the same command as before:

   ```shell
   dotnet build src/AssemblyMode/AssemblyMode.csproj -c Release
   ```

4. Close Rhino if it is open, and start it again.

Rhino keeps the plugin file in use while it runs, so a new build is picked up the next time Rhino starts. You do not need to drag the file in again.

## Remove it

1. In Rhino, type `PlugInManager` and press Enter.
2. Find **AssemblyMode** in the list.
3. Clear its **Enabled** box.
4. Restart Rhino.

Your models are not changed by this. An assembly that was saved in a model stays in the file and is there again when the plugin is loaded.

## If something goes wrong

- **`dotnet` is not recognized.** The .NET SDK is not installed, or the terminal was open while you installed it. Install the SDK, close the terminal, open a new one and build again.
- **The build stops with errors about .NET 8.** An older SDK is installed. Install version 8 or later.
- **Typing `AssemblyMode` says the command is unknown.** The plugin is not loaded. Drag `AssemblyMode.rhp` onto the Rhino window again and read what Rhino's command line says.
- **The panel is tiny or hard to find.** The first time it opens, Rhino may show the panel as a small floating window. Drag its edges to make it larger, or drag its tab next to your other panels. The panel is meant to be at least 220 pixels wide.

Next: the [quick start](quick-start.md).
