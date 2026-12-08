// Part B: tool catalogue / launcher (RefreshInstallState, SetStage, SetupTools, ShowCategory,
// SelectTool, FindTool, CheckExe, Hash, Download, Unpack, LaunchTool, UpdateLaunchState).
// Hand-decompiled from IL. C# 5 only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Studio
{
    private static void RefreshInstallState()
    {
        bool installed = FindTool(tool) != null;
        ((Border)w.FindName("MemoryCard")).Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
        ((StackPanel)w.FindName("YOptions")).Visibility = installed && tool == "y-cruncher" ? Visibility.Visible : Visibility.Collapsed;
        ((Border)w.FindName("InstallPanel")).Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
        ((TextBlock)w.FindName("InstallTitle")).Text = tool;
        ((TextBlock)w.FindName("InstallHint")).Text = "Download to get started";
        ((StackPanel)w.FindName("InstallSteps")).Visibility = Visibility.Collapsed;
        ((Canvas)w.FindName("Spinner")).Visibility = Visibility.Collapsed;
        ((RotateTransform)((Canvas)w.FindName("Spinner")).RenderTransform).BeginAnimation(RotateTransform.AngleProperty, null);
        ((Button)w.FindName("Start")).Content = installed ? "Launch  \u2192" : "Download  \u2193";
    }

    private static void SetStage(int stage)
    {
        ((Button)w.FindName("Start")).Content = "Setting up\u2026";
        ((StackPanel)w.FindName("YOptions")).Visibility = Visibility.Collapsed;
        ((Border)w.FindName("InstallPanel")).Visibility = Visibility.Visible;
        ((TextBlock)w.FindName("InstallHint")).Text = "Preparing your app";
        ((StackPanel)w.FindName("InstallSteps")).Visibility = Visibility.Visible;
        Canvas spinner = (Canvas)w.FindName("Spinner");
        spinner.Visibility = Visibility.Visible;
        RotateTransform rotate = (RotateTransform)spinner.RenderTransform;
        if (stage == 0)
            rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever });
        string[] steps = new string[] { "Downloading", "Extracting", "Setting up" };
        for (int i = 0; i < 3; i++)
        {
            TextBlock step = (TextBlock)w.FindName("Step" + i);
            step.Text = (i < stage ? "\u2713  " : (i == stage ? "\u2022  " : "   ")) + steps[i];
            step.Opacity = i > stage ? 0.35 : 1;
        }
        status.Text = steps[stage] + "\u2026";
    }

    private static void SetupTools()
    {
        string fonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrunchStudio", "fonts");
        Directory.CreateDirectory(fonts);
        string bold = Path.Combine(fonts, "Goldman-Bold.ttf");
        if (!File.Exists(bold))
        {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("goldman.ttf"))
            {
                using (FileStream target = File.Create(bold))
                {
                    source.CopyTo(target);
                }
            }
        }
        string regular = Path.Combine(fonts, "Goldman-Regular.ttf");
        if (!File.Exists(regular))
        {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("goldman-regular.ttf"))
            {
                using (FileStream target = File.Create(regular))
                {
                    source.CopyTo(target);
                }
            }
        }
        FontFamily font = new FontFamily(new Uri(fonts + Path.DirectorySeparatorChar), "./#Goldman");
        w.FontFamily = font;
        ((TextBlock)w.FindName("Preview")).FontFamily = font;
        ((Button)w.FindName("CpuTab")).FontFamily = font;
        ((Button)w.FindName("GpuTab")).FontFamily = font;

        WrapPanel old = (WrapPanel)w.FindName("ToolList");
        Panel parent = (Panel)old.Parent;
        int index = parent.Children.IndexOf(old);
        parent.Children.RemoveAt(index);
        CenteredTabs list = new CenteredTabs { HorizontalAlignment = HorizontalAlignment.Stretch };
        parent.Children.Insert(index, list);
        w.UnregisterName("ToolList");
        w.RegisterName("ToolList", list);

        ((Button)w.FindName("CpuTab")).Click += (s, e) => ShowCategory(false);
        ((Button)w.FindName("GpuTab")).Click += (s, e) => ShowCategory(true);
        ((Button)w.FindName("ToolSite")).Click += (s, e) => Process.Start(new ProcessStartInfo(Websites[Array.IndexOf(Names, tool)]) { UseShellExecute = true });
        SetupTabBar();
        ShowCategory(false);
        ((Button)w.FindName("Bios")).Click += async (sender, eventArgs) =>
        {
            await RestartBios();
        };
    }

    private static void ShowCategory(bool gpu)
    {
        if (busy) return;
        ((Button)w.FindName("CpuTab")).Background = Color(gpu ? "#08121F" : "#454B53");
        ((Button)w.FindName("GpuTab")).Background = Color(gpu ? "#454B53" : "#08121F");
        foreach (string n in new string[] { "CpuTab", "GpuTab" })
        {
            Button tab = (Button)w.FindName(n);
            bool on = (n == "GpuTab") == gpu;
            tab.Background = new LinearGradientBrush(
                (System.Windows.Media.Color)ColorConverter.ConvertFromString(on ? "#465365" : "#0D1C2D"),
                (System.Windows.Media.Color)ColorConverter.ConvertFromString(on ? "#192B43" : "#060F1C"),
                0);
            tab.BorderBrush = Color(on ? "#A3BAD4" : "#2A3C52");
            tab.FontWeight = FontWeights.Bold;
            tab.Effect = on ? new DropShadowEffect
            {
                Color = System.Windows.Media.Color.FromRgb(79, 129, 188),
                BlurRadius = 11,
                ShadowDepth = 0,
                Opacity = 0.3
            } : null;
        }
        RefreshTabs(gpu);
        WrapPanel list = (WrapPanel)w.FindName("ToolList");
        list.Children.Clear();
        foreach (string name in gpu
            ? new string[] { "MSI Afterburner", "MoreClockTool", "OCCT", "Vulkan Memory Test", "GPU-Z", "MVolt+" }
            : new string[] { "y-cruncher", "TestMem5", "RAM Test Pro", "AIDA64", "ZenTimings Beta", "HWiNFO64", "Ryzen SDT" })
        {
            Button b = new Button
            {
                Content = name,
                Margin = new Thickness(4, 0, 4, 8),
                Padding = new Thickness(12, 9, 12, 9),
                FontSize = 12
            };
            b.Click += async (s, e) =>
            {
                if (busy) return;
                SelectTool(name);
                if (FindTool(name) == null)
                    await LaunchTool(true);
            };
            b.PreviewMouseDoubleClick += async (s, e) =>
            {
                if (busy) return;
                e.Handled = true;
                SelectTool(name);
                if (name == "y-cruncher")
                    ((Button)w.FindName("Start")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                else
                    await LaunchTool(FindTool(name) == null);
            };
            list.Children.Add(b);
        }
        SelectTool(gpu ? "MSI Afterburner" : "y-cruncher");
    }

    private static void SelectTool(string name)
    {
        tool = name;
        bool showY = name == "y-cruncher" && FindTool(name) != null;
        ((StackPanel)w.FindName("YOptions")).Visibility = showY ? Visibility.Visible : Visibility.Collapsed;
        ((Border)w.FindName("ToolInfo")).Visibility = Visibility.Collapsed;
        foreach (Button b in ((WrapPanel)w.FindName("ToolList")).Children)
        {
            bool selected = b.Content.ToString() == name;
            b.Background = Color(selected ? "#454B53" : "#08121F");
            b.BorderBrush = Color(selected ? "#858C95" : "#263342");
            b.FontWeight = FontWeights.Normal;
        }
        ((TextBlock)w.FindName("ToolTitle")).Text = name;
        ((TextBlock)w.FindName("ToolDescription")).Text =
            name == "HWiNFO64" ? "Hardware sensors and system information. Portable 64-bit edition: downloads on demand and opens without an installer."
            : name == "MSI Afterburner" ? "GPU tuning and monitoring. Downloads the official installer, installs into C:\\OC, then launches."
            : name == "OCCT" ? "GPU stability testing. Downloads OCCT Personal to C:\\OC and launches. Personal-use edition."
            : name == "ZenTimings Beta" ? "AMD memory timings and sensors. Official v141.704 beta with DIMM thermal sensor support. Opens its own Sensors window; available readings depend on your hardware."
            : name == "AIDA64" ? "Diagnostics and stability testing. Official portable 30-day trial; license required after trial."
            : name == "MVolt+" ? "GPU voltage control. Installs mVolt+ 0.47.3 from the copy shipped with OC deck into C:\\OC, then launches."
            : "Memory stability testing. Downloads the official portable package and opens its own settings.";
        ((TextBlock)w.FindName("ToolPath")).Text = Path.Combine(ToolsRoot, name);
        ((Button)w.FindName("ImportOCCT")).Visibility = Visibility.Collapsed;
        RefreshInstallState();
        UpdateLaunchState();
        status.Text = "";
    }

    private static string FindTool(string name)
    {
        string dir = Path.Combine(ToolsRoot, name);
        if (!Directory.Exists(dir)) return null;
        string exeName =
            name == "GPU-Z" ? "GPU-Z.exe"
            : name == "Ryzen SDT" ? "SMUDebugTool.exe"
            : name == "Vulkan Memory Test" ? "memtest_vulkan.exe"
            : name == "MoreClockTool" ? "MoreClockTool.exe"
            : name == "y-cruncher" ? "y-cruncher.exe"
            : name == "HWiNFO64" ? "HWiNFO64.exe"
            : name == "ZenTimings Beta" ? "ZenTimings.exe"
            : name == "TestMem5" ? "TM5.exe"
            : name == "RAM Test Pro" ? "RAM Test Pro.exe"
            : name == "AIDA64" ? "aida64.exe"
            : name == "MSI Afterburner" ? "MSIAfterburner.exe"
            : name == "MVolt+" ? "mVolt+.exe"
            : "OCCT.exe";
        string found = Directory.GetFiles(dir, exeName, SearchOption.AllDirectories).FirstOrDefault();
        if (found != null && name == "y-cruncher")
        {
            string root = Path.GetDirectoryName(found);
            string binaries = Path.Combine(root, "Binaries");
            if (!(File.Exists(Path.Combine(root, "Command Lines.txt")) && Directory.Exists(binaries) && Directory.GetFiles(binaries, "*.exe").Length != 0))
                return null;
        }
        return found;
    }

    private static void CheckExe(string file)
    {
        using (FileStream fs = File.OpenRead(file))
        {
            if (!(fs.ReadByte() == 77 && fs.ReadByte() == 90))
                throw new Exception("The download is not a Windows executable.");
        }
    }

    private static string Hash(string file)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream fs = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
    }

    private static async Task Download(string url, string path, string hash)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        string part = path + ".part";
        try
        {
            using (WebClient c = new WebClient())
            {
                c.Headers["User-Agent"] = "OCDeck/1.0";
                c.DownloadProgressChanged += (s, e) =>
                {
                    ((TextBlock)w.FindName("Step0")).Text = "\u2022  Downloading  " + e.ProgressPercentage + "%";
                };
                await c.DownloadFileTaskAsync(new Uri(url), part);
            }
            if (!(hash == null || Hash(part).Equals(hash, StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Download verification failed. Nothing was launched.");
            if (File.Exists(path))
                File.Delete(path);
            File.Move(part, path);
        }
        finally
        {
            if (File.Exists(part))
                File.Delete(part);
        }
    }

    private static void Unpack(string archive, string destDir)
    {
        Directory.CreateDirectory(destDir);
        if (archive.EndsWith(".zip"))
        {
            using (ZipArchive zip = ZipFile.OpenRead(archive))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string target = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                    if (!target.StartsWith(destDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("Unsafe archive path.");
                    if (entry.Name == "")
                    {
                        Directory.CreateDirectory(target);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                }
            }
        }
        else
        {
            Process p = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe"),
                "-xf \"" + archive + "\" -C \"" + destDir + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new Exception("Could not unpack TestMem5.");
        }
    }

    private static async Task LaunchTool(bool installOnly = false)
    {
        if (busy) return;
        busy = true;
        ((Button)w.FindName("Start")).IsEnabled = false;
        ((WrapPanel)w.FindName("ToolList")).IsEnabled = false;
        try
        {
            try
            {
                Directory.CreateDirectory(ToolsRoot);
                string name = tool;
                string dir = Path.Combine(ToolsRoot, name);
                string exe = FindTool(name);
                Directory.CreateDirectory(dir);
                if (exe == null && name == "MVolt+")
                {
                    // Local install, no download
                    SetStage(2);
                    InstallMvolt(dir);
                    exe = FindTool(name);
                    if (exe == null)
                        throw new Exception("App executable missing. Download or setup did not complete.");
                }
                if (exe == null)
                {
                    ((Border)w.FindName("MemoryCard")).Visibility = Visibility.Collapsed;
                    SetStage(0);
                    string url;
                    string ext;
                    string hash = null;
                    if (name == "y-cruncher")
                    {
                        url = "https://cdn.numberworld.org/y-cruncher-downloads/y-cruncher%20v0.8.7.9547b.zip";
                        ext = ".zip";
                        hash = "3BE696C1CC44907F2EA73AAC35DE4A5D45048255308F34ED4410A743163A4F87";
                    }
                    else if (name == "GPU-Z")
                    {
                        url = await GpuZDownloadUrl();
                        ext = ".exe";
                        hash = "A2412D6720E091F65925622561C3F274A25ECD0B9FB0F50AB3B910918F01DEE9";
                    }
                    else if (name == "HWiNFO64")
                    {
                        url = "https://www.sac.sk/download/utildiag/hwi_860.zip";
                        ext = ".zip";
                        hash = "0F7726EE30F6B040CC13AA9DE5A19619545A00DD7515FC17EBEA9F9F2996E83C";
                    }
                    else if (name == "ZenTimings Beta")
                    {
                        url = "https://github.com/irusanov/ZenTimings/releases/download/v141.704/ZenTimings_v141.704_beta.zip";
                        ext = ".zip";
                        hash = "7F239DC99FDB38D7A109000908F15E537C686D6F4C553F0A7A2EDEA68A91FF69";
                    }
                    else if (name == "TestMem5")
                    {
                        url = "https://github.com/CoolCmd/TestMem5/releases/download/v0.13.1/TestMem5.7z";
                        ext = ".7z";
                        hash = "05FFB5BBAA0C2243BF25664049C7AA3615A77BD5036497EF845FC8ED50128C12";
                    }
                    else if (name == "RAM Test Pro")
                    {
                        url = "https://media.pcstonks.com/ram-test-pro/1.5.0/ram_test_pro_1.5.0.zip";
                        ext = ".zip";
                        hash = "5EF7A4A037CE02118FB3DE896C6E12D3B3BBC941AFD1E9EFE0F67051771571B2";
                    }
                    else if (name == "AIDA64")
                    {
                        url = "https://download.aida64.com/aida64extreme840.zip";
                        ext = ".zip";
                    }
                    else if (name == "MoreClockTool")
                    {
                        url = "https://web.archive.org/web/20260222071911id_/https://www.igorslab.de/installer/MoreClockTool_v1111_2.zip";
                        ext = ".zip";
                        hash = "75E8574410CEC4D8492EAAFFB887932415CC6DD96BD4427642CC271A201BC55B";
                    }
                    else if (name == "Ryzen SDT")
                    {
                        url = "https://github.com/irusanov/SMUDebugTool/releases/download/v1.42/SMUDebugTool_v1.42.zip";
                        ext = ".zip";
                        hash = "DC3BC57745F0915612E48F6DA3421168D217D08E36AC78493CD11E7F02AAEB80";
                    }
                    else if (name == "Vulkan Memory Test")
                    {
                        url = "https://github.com/GpuZelenograd/memtest_vulkan/releases/download/v0.5.0/memtest_vulkan-v0.5.0.exe";
                        ext = ".exe";
                        hash = "09E67704210762AE8D8AD70FE6D71275EEFBE815CC2C0658CD5AFC8E231D0DF6";
                    }
                    else if (name == "OCCT")
                    {
                        url = "https://www.ocbase.com/download/edition:Personal/os:Windows";
                        ext = ".exe";
                    }
                    else
                    {
                        url = "https://ftp.nluug.nl/pub/games/PC/guru3d/afterburner/%5BGuru3D%5D-MSIAfterburnerSetup466Build16757.zip";
                        ext = ".zip";
                        hash = "348E9690A638D84E30E32E9C7C2DD7AAD9FD82D71ECED1942C04C4C5620B0E1E";
                    }
                    string downloads = Path.Combine(ToolsRoot, "Downloads");
                    Directory.CreateDirectory(downloads);
                    string file = Path.Combine(downloads, name + ext);
                    if (name == "y-cruncher")
                        await DownloadYCruncher(file, hash);
                    else
                        await Download(url, file, hash);
                    SetStage(1);
                    if (name == "OCCT" || name == "Vulkan Memory Test" || name == "GPU-Z")
                    {
                        CheckExe(file);
                        File.Copy(file, Path.Combine(dir, name == "OCCT" ? "OCCT.exe" : (name == "GPU-Z" ? "GPU-Z.exe" : "memtest_vulkan.exe")), true);
                    }
                    else
                    {
                        string target = name == "MSI Afterburner" ? Path.Combine(downloads, "Afterburner-setup") : dir;
                        await Task.Run(() => Unpack(file, target));
                        if (name == "MSI Afterburner")
                        {
                            string installer = Directory.GetFiles(target, "MSIAfterburnerSetup*.exe", SearchOption.AllDirectories).FirstOrDefault();
                            if (installer == null)
                                throw new Exception("Installer missing.");
                            CheckExe(installer);
                            status.Text = "Installing Afterburner. Approve Windows administrator prompt if shown.";
                            await InstallAfterburnerOnly(installer, dir);
                        }
                    }
                    SetStage(2);
                    await Task.Delay(180);
                    exe = FindTool(name);
                    if (exe == null)
                        throw new Exception("App executable missing. Download or setup did not complete.");
                }
                CheckExe(exe);
                if (name == "Ryzen SDT")
                    await EnsurePawnIo();
                if (name == "MSI Afterburner")
                {
                    ConfigureMystic(exe);
                    EnsureAfterburnerShortcut(exe);
                }
                if (name == "TestMem5")
                {
                    string config = Path.Combine(Path.GetDirectoryName(exe), "bin", "1usmus v3 @ 1usmus.cfg");
                    if (!File.Exists(config))
                        throw new Exception("The 1usmus v3 configuration is missing.");
                    string ini = Path.Combine(Path.GetDirectoryName(exe), "TM5.ini");
                    if (!(WritePrivateProfileString("Settings", "Config File", "1usmus v3 @ 1usmus.cfg", ini) && WritePrivateProfileString("Settings", "Stop On Error", "1", ini)))
                        throw new Exception("Could not save TM5 settings.");
                }
                if (installOnly && name != "GPU-Z" && name != "MoreClockTool" && name != "MSI Afterburner")
                {
                    status.Text = name + " is ready.";
                    return;
                }
                if (name == "GPU-Z")
                    await LaunchGpuZPortable(exe);
                else
                    Process.Start(new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = Path.GetDirectoryName(exe),
                        UseShellExecute = true
                    });
                if (name == "RAM Test Pro")
                {
                    status.Text = "Setting RAM Test Pro limits\u2026";
                    await ConfigureRamTest();
                }
                status.Text = name == "RAM Test Pro" ? "RAM Test Pro opened \u00B7 1 error maximum \u00B7 30 minutes." : name + " opened.";
            }
            catch (System.ComponentModel.Win32Exception)
            {
                status.Text = "Installation or launch cancelled.";
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
            }
        }
        finally
        {
            busy = false;
            RefreshInstallState();
            ((Button)w.FindName("Start")).IsEnabled = true;
            ((WrapPanel)w.FindName("ToolList")).IsEnabled = true;
            UpdateLaunchState();
        }
    }

    private static void UpdateLaunchState()
    {
    }
}
