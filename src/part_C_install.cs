// Part C: helper installers / elevated sub-modes (GPU-Z portable, Afterburner setup,
// RivaTuner removal, Mystic skin, y-cruncher download, Afterburner shortcut, RAM Test Pro defaults).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using Microsoft.Win32;
using System.IO.Compression;

partial class Studio
{
    // ---- --gpu-portable sub-mode: runs GPU-Z portable and dismisses its "Not now" install prompt.
    private static void GpuZPortableMain(string[] args)
    {
        try
        {
            string exe = args[Array.IndexOf(args, "--gpu-exe") + 1];
            CheckExe(exe);
            if (!Hash(exe).Equals("A2412D6720E091F65925622561C3F274A25ECD0B9FB0F50AB3B910918F01DEE9", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception("GPU-Z verification failed.");
            }
            ProcessStartInfo info = new ProcessStartInfo(exe);
            info.WorkingDirectory = Path.GetDirectoryName(exe);
            info.UseShellExecute = false;
            using (Process process = Process.Start(info))
            {
                for (int i = 0; i < 100; i++)
                {
                    if (process.HasExited)
                    {
                        Environment.ExitCode = process.ExitCode;
                        return;
                    }
                    try
                    {
                        AutomationElementCollection windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                            new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
                        foreach (AutomationElement window in windows)
                        {
                            AutomationElementCollection buttons = window.FindAll(TreeScope.Descendants,
                                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                            foreach (AutomationElement button in buttons)
                            {
                                if (!button.Current.Name.StartsWith("Not now", StringComparison.Ordinal))
                                {
                                    continue;
                                }
                                object pattern;
                                if (button.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                                {
                                    ((InvokePattern)pattern).Invoke();
                                    return;
                                }
                            }
                            if (window.Current.Name.Contains("GPU-Z "))
                            {
                                return;
                            }
                        }
                    }
                    catch (ElementNotAvailableException)
                    {
                    }
                    Thread.Sleep(100);
                }
            }
        }
        catch
        {
            Environment.ExitCode = 1;
        }
    }

    private static async Task LaunchGpuZPortable(string exe)
    {
        using (Process helper = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--gpu-portable --gpu-exe \"" + exe + "\"")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        }))
        {
            await Task.Run(() => helper.WaitForExit());
            if (helper.ExitCode != 0)
            {
                throw new Exception("GPU-Z portable launch did not complete.");
            }
        }
    }

    private static Task<string> GpuZDownloadUrl()
    {
        return Task.Run(() =>
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create("https://www.techpowerup.com/download/techpowerup-gpu-z/");
            request.Method = "POST";
            request.AllowAutoRedirect = false;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.UserAgent = "OCDeck/1.0";
            request.ContentType = "application/x-www-form-urlencoded";
            byte[] body = Encoding.ASCII.GetBytes("id=3257&server_id=19");
            request.ContentLength = body.Length;
            using (Stream stream = request.GetRequestStream())
            {
                stream.Write(body, 0, body.Length);
            }
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                string location = response.Headers["Location"];
                Uri uri;
                if (!(Uri.TryCreate(location, UriKind.Absolute, out uri)
                      && uri.Scheme == "https"
                      && uri.Host.EndsWith("-dl.techpowerup.com", StringComparison.OrdinalIgnoreCase)
                      && uri.AbsolutePath.EndsWith("/GPU-Z.2.71.0.exe", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new Exception("TechPowerUp did not return a valid GPU-Z download link.");
                }
                return uri.AbsoluteUri;
            }
        });
    }

    // Clicks "No" on the RivaTuner uninstaller's "keep your settings?" prompt.
    private static void DismissRivaSettings()
    {
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (!(process.ProcessName.StartsWith("Un_", StringComparison.OrdinalIgnoreCase)
                      || process.ProcessName.Equals("Uninstall", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                try
                {
                    AutomationElementCollection windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                        new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
                    foreach (AutomationElement window in windows)
                    {
                        if (window.Current.Name != "RivaTuner Statistics Server Uninstall")
                        {
                            continue;
                        }
                        AutomationElementCollection texts = window.FindAll(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text));
                        bool asksSettings = false;
                        foreach (AutomationElement text in texts)
                        {
                            if (text.Current.Name.Contains("keep your RivaTuner Statistics Server settings"))
                            {
                                asksSettings = true;
                            }
                        }
                        if (!asksSettings)
                        {
                            continue;
                        }
                        AutomationElement no = window.FindFirst(TreeScope.Descendants, new AndCondition(new System.Windows.Automation.Condition[]
                        {
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                            new PropertyCondition(AutomationElement.NameProperty, "No")
                        }));
                        if (no != null)
                        {
                            ((InvokePattern)no.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                        }
                    }
                }
                catch (ElementNotAvailableException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
        }
    }

    private static string RivaUninstaller()
    {
        foreach (RegistryView view in new RegistryView[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
            using (RegistryKey uninstall = hklm.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall"))
            {
                if (uninstall == null)
                {
                    continue;
                }
                foreach (string name in uninstall.GetSubKeyNames())
                {
                    using (RegistryKey entry = uninstall.OpenSubKey(name))
                    {
                        string displayName = Convert.ToString(entry.GetValue("DisplayName"));
                        if (!displayName.StartsWith("RivaTuner Statistics Server", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        string command = Convert.ToString(entry.GetValue("UninstallString")).Trim();
                        string file = command.StartsWith("\"") ? command.Substring(1, command.IndexOf('"', 1) - 1) : command;
                        if (!Path.GetFileName(file).Equals("Uninstall.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new Exception("Cannot verify the RivaTuner uninstaller.");
                        }
                        return file;
                    }
                }
            }
        }
        return null;
    }

    // ---- --afterburner-install sub-mode (elevated): silent Afterburner install, RivaTuner removal, Mystic skin.
    private static void AfterburnerSetupMain(string[] args)
    {
        string report = args[Array.IndexOf(args, "--ab-report") + 1];
        try
        {
            string installer = args[Array.IndexOf(args, "--ab-installer") + 1];
            string dir = args[Array.IndexOf(args, "--ab-dir") + 1];
            CheckExe(installer);
            if (!Hash(installer).Equals("1E23BAFA8979865A14141E0EAC4B84ED8A61A399E6698AF4C0878CD500E09790", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception("Afterburner installer verification failed.");
            }
            ProcessStartInfo setupInfo = new ProcessStartInfo(installer, "/S /D=" + dir);
            setupInfo.UseShellExecute = false;
            setupInfo.CreateNoWindow = true;
            using (Process setup = Process.Start(setupInfo))
            {
                setup.WaitForExit();
                if (setup.ExitCode != 0 && setup.ExitCode != 3010)
                {
                    throw new Exception("Afterburner installation failed (" + setup.ExitCode + ").");
                }
            }
            if (!File.Exists(Path.Combine(dir, "MSIAfterburner.exe")))
            {
                throw new Exception("Afterburner installation did not produce its executable.");
            }
            string uninstaller = RivaUninstaller();
            if (uninstaller != null)
            {
                CheckExe(uninstaller);
                ProcessStartInfo removeInfo = new ProcessStartInfo(uninstaller, "/S");
                removeInfo.UseShellExecute = false;
                removeInfo.CreateNoWindow = true;
                using (Process remove = Process.Start(removeInfo))
                {
                    while (!remove.WaitForExit(100))
                    {
                        DismissRivaSettings();
                    }
                    if (remove.ExitCode != 0 && remove.ExitCode != 3010)
                    {
                        throw new Exception("RivaTuner removal failed (" + remove.ExitCode + ").");
                    }
                }
                for (int i = 0; i < 600 && RivaUninstaller() != null; i++)
                {
                    DismissRivaSettings();
                    Thread.Sleep(100);
                }
                if (RivaUninstaller() != null)
                {
                    throw new Exception("RivaTuner removal has not completed.");
                }
            }
            string rtssSetup = Path.Combine(dir, "Redist", "RTSSSetup.exe");
            if (File.Exists(rtssSetup))
            {
                File.Delete(rtssSetup);
            }
            ConfigureMystic(Path.Combine(dir, "MSIAfterburner.exe"));
            File.WriteAllText(report, "OK: Afterburner installed; RivaTuner removed; Mystic skin selected.");
        }
        catch (Exception ex)
        {
            File.WriteAllText(report, ex.Message);
            Environment.ExitCode = 1;
        }
    }

    private static async Task InstallAfterburnerOnly(string installer, string dir)
    {
        string report = Path.Combine(Path.GetTempPath(), "ocdeck-afterburner-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            using (Process helper = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                "--afterburner-install --ab-installer \"" + installer + "\" --ab-dir \"" + dir + "\" --ab-report \"" + report + "\"")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            }))
            {
                await Task.Run(() => helper.WaitForExit());
                if (helper.ExitCode != 0)
                {
                    throw new Exception(File.Exists(report) ? File.ReadAllText(report) : "Afterburner setup did not complete.");
                }
            }
        }
        finally
        {
            if (File.Exists(report))
            {
                File.Delete(report);
            }
        }
    }

    private static void ConfigureMystic(string executable)
    {
        string dir = Path.GetDirectoryName(executable);
        if (!File.Exists(Path.Combine(dir, "Skins", "MSIMystic.usf")))
        {
            throw new Exception("Afterburner Mystic skin is missing.");
        }
        string cfg = Path.Combine(dir, "MSIAfterburner.cfg");
        if (!File.Exists(cfg))
        {
            throw new Exception("Afterburner settings file is missing.");
        }
        foreach (string key in new string[] { "Skin", "DefaultSkin" })
        {
            if (!WritePrivateProfileString("Settings", key, "MSIMystic.usf", cfg))
            {
                throw new Exception("Could not select the Afterburner Mystic skin.");
            }
        }
    }

    private static async Task DownloadYCruncher(string path, string hash)
    {
        Exception last = null;
        foreach (string url in new string[]
        {
            "https://github.com/Mysticial/y-cruncher/releases/download/v0.8.7.9547b/y-cruncher.v0.8.7.9547b.zip",
            "https://cdn.numberworld.org/y-cruncher-downloads/y-cruncher%20v0.8.7.9547b.zip"
        })
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    await Download(url, path, hash);
                    return;
                }
                catch (WebException ex)
                {
                    last = ex;
                }
                if (attempt == 0)
                {
                    await Task.Delay(700);
                }
            }
        }
        throw new Exception("y-cruncher download failed on both official sources. Check the connection and try again.", last);
    }

    [DllImport("kernel32.dll", EntryPoint = "WritePrivateProfileString", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = false, PreserveSig = true)]
    private static extern bool WritePrivateProfileString(string section, string key, string value, string path);

    private static void EnsureAfterburnerShortcut(string executable)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string link = Path.Combine(desktop, "MSI Afterburner.lnk");
        object shell = null;
        object shortcut = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            Type type = shortcut.GetType();
            type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { executable });
            type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(executable) });
            type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { executable + ",0" });
            type.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "MSI Afterburner" });
            type.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
        finally
        {
            if (shortcut != null)
            {
                Marshal.FinalReleaseComObject(shortcut);
            }
            if (shell != null)
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    // Sets RAM Test Pro's "Max Time" = 30 and "Max Errors" = 1 through UI Automation.
    private static async Task ConfigureRamTest()
    {
        await Task.Run(() =>
        {
            for (int i = 0; i < 80; i++)
            {
                foreach (Process process in Process.GetProcessesByName("RAM Test Pro"))
                {
                    using (process)
                    {
                        try
                        {
                            IntPtr handle = process.MainWindowHandle;
                            if (handle == IntPtr.Zero)
                            {
                                continue;
                            }
                            AutomationElement window = AutomationElement.FromHandle(handle);
                            AutomationElement maxTime = window.FindFirst(TreeScope.Descendants, new AndCondition(new System.Windows.Automation.Condition[]
                            {
                                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                                new PropertyCondition(AutomationElement.NameProperty, "Max Time")
                            }));
                            AutomationElement maxErrors = window.FindFirst(TreeScope.Descendants, new AndCondition(new System.Windows.Automation.Condition[]
                            {
                                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                                new PropertyCondition(AutomationElement.NameProperty, "Max Errors")
                            }));
                            if (maxTime == null || maxErrors == null)
                            {
                                continue;
                            }
                            ValuePattern timeValue = (ValuePattern)maxTime.GetCurrentPattern(ValuePattern.Pattern);
                            ValuePattern errorsValue = (ValuePattern)maxErrors.GetCurrentPattern(ValuePattern.Pattern);
                            timeValue.SetValue("30");
                            errorsValue.SetValue("1");
                            if (timeValue.Current.Value != "30" || errorsValue.Current.Value != "1")
                            {
                                throw new Exception("RAM Test Pro did not accept the requested settings.");
                            }
                            return;
                        }
                        catch (ElementNotAvailableException)
                        {
                        }
                        catch (InvalidOperationException)
                        {
                        }
                    }
                }
                Thread.Sleep(200);
            }
            throw new Exception("Could not set RAM Test Pro defaults. Set Max Errors to 1 and Max Time to 30 minutes in its window.");
        });
    }
}
