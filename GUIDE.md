# OC deck: user guide

Every screen and button, what it does, what it downloads, and what needs admin rights.

- **Tools folder:** everything OC deck downloads goes to `C:\OC\<tool name>`. Download archives go to `C:\OC\Downloads`.
- **Verified downloads:** most downloads are checked against a fixed SHA-256 hash and refused if they don't match.
  AIDA64 and OCCT have no fixed hash, because their download links always serve the latest version.
- **Admin prompts:** anything marked *(admin)* shows a Windows UAC prompt. Saying No cancels just that action.

---

## Title bar

| Control | What it does |
|---|---|
| **OC deck** logo / title | Drag here to move the window. |
| **–** | Minimise. |
| **✕** | Close OC deck. Live temperature monitoring stops with it. |
| **›** (top right) | Opens the **Advanced** page. On the Advanced page it turns into **‹**, which goes back. Disabled while a download or install is running. |

## CPU / GPU tabs

Switches the tool list between CPU tools and GPU tools. The highlighted tab is the active list.
Switching selects the first tool of that list (y-cruncher or MSI Afterburner).

## Tool buttons

All tool buttons work the same way:

| Action | Result |
|---|---|
| **Single click**, tool not installed yet | Downloads and installs it, shown as *Downloading → Extracting → Setting up*. Afterwards the status says "*name* is ready." |
| **Single click**, tool installed | Selects it. **Launch →** at the bottom then opens it. |
| **Double click** | Selects it, installs it if needed, and opens it straight away. For y-cruncher this is the same as pressing Launch with the current workload settings. |

When the selected tool isn't installed, the Memory card is replaced by an install panel ("Download to get started")
and the bottom button reads **Download ↓**.

### CPU tools

| Button | What it is | Notes |
|---|---|---|
| **y-cruncher** | Multi-threaded pi/constant computation and stress test (Alexander J. Yee) | Downloads v0.8.7.9547b, from GitHub first and the numberworld.org CDN as a fallback. Selecting it shows the **Workload** settings below. **Launch** starts it in a console window and closes OC deck. |
| **TestMem5** | RAM stability test | Unpacked with Windows' built-in `tar`. On launch OC deck sets the **1usmus v3** config and **Stop On Error = 1** in `TM5.ini`. |
| **RAM Test Pro** | RAM stability test (pcstonks) | After it opens, OC deck fills in **Max Time = 30 min** and **Max Errors = 1** for you. If the window doesn't appear in time, set them yourself. |
| **AIDA64** | System diagnostics and stress tests | Official portable 30-day trial; needs a licence after the trial. |
| **ZenTimings Beta** | AMD Ryzen memory timings and DIMM temperature viewer | v141.704 beta. AMD CPUs only. |
| **HWiNFO64** | Detailed hardware sensors and system info | Portable edition, no installer. |
| **Ryzen SDT** | SMU Debug Tool for AMD Ryzen | Needs the **PawnIO** driver. OC deck installs it on first launch *(admin)*. |

### GPU tools

| Button | What it is | Notes |
|---|---|---|
| **MSI Afterburner** | GPU overclocking and monitoring | First click downloads the official installer, installs it silently into `C:\OC\MSI Afterburner` *(admin)*, then opens it. **If RivaTuner Statistics Server is installed, it is uninstalled** during setup. OC deck also applies the *MSI Mystic* skin and puts an **MSI Afterburner** shortcut on the Desktop. |
| **MoreClockTool** | Igor's Lab clock/voltage tool for AMD GPUs | Downloaded from the Internet Archive copy of Igor's Lab's file. Opens straight after the first install. |
| **OCCT** | GPU/CPU/PSU stability tests | Downloads OCCT *Personal* (free for personal use). |
| **Vulkan Memory Test** | VRAM error tester (memtest_vulkan) | Single exe, opens a console. |
| **GPU-Z** | GPU information (TechPowerUp) | OC deck asks TechPowerUp for the current download link. GPU-Z always runs as a portable app *(admin)*, and OC deck clicks **Not now** on its "install?" prompt for you. |
| **MVolt+** | GPU voltage tool | Not downloaded from the internet: copied from `tools\mVolt+\mVolt+.exe` next to OC deck (or `Downloads\mVolt+.exe`) into `C:\OC\MVolt+`. |

## Memory card

| Control | What it does |
|---|---|
| **x GB available / y GB installed** | Free RAM right now. Updates every second. |
| **Free memory** *(admin)* | Clears 7 memory areas: working sets, system file cache, modified file cache, registry cache, combined pages, modified pages, standby list. Afterwards it shows how many succeeded (x/7) and how much available RAM changed. It doesn't close any programs. |

### System info (click the header to collapse or expand)

**Specs** (read once when OC deck opens; hover for full names and details):

| Row | Shows |
|---|---|
| CPU | Processor model. Hover for the full name. |
| GPU | Graphics card and VRAM. Hover for the full name. |
| Memory | Total RAM, type and running speed. Hover for stick layout, brand and part number. |
| Board | Motherboard model. Hover for the brand. |
| BIOS | BIOS version and date. |
| Storage | Size of each internal drive. Hover for the models. |
| OS | Windows edition and version. Hover for the exact build. |

**Status** (refreshes every 5 seconds):

| Row | Shows |
|---|---|
| Virtualization | Whether CPU virtualization / a hypervisor is on. |
| BitLocker | Encryption of the Windows drive: On, Off, or Unprotected (encrypted but protection suspended). |
| TPM | TPM chip version, or "Not present". |
| Secure Boot | Enabled / Disabled, or "Unsupported" on non-UEFI systems. |
| CPU package | CPU temperature. Live once live temperatures are on. |
| GPU temp | GPU temperature. Live once live temperatures are on. |
| Cores/threads | Physical cores / logical threads. |
| Power plan | The active Windows power plan. |

**Enable live temperatures** *(admin)* starts on its own when OC deck opens, which is why there's a UAC prompt at startup.
The first time, it downloads **LibreHardwareMonitor 0.9.6** to `C:\OC\System sensors` and installs the **PawnIO** driver.
It then runs a hidden helper that updates CPU and GPU temperatures every second.
The button reads **Live temperatures · active** while it runs. Click it again to restart the helper if it stopped.

## y-cruncher workload (only when y-cruncher is selected and installed)

| Workload | Runs |
|---|---|
| **Component stress test** | `stress` with the settings below. |
| **Pi benchmark** | `bench <text>`. Type a size such as `25m`, `100m`, `1b` or `2.5b`. |
| **Custom computation** | `custom <text>`, e.g. `pi -dec:1b -mode:ram`. |
| **Saved configuration** | `config "<file>"`. Use **Choose configuration…** to pick a `.cfg`/`.ini` exported from y-cruncher. |
| **Advanced command** | Exactly what you type, passed to y-cruncher. |
| **Full y-cruncher console** | Opens y-cruncher's own interactive menu. |

Stress test settings:

| Setting | Meaning |
|---|---|
| **Memory allocation (GB)** | RAM the test uses. Default 24. OC deck refuses more than you have installed, and asks first if it's more than is free right now. |
| **Maximum time (seconds)** | Total run time. `0` = run until you stop it (Ctrl+C in the console). |
| **Time per test (seconds)** | How long each selected test runs before moving on. Default 120. |
| **Tests** | Which y-cruncher sub-tests to run: BKT, BBP, SFTv4, SNT, SVT, FFTv4, NTT63, VT3. **All** / **None** tick or untick every box. At least one is needed. |

**Launch options** (expand to see):

| Option | Meaning |
|---|---|
| **Skip startup warnings** | Passes `skip-warnings`. |
| **Keep console open after completion** | Passes `pause:1` so you can read the results. |
| **Command-line reference** | Opens y-cruncher's `Command Lines.txt`. |
| Preview line | The exact command that **Launch** will run, or what's wrong with the settings. |

## Bottom bar

| Control | What it does |
|---|---|
| Status line | Progress and results of the last action, plus any error message. |
| **Restart to BIOS** *(admin)* | Asks for confirmation, then restarts straight into the BIOS/UEFI setup (`shutdown /r /fw`). Save your work first. |
| **Launch →** / **Download ↓** | Opens the selected tool, or downloads and installs it first if it's missing. For y-cruncher, runs the workload above. |

---

## Advanced page (› at top right)

| Control | What it does |
|---|---|
| **NVIDIA** | Section label, not a button. |
| **Profile Inspector** | Opens NVIDIA Profile Inspector. The first time, it downloads v3.0.2.1 from GitHub to `C:\OC\NVIDIA Profile Inspector` and checks its hash. |
| **MW4** *(admin)* | Call of Duty MW4 preset. Asks first, then runs `MW4\mw4-apply.ps1` in a PowerShell window (see below). |

### What the MW4 preset does

1. **Game config.** Backs up your current `s.1.0.cod26.txt`, then copies the MW4 one into
   `%LOCALAPPDATA%\Activision\Call of Duty\players`.
2. **NVIDIA profile.** Opens Profile Inspector with `MW4\mw4-profile.nip`. Choose **Merge** when it asks.
3. **BIOS: Resizable BAR and Above 4G Decoding off.**
   - Exports your BIOS settings with SCEWIN and finds those two settings. Board makers name them differently:
     *Re-Size BAR*, *Resizable BAR*, *Smart Access Memory*, *Above 4G Decoding*, *4G MMIO*, and so on.
   - Shows exactly what it will change and **asks y/N** before writing anything.
   - Writes the changes, then re-exports to verify them.
   - Keeps before/after BIOS backups in `MW4\backups\<date>\` and prints undo instructions.

   SCEWIN needs **Memory Integrity** (Windows Security → Device security → Core isolation) turned off.
   If the BIOS can't be read, the script tells you where to change the two settings by hand and offers a restart into the BIOS.

At the end it prints OK/FAIL for each step and offers a restart, which the BIOS change needs to take effect.
