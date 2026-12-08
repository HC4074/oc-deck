// Part F: custom additions on top of the original OC deck.
//  - CPU/GPU as one tab bar: sharp edges, no outline, shaded fill on the selected tab,
//    slanted 8 degrees only where the two tabs meet; unselected tab barely visible.
//  - Faint dot grid behind the window content.
//  - MW4 preset button on the Advanced page.
//  - MVolt+ in the GPU tool list (see FindTool / LaunchTool / SelectTool / ShowCategory).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

partial class Studio
{
    const double TabSlantDeg = 8;
    const string TabTemplateXaml =
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
        "<Grid Background='Transparent'>" +
        "<Border x:Name='bg' Background='Transparent' BorderThickness='0'/>" +
        "<ContentPresenter x:Name='cp' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>" +
        "</Grid></ControlTemplate>";

    static bool gpuTabSelected;

    static Brush Frozen(string hex)
    {
        Brush b = (Brush)new BrushConverter().ConvertFromString(hex);
        b.Freeze();
        return b;
    }

    // Called once from SetupTools, before the first ShowCategory.
    private static void SetupTabBar()
    {
        Button cpu = (Button)w.FindName("CpuTab");
        Button gpu = (Button)w.FindName("GpuTab");
        Grid grid = (Grid)cpu.Parent;
        Panel host = (Panel)grid.Parent;

        int index = host.Children.IndexOf(grid);
        Thickness outer = grid.Margin;
        host.Children.Remove(grid);
        Border track = new Border();
        track.Margin = outer;
        track.Padding = new Thickness(0);
        track.CornerRadius = new CornerRadius(0);
        track.Background = Brushes.Transparent;
        track.BorderThickness = new Thickness(0);
        track.SnapsToDevicePixels = true;
        grid.Margin = new Thickness(0);
        track.Child = grid;
        host.Children.Insert(index, track);

        ControlTemplate template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(TabTemplateXaml);
        foreach (Button b in new Button[] { cpu, gpu })
        {
            b.Margin = new Thickness(0);
            b.Height = 36;
            b.FocusVisualStyle = null;
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Template = template;
            b.MouseEnter += delegate { RefreshTabs(); };
            b.MouseLeave += delegate { RefreshTabs(); };
            b.SizeChanged += delegate { RefreshTabs(); };
        }
    }

    // Called from ShowCategory after it sets the selected tab.
    private static void RefreshTabs(bool gpu)
    {
        gpuTabSelected = gpu;
        RefreshTabs();
    }

    private static void RefreshTabs()
    {
        Button[] tabs = new Button[] { (Button)w.FindName("CpuTab"), (Button)w.FindName("GpuTab") };
        foreach (Button b in tabs)
        {
            b.ApplyTemplate();
            Border bg = b.Template.FindName("bg", b) as Border;
            ContentPresenter cp = b.Template.FindName("cp", b) as ContentPresenter;
            if (bg == null || cp == null) continue;
            // Straight outer edges, one shared slanted edge in the middle
            bool left = b == tabs[0];
            double h = b.ActualHeight, width = b.ActualWidth;
            double d = h * Math.Tan(TabSlantDeg * Math.PI / 180) / 2;
            bg.Margin = left ? new Thickness(0, 0, -d, 0) : new Thickness(-d, 0, 0, 0);
            if (width > 0 && h > 0)
            {
                double W = width + d;
                Point[] pts = left
                    ? new Point[] { new Point(0, 0), new Point(W - 2 * d, 0), new Point(W, h), new Point(0, h) }
                    : new Point[] { new Point(0, 0), new Point(W, 0), new Point(W, h), new Point(2 * d, h) };
                StreamGeometry geo = new StreamGeometry();
                using (StreamGeometryContext ctx = geo.Open())
                {
                    ctx.BeginFigure(pts[0], true, true);
                    ctx.PolyLineTo(new Point[] { pts[1], pts[2], pts[3] }, false, false);
                }
                geo.Freeze();
                bg.Clip = geo;
            }
            bool selected = left != gpuTabSelected;
            if (selected)
            {
                bg.Background = new LinearGradientBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x3C, 0x52), System.Windows.Media.Color.FromRgb(0x19, 0x2B, 0x43), 90);
                TextElement.SetForeground(cp, Frozen("#F0F4FA"));
            }
            else
            {
                bg.Background = Brushes.Transparent;
                TextElement.SetForeground(cp, b.IsMouseOver ? Frozen("#5E6B7B") : Frozen("#2E3A49"));
            }
        }
    }

    // Faint dot grid (12px, ~1px dots) fading out toward the bottom. Called from Main before the window shows.
    private static void AddDotGrid()
    {
        UIElement content = w.Content as UIElement;
        if (content == null) return;

        DrawingGroup tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 12, 12))));
        tile.Children.Add(new GeometryDrawing(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x16, 0xDC, 0xF4, 0xFF)), null,
            new EllipseGeometry(new Point(6, 6), 1.0, 1.0)));
        DrawingBrush dots = new DrawingBrush(tile);
        dots.TileMode = TileMode.Tile;
        dots.Viewport = new Rect(0, 0, 12, 12);
        dots.ViewportUnits = BrushMappingMode.Absolute;
        dots.Stretch = Stretch.None;
        dots.Freeze();

        LinearGradientBrush fade = new LinearGradientBrush();
        fade.StartPoint = new Point(0, 0);
        fade.EndPoint = new Point(0, 1);
        fade.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xBF, 0, 0, 0), 0));
        fade.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0, 0, 0), 0.76));
        fade.Freeze();

        System.Windows.Shapes.Rectangle layer = new System.Windows.Shapes.Rectangle();
        layer.Fill = dots;
        layer.OpacityMask = fade;
        layer.IsHitTestVisible = false;
        layer.SnapsToDevicePixels = true;

        w.Content = null;
        Grid host = new Grid();
        host.Children.Add(layer);
        host.Children.Add(content);
        w.Content = host;
    }

    // ---- MW4 preset (Advanced page, under Profile Inspector) ----
    private static void AddMw4Button(StackPanel panel, Button inspector)
    {
        Button mw4 = new Button
        {
            Content = "MW4",
            HorizontalAlignment = inspector.HorizontalAlignment,
            Padding = inspector.Padding,
            Margin = new Thickness(0, 10, 0, 0),
            ToolTip = "Call of Duty MW4 preset: installs game config, imports NVIDIA profile, turns off Resizable BAR and Above 4G Decoding in BIOS"
        };
        // Same size as Profile Inspector (the page is built while hidden, so follow its live size)
        mw4.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = inspector });
        mw4.SetBinding(FrameworkElement.HeightProperty, new System.Windows.Data.Binding("ActualHeight") { Source = inspector });
        AutomationProperties.SetAutomationId(mw4, "Mw4Preset");
        mw4.Click += delegate { RunMw4(); };
        panel.Children.Insert(panel.Children.IndexOf(inspector) + 1, mw4);
    }

    private static void RunMw4()
    {
        string script = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MW4", "mw4-apply.ps1");
        if (!File.Exists(script))
        {
            MessageBox.Show(w, "MW4 files are missing:\n" + script, "OC deck", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        MessageBoxResult ok = MessageBox.Show(w,
            "MW4 preset will:\n\n" +
            "  1. Install the MW4 game config (current one is backed up)\n" +
            "  2. Open Profile Inspector with the MW4 NVIDIA profile\n" +
            "  3. Turn OFF Resizable BAR and Above 4G Decoding in the BIOS\n\n" +
            "You'll confirm the BIOS changes before they're written.\n" +
            "Needs administrator rights. Continue?",
            "OC deck - MW4", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"");
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WorkingDirectory = System.IO.Path.GetDirectoryName(script);
            Process.Start(psi);
        }
        catch (System.ComponentModel.Win32Exception) { /* UAC declined */ }
    }

    // ---- Specs rows at the top of "System info" ----
    // Two columns, same grid as the status rows below; short values, full text on hover
    static readonly string[] SpecNames = new string[] { "CPU", "GPU", "Memory", "Board", "BIOS", "Storage", "OS" };

    private static UIElement BuildSpecs()
    {
        StackPanel panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        Grid grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        panel.Children.Add(grid);
        Dictionary<string, TextBlock> fields = new Dictionary<string, TextBlock>();
        for (int i = 0; i < SpecNames.Length; i++)
        {
            string name = SpecNames[i];
            if (i % 2 == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            DockPanel cell = new DockPanel { Margin = new Thickness(0, 0, 8, 9), LastChildFill = true };
            TextBlock label = new TextBlock
            {
                Text = name,
                Foreground = Color("#A9ACB3"),
                FontSize = 10,
                Width = 72,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(label, Dock.Left);
            cell.Children.Add(label);
            TextBlock value = new TextBlock
            {
                Text = "Checking…",
                Foreground = Color("#E9ECF4"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            cell.Children.Add(value);
            fields[name] = value;
            Grid.SetRow(cell, i / 2);
            Grid.SetColumn(cell, i % 2);
            grid.Children.Add(cell);
        }
        // Thin divider between specs and the status grid
        panel.Children.Add(new Border { Height = 1, Background = Color("#1C2735"), Margin = new Thickness(0, 2, 8, 2) });

        w.Loaded += async (s, e) =>
        {
            Dictionary<string, string> specs = await System.Threading.Tasks.Task.Run(() => ReadSpecs());
            foreach (string name in SpecNames)
            {
                string v;
                if (!specs.TryGetValue(name, out v) || string.IsNullOrWhiteSpace(v)) v = "Unavailable";
                fields[name].Text = v;
                string tip;
                fields[name].ToolTip = specs.TryGetValue(name + "#tip", out tip) ? tip : v;
            }
        };
        return panel;
    }

    static string Str(Dictionary<string, object> row, string key)
    {
        object v;
        return row.TryGetValue(key, out v) && v != null ? v.ToString().Trim() : "";
    }

    static string Vendor(string raw)
    {
        string r = raw.Trim();
        string l = r.ToLowerInvariant();
        if (l.StartsWith("asustek") || l == "asus") return "ASUS";
        if (l.StartsWith("micro-star")) return "MSI";
        if (l.StartsWith("gigabyte")) return "Gigabyte";
        if (l.StartsWith("asrock")) return "ASRock";
        if (l.StartsWith("g skill") || l.StartsWith("g.skill")) return "G.Skill";
        if (l.StartsWith("corsair")) return "Corsair";
        if (l.StartsWith("kingston")) return "Kingston";
        if (l.StartsWith("crucial") || l.StartsWith("micron")) return "Crucial";
        if (l.StartsWith("samsung")) return "Samsung";
        if (l.StartsWith("sk hynix") || l.StartsWith("hynix")) return "SK hynix";
        if (l.StartsWith("teamgroup") || l.StartsWith("team group")) return "TeamGroup";
        return r;
    }

    static string Bytes(double b)
    {
        if (b >= 1e12) return (b / 1e12).ToString("0.#") + " TB";
        return Math.Round(b / 1e9).ToString("0") + " GB";
    }

    private static Dictionary<string, string> ReadSpecs()
    {
        Dictionary<string, string> r = new Dictionary<string, string>();
        try
        {
            // CPU: drop "Processor" and "NN-Core" noise (cores/threads are already shown below)
            foreach (Dictionary<string, object> cpu in InfoQuery(@"root\CIMV2", "SELECT Name FROM Win32_Processor"))
            {
                string n = System.Text.RegularExpressions.Regex.Replace(Str(cpu, "Name"), @"\s+\d+-Core|\s+Processor|\(R\)|\(TM\)", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                n = System.Text.RegularExpressions.Regex.Replace(n, @"^\s*(AMD|Intel)\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                r["CPU"] = System.Text.RegularExpressions.Regex.Replace(n, @"\s{2,}", " ").Trim();
                r["CPU#tip"] = Str(cpu, "Name");
                break;
            }

            // GPU: active PCI adapters; VRAM from the display class registry (WMI caps it at 4 GB)
            Dictionary<string, long> vram = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (Microsoft.Win32.RegistryKey cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            try
                            {
                                using (Microsoft.Win32.RegistryKey k = cls.OpenSubKey(sub))
                                {
                                    if (k == null) continue;
                                    string desc = k.GetValue("DriverDesc") as string;
                                    object q = k.GetValue("HardwareInformation.qwMemorySize");
                                    if (desc != null && q != null) vram[desc] = Convert.ToInt64(q);
                                }
                            }
                            catch { }
                        }
                }
            }
            catch { }
            // Dedicated cards first; built-in graphics only shown when there is no dedicated card
            List<string> dedicated = new List<string>(), integrated = new List<string>(), gpusFull = new List<string>();
            foreach (Dictionary<string, object> g in InfoQuery(@"root\CIMV2", "SELECT Name, PNPDeviceID FROM Win32_VideoController"))
            {
                if (!Str(g, "PNPDeviceID").StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) continue;
                string n = Str(g, "Name");
                long mem;
                bool hasMem = vram.TryGetValue(n, out mem) && mem > 0;
                string size = !hasMem ? "" : mem >= 1073741824L ? " · " + Math.Round(mem / 1073741824.0, MidpointRounding.AwayFromZero) + " GB" : " · " + (mem / 1048576) + " MB";
                bool builtIn = System.Text.RegularExpressions.Regex.IsMatch(n, @"^(AMD\s+)?Radeon(\(TM\))?\s+Graphics$|Intel.*\b(UHD|Iris|HD)\b.*Graphics|Intel.*Arc(\(TM\))?\s+Graphics$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                    || (hasMem && mem < 1610612736L);
                string shortName = System.Text.RegularExpressions.Regex.Replace(n, @"\(TM\)|\(R\)", "");
                shortName = System.Text.RegularExpressions.Regex.Replace(shortName, @"NVIDIA\s+|GeForce\s+|^AMD\s+|Radeon\s+(?=RX|Pro|VII)|^Intel\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                (builtIn ? integrated : dedicated).Add((shortName != "" ? shortName : n) + size);
                gpusFull.Add(n + size + (builtIn ? " (built-in)" : ""));
            }
            r["GPU"] = string.Join(" + ", dedicated.Count > 0 ? dedicated : integrated);
            r["GPU#tip"] = string.Join("\n", gpusFull);

            // Memory: total, type-speed, sticks, vendor
            List<Dictionary<string, object>> sticks = InfoQuery(@"root\CIMV2", "SELECT Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType, Manufacturer, PartNumber FROM Win32_PhysicalMemory");
            if (sticks.Count > 0)
            {
                double total = 0;
                long speed = 0;
                HashSet<long> sizes = new HashSet<long>();
                HashSet<string> vendors = new HashSet<string>();
                HashSet<string> parts = new HashSet<string>();
                int type = 0;
                foreach (Dictionary<string, object> m in sticks)
                {
                    long cap = 0;
                    long.TryParse(Str(m, "Capacity"), out cap);
                    total += cap;
                    sizes.Add(cap);
                    long sp = 0;
                    if (!long.TryParse(Str(m, "ConfiguredClockSpeed"), out sp) || sp == 0) long.TryParse(Str(m, "Speed"), out sp);
                    speed = Math.Max(speed, sp);
                    int t;
                    if (int.TryParse(Str(m, "SMBIOSMemoryType"), out t)) type = t;
                    if (Str(m, "Manufacturer") != "") vendors.Add(Vendor(Str(m, "Manufacturer")));
                    if (Str(m, "PartNumber") != "") parts.Add(Str(m, "PartNumber"));
                }
                string kind = type == 34 ? "DDR5" : type == 26 ? "DDR4" : type == 24 ? "DDR3" : "";
                string s = Math.Round(total / 1073741824.0) + " GB";
                if (kind != "" || speed > 0) s += " " + (kind != "" ? kind : "") + (speed > 0 ? (kind != "" ? "-" : "") + speed + (kind == "" ? " MT/s" : "") : "");
                r["Memory"] = s;
                if (sizes.Count == 1) s += " · " + sticks.Count + "×" + Math.Round(sizes.First() / 1073741824.0) + " GB";
                if (vendors.Count > 0) s += " · " + string.Join("/", vendors);
                r["Memory#tip"] = s + (parts.Count > 0 ? "\n" + string.Join(", ", parts) : "");
            }

            // Motherboard + BIOS
            foreach (Dictionary<string, object> b in InfoQuery(@"root\CIMV2", "SELECT Manufacturer, Product FROM Win32_BaseBoard"))
            {
                r["Board#tip"] = (Vendor(Str(b, "Manufacturer")) + " " + Str(b, "Product")).Trim();
                string board = System.Text.RegularExpressions.Regex.Replace(Str(b, "Product"), @"^ROG\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                r["Board"] = board != "" ? board : r["Board#tip"];
                break;
            }
            foreach (Dictionary<string, object> b in InfoQuery(@"root\CIMV2", "SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
            {
                string date = Str(b, "ReleaseDate");
                date = date.Length >= 8 ? date.Substring(0, 4) + "-" + date.Substring(4, 2) + "-" + date.Substring(6, 2) : "";
                r["BIOS"] = Str(b, "SMBIOSBIOSVersion") + (date != "" ? " · " + date : "");
                break;
            }

            // Storage: fixed drives only
            List<string> disks = new List<string>(), diskSizes = new List<string>();
            foreach (Dictionary<string, object> d in InfoQuery(@"root\CIMV2", "SELECT Model, Size, MediaType FROM Win32_DiskDrive"))
            {
                if (!Str(d, "MediaType").StartsWith("Fixed", StringComparison.OrdinalIgnoreCase)) continue;
                string model = Str(d, "Model");
                double size = 0;
                double.TryParse(Str(d, "Size"), out size);
                disks.Add(size > 0 ? model + " · " + Bytes(size) : model);
                if (size > 0) diskSizes.Add(Bytes(size));
            }
            r["Storage"] = diskSizes.Count > 0 ? string.Join(" + ", diskSizes) : string.Join(" + ", disks);
            r["Storage#tip"] = string.Join("\n", disks);

            // OS
            string caption = "";
            foreach (Dictionary<string, object> o in InfoQuery(@"root\CIMV2", "SELECT Caption FROM Win32_OperatingSystem"))
            {
                caption = Str(o, "Caption");
                break;
            }
            if (caption.StartsWith("Microsoft ")) caption = caption.Substring(10);
            using (Microsoft.Win32.RegistryKey nt = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                if (nt != null)
                {
                    string ver = nt.GetValue("DisplayVersion") as string;
                    string build = nt.GetValue("CurrentBuild") as string;
                    object ubr = nt.GetValue("UBR");
                    r["OS"] = (caption + (ver != null ? " " + ver : "")).Trim();
                    r["OS#tip"] = (r["OS"] + (build != null ? " · build " + build + (ubr != null ? "." + ubr : "") : "")).Trim();
                }
                else r["OS"] = caption;
            }
        }
        catch { }
        return r;
    }

    // ---- MVolt+ (GPU list) ----
    // No public download: installs from the copy shipped next to OC deck (tools\mVolt+\mVolt+.exe).
    private static void InstallMvolt(string dir)
    {
        string source = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "mVolt+", "mVolt+.exe");
        if (!File.Exists(source))
            source = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "mVolt+.exe");
        if (!File.Exists(source))
            throw new Exception("mVolt+.exe not found. Put it in tools\\mVolt+ next to OC deck.");
        CheckExe(source);
        File.Copy(source, System.IO.Path.Combine(dir, "mVolt+.exe"), true);
    }
}
