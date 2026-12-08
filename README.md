# OC deck

By [HC4074](https://github.com/HC4074), built with help from Claude (Anthropic). Uses tools, libraries and fonts by
many other people; see [CREDITS.md](CREDITS.md).

**How to use it:** see [GUIDE.md](GUIDE.md) for every screen and button.

<p align="center">
  <img src="screenshots/cpu.png" width="32%" alt="CPU tools and y-cruncher workload">
  <img src="screenshots/gpu.png" width="32%" alt="GPU tools and system info">
  <img src="screenshots/advanced.png" width="32%" alt="Advanced page">
</p>

A small Windows overclocking/stress-test launcher (WPF, .NET Framework 4.x).
It downloads and launches CPU/GPU tools (y-cruncher, TestMem5, OCCT, GPU-Z, MSI Afterburner, …),
shows system info, specs and live temperatures, frees memory, and has an Advanced page
(NVIDIA Profile Inspector, MW4 preset).

## Build

No Visual Studio or SDK needed — it builds with the C# compiler that ships with Windows
(.NET Framework 4.x `csc.exe`, C# 5).

```powershell
.\build.ps1          # -> bin\OC-deck.exe
.\deploy.ps1         # build, then copy to "Desktop\OC deck custom" and launch (optional)
```

Code must stay **C# 5** (no `$"..."`, `?.`, `nameof`, `=>` members, `out var`, tuples).

## Layout

| Path | What |
|---|---|
| `src/part_A_main.cs` | Fields, `Main` (incl. sub-modes like `--sensor-worker`, `--clean-all`), main window XAML, y-cruncher args |
| `src/part_B_tools.cs` | Tool catalogue: CPU/GPU lists, download URLs + SHA-256, install/launch flow |
| `src/part_C_install.cs` | Helper installers: GPU-Z portable, Afterburner silent install, RAM Test Pro limits, y-cruncher mirror |
| `src/part_D_adv.cs` | Advanced page, memory cleanup, dark-blue theme, button chrome, Restart to BIOS |
| `src/part_E_info.cs` | System info panel, PawnIO live sensors, NVAPI GPU temp, TPM/BitLocker/power plan |
| `src/part_F_custom.cs` | Custom additions: slanted CPU/GPU tab bar, dot-grid background, specs grid, MW4 button, MVolt+ |
| `res/` | Embedded fonts (SIL OFL, licenses included), logo, window icon, `app.ico` |
| `MW4/` | MW4 preset script, game config, NVIDIA profile |

All of it is one `partial class Studio`; methods are `private static` and refer to each other by name.
Tools are installed to `C:\OC\<tool name>`.

### Adding a tool

1. Add the name to the CPU or GPU list in `ShowCategory` (`part_B_tools.cs`).
2. Add its exe name in `FindTool` and a description in `SelectTool`.
3. Add its download URL / extension / SHA-256 in `LaunchTool` (or a custom install like `InstallMvolt`).
4. Add it to `Names` and `Websites` in `part_A_main.cs`.

## Third-party binaries (not in this repo)

These are not redistributable here, so put them in place yourself next to the built exe:

| Put here | What |
|---|---|
| `tools/mVolt+/mVolt+.exe` | mVolt+ (for the MVolt+ GPU button) |
| `MW4/tools/SCEWIN/` | AMI SCEWIN: `SCEWIN_64.exe`, `amifldrv64.sys`, `amigendrv64.sys` (from your board vendor / AMI) |
| `MW4/tools/nvidiaProfileInspector/` | [NVIDIA Profile Inspector](https://github.com/Orbmu2k/nvidiaProfileInspector) release files |

The MW4 preset needs admin rights and Memory Integrity (Core isolation) off for SCEWIN.
It asks for confirmation before writing any BIOS setting and keeps backups in `MW4/backups/`.

## License

OC deck's own code is under the [MIT License](LICENSE). The fonts in `res/` keep their own SIL Open Font License
(files included), and the tools OC deck downloads keep their own licenses. The MIT license doesn't cover them.

## Credits

OC deck only launches other people's tools. See [CREDITS.md](CREDITS.md) for every tool, library, font
and mirror it uses and who made them.
