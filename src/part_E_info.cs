// Part E: system info panel and hardware sensors (WMI, TPM, power plan, NVAPI,
// PawnIO / LibreHardwareMonitor elevated sensor worker).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
using Microsoft.Win32;
using System.Management;
using System.IO.Compression;

partial class Studio
{
    // ---------------------------------------------------------------- nested types

    [StructLayout(LayoutKind.Sequential)]
    private struct TpmInfo
    {
        public uint version;
        public uint tpmVersion;
        public uint interfaceType;
        public uint implementationRevision;
    }

    private delegate int NvInit();

    private delegate int NvEnum([Out] IntPtr[] handles, out int count);

    private delegate int NvThermal(IntPtr handle, int index, IntPtr settings);

    // ---------------------------------------------------------------- P/Invoke

    [DllImport("tbs.dll")]
    private static extern uint Tbsi_GetDeviceInfo(uint size, out TpmInfo info);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr subgroup, IntPtr setting, [Out] byte[] buffer, ref uint size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface")]
    private static extern IntPtr NvQuery(uint id);

    // ---------------------------------------------------------------- system info panel

    private static void SetupSystemInfo()
    {
        StackPanel card = (StackPanel)((Border)w.FindName("MemoryCard")).Child;
        Expander expander = new Expander
        {
            Header = "System info",
            IsExpanded = true,
            Margin = new Thickness(0, 10, 0, 0),
            FontSize = 11
        };
        infoGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition());
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition());
        string[] names = new string[] { "Virtualization", "BitLocker", "TPM", "Secure Boot", "CPU package", "GPU temp", "Cores/threads", "Power plan" };
        for (int i = 0; i < names.Length; i++)
        {
            if (i % 2 == 0)
            {
                infoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            StackPanel cell = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 8, 9)
            };
            cell.Children.Add(new TextBlock
            {
                Text = names[i],
                Foreground = Color("#A9ACB3"),
                FontSize = 10,
                Width = 103,
                VerticalAlignment = VerticalAlignment.Center
            });
            TextBlock value = new TextBlock
            {
                Text = "Checking…",
                Foreground = Color("#E9ECF4"),
                Margin = new Thickness(0),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 110,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            cell.Children.Add(value);
            infoFields.Add(names[i], value);
            Grid.SetRow(cell, i / 2);
            Grid.SetColumn(cell, i % 2);
            infoGrid.Children.Add(cell);
        }
        StackPanel content = new StackPanel();
        content.Children.Add(BuildSpecs());
        content.Children.Add(infoGrid);
        SetupPawnSensors(content);
        expander.Content = content;
        card.Children.Add(expander);
        expander.ToolTip = "Live temperatures use PawnIO and GPU driver sensors.";
        w.Loaded += async (s, e) =>
        {
            await RefreshSystemInfo();
        };
        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += async (s, e) =>
        {
            await RefreshSystemInfo();
        };
        timer.Start();
        w.Closed += (s, e) => timer.Stop();
    }

    private static async Task RefreshSystemInfo()
    {
        if (infoReading)
        {
            return;
        }
        infoReading = true;
        try
        {
            try
            {
                Dictionary<string, string> values = await Task.Run(() => ReadSystemInfo());
                foreach (KeyValuePair<string, string> item in values)
                {
                    if ((item.Key == "CPU package" || item.Key == "BitLocker" || item.Key.EndsWith("temp")) && sensorWorker != null && !sensorWorker.HasExited)
                    {
                        continue;
                    }
                    infoFields[item.Key].Text = item.Value;
                    infoFields[item.Key].ToolTip = (item.Key == "CPU package" || item.Key.EndsWith("temp"))
                        ? "Enable live temperatures to read hardware sensors using PawnIO."
                        : (item.Key == "BitLocker"
                            ? "BitLocker protection for the Windows drive. Unprotected means encrypted without active protection."
                            : item.Value);
                }
            }
            catch
            {
            }
        }
        finally
        {
            infoReading = false;
        }
    }

    private static List<Dictionary<string, object>> InfoQuery(string scope, string query)
    {
        List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
        try
        {
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
            {
                searcher.Options.Timeout = TimeSpan.FromSeconds(2);
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        using (item)
                        {
                            Dictionary<string, object> row = new Dictionary<string, object>();
                            foreach (PropertyData property in item.Properties)
                            {
                                row[property.Name] = property.Value;
                            }
                            rows.Add(row);
                        }
                    }
                }
            }
        }
        catch
        {
        }
        return rows;
    }

    private static string State(object value)
    {
        return value != null ? (Convert.ToBoolean(value) ? "Enabled" : "Disabled") : "Unknown";
    }

    private static string ReadBitLocker()
    {
        string drive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)).TrimEnd(new char[] { '\\' });
        List<Dictionary<string, object>> rows = InfoQuery(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT ProtectionStatus, EncryptionMethod FROM Win32_EncryptableVolume WHERE DriveLetter='" + drive + "'");
        string result;
        if (rows.Count == 0 || rows[0]["ProtectionStatus"] == null)
        {
            result = "Unknown";
        }
        else
        {
            uint protection = Convert.ToUInt32(rows[0]["ProtectionStatus"]);
            if (protection == 1)
            {
                result = "On";
            }
            else if (protection != 0)
            {
                result = "Unknown";
            }
            else
            {
                result = rows[0]["EncryptionMethod"] != null
                    ? (Convert.ToUInt32(rows[0]["EncryptionMethod"]) != 0 ? "Unprotected" : "Off")
                    : "Unknown";
            }
        }
        return result;
    }

    private static string ReadPowerPlan()
    {
        IntPtr active = IntPtr.Zero;
        try
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out active) != 0)
            {
                return "Unknown";
            }
            Guid scheme = (Guid)Marshal.PtrToStructure(active, typeof(Guid));
            uint size = 0;
            uint result = PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if (!((result == 0 || result == 234) && size != 0 && size <= 65536))
            {
                return "Unknown";
            }
            byte[] buffer = new byte[size];
            if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref size) != 0)
            {
                return "Unknown";
            }
            return Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd(new char[1]);
        }
        catch
        {
            return "Unknown";
        }
        finally
        {
            if (active != IntPtr.Zero)
            {
                LocalFree(active);
            }
        }
    }

    private static int? NvidiaTemperature()
    {
        try
        {
            NvInit init = (NvInit)Marshal.GetDelegateForFunctionPointer(NvQuery(0x0150E828), typeof(NvInit));
            if (init() != 0)
            {
                return null;
            }
            NvEnum enumerate = (NvEnum)Marshal.GetDelegateForFunctionPointer(NvQuery(0xE5AC921F), typeof(NvEnum));
            NvThermal thermal = (NvThermal)Marshal.GetDelegateForFunctionPointer(NvQuery(0xE3640A56), typeof(NvThermal));
            IntPtr[] handles = new IntPtr[64];
            int count;
            if (enumerate(handles, out count) != 0)
            {
                return null;
            }
            int? best = null;
            IntPtr settings = Marshal.AllocHGlobal(68);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    for (int offset = 0; offset < 68; offset += 4)
                    {
                        Marshal.WriteInt32(settings, offset, 0);
                    }
                    Marshal.WriteInt32(settings, 0, 65604);
                    if (thermal(handles[i], 15, settings) != 0)
                    {
                        continue;
                    }
                    int sensors = Math.Min(3, Marshal.ReadInt32(settings, 4));
                    for (int j = 0; j < sensors; j++)
                    {
                        int current = Marshal.ReadInt32(settings, 20 + j * 20);
                        int target = Marshal.ReadInt32(settings, 24 + j * 20);
                        if (target == 1 && current >= 0 && current < 150)
                        {
                            best = best.HasValue ? Math.Max(best.Value, current) : current;
                        }
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(settings);
            }
            return best;
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<string, string> ReadSystemInfo()
    {
        Dictionary<string, string> values = new Dictionary<string, string>();
        foreach (string key in infoFields.Keys)
        {
            values[key] = "Unavailable";
        }
        values["Power plan"] = ReadPowerPlan();

        List<Dictionary<string, object>> system = InfoQuery(@"root\CIMV2", "SELECT HypervisorPresent FROM Win32_ComputerSystem");
        bool hypervisor = system.Count > 0 && system[0]["HypervisorPresent"] != null && Convert.ToBoolean(system[0]["HypervisorPresent"]);
        List<Dictionary<string, object>> processor = InfoQuery(@"root\CIMV2", "SELECT VirtualizationFirmwareEnabled FROM Win32_Processor");
        values["Virtualization"] = hypervisor
            ? "On"
            : ((processor.Count > 0 && processor[0]["VirtualizationFirmwareEnabled"] != null)
                ? (Convert.ToBoolean(processor[0]["VirtualizationFirmwareEnabled"]) ? "On" : "Off")
                : "Unknown");

        List<Dictionary<string, object>> cpus = InfoQuery(@"root\CIMV2", "SELECT NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
        int cores = 0;
        int threads = 0;
        bool complete = cpus.Count > 0;
        foreach (Dictionary<string, object> cpu in cpus)
        {
            if (!(cpu["NumberOfCores"] != null && cpu["NumberOfLogicalProcessors"] != null))
            {
                complete = false;
                break;
            }
            cores += Convert.ToInt32(cpu["NumberOfCores"]);
            threads += Convert.ToInt32(cpu["NumberOfLogicalProcessors"]);
        }
        values["Cores/threads"] = (complete && cores > 0 && threads > 0) ? cores + "/" + threads : "Unknown";

        uint firmware;
        bool firmwareKnown = GetFirmwareType(out firmware);
        try
        {
            object secure = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null);
            values["Secure Boot"] = (!firmwareKnown || firmware == 2)
                ? (secure != null ? (Convert.ToInt32(secure) == 1 ? "Enabled" : "Disabled") : "Unknown")
                : "Unsupported";
        }
        catch
        {
        }

        try
        {
            TpmInfo tpm;
            uint tbs = Tbsi_GetDeviceInfo(16, out tpm);
            values["TPM"] = tbs != 0
                ? (tbs == 0x8028400F ? "Not present" : "Unavailable")
                : (tpm.tpmVersion == 2 ? "2.0 present" : (tpm.tpmVersion == 1 ? "1.2 present" : "Present"));
        }
        catch
        {
        }

        values["BitLocker"] = ReadBitLocker();

        foreach (string scope in new string[] { @"root\LibreHardwareMonitor", @"root\OpenHardwareMonitor" })
        {
            List<Dictionary<string, object>> hardware = InfoQuery(scope, "SELECT Identifier, HardwareType FROM Hardware");
            List<Dictionary<string, object>> sensors = InfoQuery(scope, "SELECT Parent, Name, Value FROM Sensor WHERE SensorType='Temperature'");
            foreach (string kind in new string[] { "CPU", "GPU" })
            {
                double? best = null;
                foreach (Dictionary<string, object> sensor in sensors)
                {
                    if (sensor["Value"] == null)
                    {
                        continue;
                    }
                    string parent = Convert.ToString(sensor["Parent"]);
                    bool owned = hardware.Exists(h => Convert.ToString(h["Identifier"]) == parent && Convert.ToString(h["HardwareType"]).StartsWith(kind, StringComparison.OrdinalIgnoreCase));
                    if (!owned)
                    {
                        continue;
                    }
                    string name = Convert.ToString(sensor["Name"]);
                    if (kind == "CPU"
                        && name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) < 0
                        && name.IndexOf("Tctl/Tdie", StringComparison.OrdinalIgnoreCase) < 0
                        && name.IndexOf("Core (Tdie)", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    double reading = Convert.ToDouble(sensor["Value"]);
                    if (reading >= 0 && reading < 150)
                    {
                        best = best.HasValue ? Math.Max(best.Value, reading) : reading;
                    }
                }
                if (best.HasValue)
                {
                    values[kind == "CPU" ? "CPU package" : "GPU temp"] = best.Value.ToString("0.0") + " °C";
                }
            }
        }

        if (values.ContainsKey("GPU temp") && values["GPU temp"] == "Unavailable")
        {
            int? nvidia = NvidiaTemperature();
            if (nvidia.HasValue)
            {
                values["GPU temp"] = nvidia.Value.ToString("0") + " °C";
            }
        }
        return values;
    }

    // ---------------------------------------------------------------- live sensors (PawnIO + LibreHardwareMonitor)

    private static void SetupPawnSensors(StackPanel panel)
    {
        w.Loaded += async (s, e) =>
        {
            if (AutoSensorStart)
            {
                await StartPawnSensors();
            }
        };
        sensorButton = new Button
        {
            Content = "Enable live temperatures",
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 3),
            Foreground = Color("#E9ECF4")
        };
        panel.Children.Add(sensorButton);
        sensorButton.ToolTip = "Uses PawnIO for CPU sensors and the GPU driver for GPU sensors. Administrator access is required.";
        sensorButton.Click += async (s, e) =>
        {
            await StartPawnSensors();
        };
        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (s, e) => ReadPawnReport();
        timer.Start();
        w.Closed += (s, e) =>
        {
            timer.Stop();
            if (sensorReport != null)
            {
                try
                {
                    File.Delete(sensorReport);
                }
                catch
                {
                }
            }
        };
    }

    private static bool PawnInstalled()
    {
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO"))
        {
            return key != null;
        }
    }

    private static async Task EnsurePawnIo()
    {
        if (PawnInstalled())
        {
            return;
        }
        string downloads = Path.Combine(ToolsRoot, "Downloads");
        Directory.CreateDirectory(downloads);
        string installer = Path.Combine(downloads, "PawnIO_setup.exe");
        status.Text = "Downloading the required PawnIO driver…";
        await Download("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe", installer, "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032");
        CheckExe(installer);
        status.Text = "Installing the required PawnIO driver…";
        using (Process setup = Process.Start(new ProcessStartInfo(installer, "-install -silent") { UseShellExecute = true, Verb = "runas" }))
        {
            await Task.Run(() => setup.WaitForExit());
            if (setup.ExitCode != 0 && setup.ExitCode != 3010)
            {
                throw new Exception("PawnIO installation did not finish (exit " + setup.ExitCode + ").");
            }
        }
        if (!PawnInstalled())
        {
            throw new Exception("PawnIO installation could not be verified. Restart Windows if requested, then try again.");
        }
    }

    private static async Task StartPawnSensors()
    {
        if (sensorStarting)
        {
            return;
        }
        sensorStarting = true;
        sensorButton.IsEnabled = false;
        try
        {
            try
            {
                string dir = Path.Combine(ToolsRoot, "System sensors");
                string library = Path.Combine(dir, "LibreHardwareMonitorLib.dll");
                if (!File.Exists(Path.Combine(dir, "ready.txt")))
                {
                    sensorButton.Content = "Downloading sensors…";
                    Directory.CreateDirectory(dir);
                    string archive = Path.Combine(dir, "sensors.zip");
                    await Download("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/download/v0.9.6/LibreHardwareMonitor.zip", archive, "086D9F1B5A99E643EDC2CFAAAC16051685B551E4C5AC0B32A57C58C0E529C001");
                    sensorButton.Content = "Setting up sensors…";
                    await Task.Run(() => Unpack(archive, dir));
                    if (!File.Exists(library))
                    {
                        throw new Exception("Sensor library missing.");
                    }
                    File.Delete(archive);
                    foreach (string extra in new string[] { "LibreHardwareMonitor.exe", "LibreHardwareMonitor.exe.config", "LibreHardwareMonitorLib.pdb", "LibreHardwareMonitorLib.xml", "Aga.Controls.pdb" })
                    {
                        string path = Path.Combine(dir, extra);
                        if (File.Exists(path))
                        {
                            File.Delete(path);
                        }
                    }
                    File.WriteAllText(Path.Combine(dir, "ready.txt"), "LibreHardwareMonitor 0.9.6 - https://github.com/LibreHardwareMonitor/LibreHardwareMonitor - MPL-2.0");
                }
                await EnsurePawnIo();
                sensorButton.Content = "Approve sensor access…";
                sensorReport = Path.Combine(Path.GetTempPath(), "OCdeck-sensors-" + Guid.NewGuid().ToString("N") + ".txt");
                using (Process current = Process.GetCurrentProcess())
                {
                    string arguments = "--sensor-worker --sensor-dir \"" + dir + "\" --sensor-report \"" + sensorReport + "\" --sensor-parent " + current.Id + " --sensor-start " + current.StartTime.ToUniversalTime().Ticks;
                    ProcessStartInfo start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, arguments)
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    sensorWorker = Process.Start(start);
                }
                sensorButton.Content = "Starting sensors…";
            }
            catch (Exception ex)
            {
                status.Text = ex is System.ComponentModel.Win32Exception ? "Sensor access cancelled or could not start." : ex.Message;
                sensorButton.Content = "Enable live temperatures";
                sensorButton.IsEnabled = true;
            }
        }
        finally
        {
            sensorStarting = false;
        }
    }

    private static void ReadPawnReport()
    {
        if (sensorReport == null)
        {
            return;
        }
        try
        {
            if (File.Exists(sensorReport))
            {
                foreach (string line in File.ReadAllLines(sensorReport))
                {
                    int split = line.IndexOf('=');
                    if (split < 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, split);
                    string value = line.Substring(split + 1);
                    if (key == "BitLocker")
                    {
                        infoFields[key].Text = value;
                        infoFields[key].ToolTip = "BitLocker protection for the Windows drive. Unprotected means encrypted without active protection.";
                    }
                    else if (key == "CPU package" || key == "GPU temp")
                    {
                        infoFields[key].Text = value + " °C";
                        infoFields[key].ToolTip = "Live hardware sensor reading · PawnIO / GPU driver";
                    }
                    else if (key == "Status")
                    {
                        sensorButton.Content = value == "Monitoring" ? "Live temperatures · active" : value;
                    }
                }
            }
            if (sensorWorker != null && sensorWorker.HasExited)
            {
                sensorButton.Content = "Enable live temperatures";
                sensorButton.IsEnabled = true;
            }
        }
        catch (IOException)
        {
        }
        catch (Exception ex)
        {
            status.Text = ex.Message;
        }
    }

    // ---------------------------------------------------------------- --sensor-worker sub-mode (runs elevated)

    private static object SensorProperty(object obj, string name)
    {
        return obj.GetType().GetProperty(name).GetValue(obj, null);
    }

    private static void ReadHardwareSensors(object hardware, Dictionary<string, double> values)
    {
        hardware.GetType().GetMethod("Update").Invoke(hardware, null);
        string type = Convert.ToString(SensorProperty(hardware, "HardwareType"));
        string key = type == "Cpu" ? "CPU package" : (type.StartsWith("Gpu", StringComparison.OrdinalIgnoreCase) ? "GPU temp" : null);
        if (key != null)
        {
            foreach (object sensor in (IEnumerable)SensorProperty(hardware, "Sensors"))
            {
                if (Convert.ToString(SensorProperty(sensor, "SensorType")) != "Temperature")
                {
                    continue;
                }
                object raw = SensorProperty(sensor, "Value");
                if (raw == null)
                {
                    continue;
                }
                string name = Convert.ToString(SensorProperty(sensor, "Name"));
                if (key == "CPU package"
                    && name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("Tctl/Tdie", StringComparison.OrdinalIgnoreCase) < 0
                    && name.IndexOf("Core (Tdie)", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                if (key == "GPU temp"
                    && (name.IndexOf("Memory", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("Hot Spot", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }
                double value = Convert.ToDouble(raw);
                if (value >= 0 && value < 150)
                {
                    values[key] = values.ContainsKey(key) ? Math.Max(values[key], value) : value;
                }
            }
        }
        foreach (object sub in (IEnumerable)SensorProperty(hardware, "SubHardware"))
        {
            ReadHardwareSensors(sub, values);
        }
    }

    private static void WriteSensorReport(string path, string[] lines)
    {
        string temp = path + ".new";
        File.WriteAllLines(temp, lines);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        File.Move(temp, path);
    }

    private static void SensorWorkerMain(string[] args)
    {
        string dir = args[Array.IndexOf(args, "--sensor-dir") + 1];
        string report = args[Array.IndexOf(args, "--sensor-report") + 1];
        int parentId = int.Parse(args[Array.IndexOf(args, "--sensor-parent") + 1]);
        long parentStart = long.Parse(args[Array.IndexOf(args, "--sensor-start") + 1]);
        object computer = null;
        try
        {
            using (Process parent = Process.GetProcessById(parentId))
            {
                if (parent.StartTime.ToUniversalTime().Ticks != parentStart)
                {
                    return;
                }
                AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                {
                    string candidate = Path.Combine(dir, new AssemblyName(e.Name).Name + ".dll");
                    return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
                };
                Assembly library = Assembly.LoadFrom(Path.Combine(dir, "LibreHardwareMonitorLib.dll"));
                Type type = library.GetType("LibreHardwareMonitor.Hardware.Computer", true);
                computer = Activator.CreateInstance(type);
                type.GetProperty("IsCpuEnabled").SetValue(computer, true, null);
                type.GetProperty("IsGpuEnabled").SetValue(computer, true, null);
                type.GetMethod("Open").Invoke(computer, null);
                string bitLocker = ReadBitLocker();
                int tick = 0;
                while (true)
                {
                    if (++tick % 5 == 0)
                    {
                        bitLocker = ReadBitLocker();
                    }
                    Dictionary<string, double> values = new Dictionary<string, double>();
                    foreach (object hardware in (IEnumerable)SensorProperty(computer, "Hardware"))
                    {
                        ReadHardwareSensors(hardware, values);
                    }
                    List<string> lines = new List<string>();
                    foreach (KeyValuePair<string, double> item in values)
                    {
                        lines.Add(item.Key + "=" + item.Value.ToString("0.0", CultureInfo.InvariantCulture));
                    }
                    lines.Add("BitLocker=" + bitLocker);
                    lines.Add("Status=" + (values.Count > 0 ? "Monitoring" : "No supported sensors found"));
                    WriteSensorReport(report, lines.ToArray());
                    if (!parent.WaitForExit(1000))
                    {
                        continue;
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            try
            {
                WriteSensorReport(report, new string[] { "Status=Sensor error: " + (ex.InnerException ?? ex).Message });
            }
            catch
            {
            }
        }
        finally
        {
            if (computer != null)
            {
                try
                {
                    computer.GetType().GetMethod("Close").Invoke(computer, null);
                }
                catch
                {
                }
            }
        }
    }
}
