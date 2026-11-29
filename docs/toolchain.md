# Initial toolchain notes

This page records the environment used for the first inspection. For current build and test commands, see the [developer guide](development.md).

## Existing tools and project-local pins

| Tool | Version or selection | Use |
| --- | --- | --- |
| Git | 2.55.0.windows.2 | Local repository and `git diff --no-index`. |
| GitHub CLI | 2.96.0 | Public repository and release API reads worked. No credentials are stored here. |
| PowerShell | 7.6.10; Windows PowerShell 5.1 also present | Use PowerShell 7 for the scripts. |
| Python | 3.13.4; a 3.12 installation also detected | Optional binary/format experiments. No Python project dependencies. |
| Visual Studio / MSBuild | VS 2022 Build Tools, MSBuild 17.14.51.32402; VS 2022 and VS 2026 Community also present | No additional system-level Build Tools install. Modern project uses SDK MSBuild. |
| .NET Framework | CLR v4 Full registry Release 533509; system reference sets with `mscorlib.dll` include v4.7.1, v4.7.2 and v4.8 | The v4.0 directory alone was not a complete full-profile targeting pack. |
| System .NET SDKs | 8.0.428, 9.0.317, 9.0.321 | Left installed. Per [Microsoft's lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), 8 and 9 ended support in November 2026. |
| Project-local .NET SDK | 10.0.404 x64, .NET 10 LTS | `global.json` pins the version. Microsoft's [official release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json) supplies the ZIP SHA-512. This SDK builds the inspection tool, not the game plugin. |
| dnSpyEx | [6.6.0 .NET Framework ZIP](https://github.com/dnSpyEx/dnSpy/releases/tag/v6.6.0) | Portable package includes an x86 debugger and uses the installed Framework runtime. |
| ILSpy desktop | [11.2 self-contained Windows x64 ZIP](https://github.com/icsharpcode/ILSpy/releases/tag/v11.2) | No system Windows Desktop Runtime installation needed. |
| ILSpy CLI | [10.1.1.8388](https://www.nuget.org/packages/ilspycmd/10.1.1.8388) | This package targets .NET 10. Manifests restore from nuget.org. The existing global 8.2.0.7535 is not used by the project scripts. |
| .NET Framework 4.0 reference assemblies | [Microsoft NuGet package 1.0.3](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies.net40/1.0.3) | Project-local reference pack for the x86 synthetic probe. No new Framework runtime installed. |

`scripts/setup.ps1` checks official SHA-256 digests for both GUI ZIPs and the official SDK SHA-512 before extraction. It leaves tools, tool restore state and NuGet packages under `.local/`. The script does not change machine PATH or install system workloads. `scripts/local-tools.ps1` selects the local SDK in the current PowerShell process. The optional GUI check uses local settings files.

## Verification

`pwsh -NoProfile -File scripts/verify-environment.ps1 -LaunchGui` builds and runs a synthetic x86 `net40` executable, checks managed and native PE reports, exercises Steam discovery and guarded backup/restore with synthetic files, decompiles the legacy executable with ILSpy CLI, and opens the dnSpyEx x86 and ILSpy desktop windows. This does not test the game's dependencies, debugger attachment, mod loading or save behavior.

## Deferred until game inspection

- Match the loaded plugin to the actual CLR, bitness and dependency graph. If SDK-style tooling needs a specific legacy targeting pack, prefer [Microsoft.NETFramework.ReferenceAssemblies on NuGet](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies) for the required target over installing an obsolete runtime. Windows' CLR v4 Full registry value doesn't tell us what the game was compiled against.
- [Mono.Cecil 0.11.6](https://www.nuget.org/packages/Mono.Cecil/0.11.6) includes `net40` and `netstandard2.0` assets. The current inspector needs neither. Use it offline only if the experiments need semantic IL inspection or a local-copy rewrite.
- [BepInEx 6.0.0-pre.2](https://github.com/BepInEx/BepInEx/releases/tag/v6.0.0-pre.2) has an official x86 `net40` launcher candidate. It is a prerelease, not an installed or tested dependency here. [Lib.Harmony 2.4.3](https://www.nuget.org/packages/Lib.Harmony/2.4.3) and [HarmonyX 2.16.1](https://www.nuget.org/packages/HarmonyX/2.16.1) publish several targets, including `net35` and `net452`, but not `net40`. A nearest framework asset is not proof its dependencies or detours work in an x86 legacy host. Start with the loader's matched dependency set and verify it; don't replace bundled DLLs ad hoc.
- Mono.Cecil, Harmony, HarmonyX and ILSpy publish MIT licensing; BepInEx declares LGPL-2.1 and dnSpyEx GPL-3.0 on their upstream repositories. Treat GUI tools as external development tools and check the exact release licenses and bundled dependencies before any redistribution. No loader, Harmony/Cecil packages or game redistributables were installed by the setup script.
