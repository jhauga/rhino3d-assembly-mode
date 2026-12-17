using Rhino.PlugIns;
using System.Runtime.InteropServices;

// The version, title, product, description, company and copyright come from the
// project file; the SDK generates those attributes. This file holds only what the
// SDK does not generate.

// Shown in Rhino under Options > Plug-ins > AssemblyMode > Details.
[assembly: PlugInDescription(DescriptionType.Organization, "John Haugabook")]
[assembly: PlugInDescription(DescriptionType.Email, "johnhaugabook@gmail.com")]

// Manifest resource name of the embedded plug-in icon:
// <RootNamespace>.<FolderPath>.<file> per the EmbeddedResource item in the .csproj.
[assembly: PlugInDescription(DescriptionType.Icon, "AssemblyMode.Resources.AssemblyMode.ico")]

[assembly: ComVisible(false)]

// ===========================================================================
// THIS GUID IS THE PLUG-IN ID. Minted once for this plug-in; never change it
// and never copy it into another project. Rhino would treat a build with a
// different id as a different plug-in.
// ===========================================================================
[assembly: Guid("ff590958-8e79-45b4-b60a-96d50cf6e324")]
