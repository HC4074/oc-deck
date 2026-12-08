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
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// Part D: Advanced page, memory cleaning, theme, BIOS restart, native interop.
partial class Studio
{
    // ------------------------------------------------------------------
    // Native types
    // ------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)]
    public class Mem
    {
        public uint length = 64;
        public uint load;
        public ulong total;
        public ulong available;
        public ulong p1;
        public ulong p2;
        public ulong v1;
        public ulong v2;
        public ulong e;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Priv
    {
        public uint count;
        public long luid;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CombinePages
    {
        public IntPtr handle;
        public IntPtr pages;
        public ulong flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileCacheInfo
    {
        public UIntPtr current;
        public UIntPtr peak;
        public uint faults;
        public UIntPtr minimum;
        public UIntPtr maximum;
        public UIntPtr currentIncludingTransition;
        public UIntPtr peakIncludingTransition;
        public uint transitionRepurpose;
        public uint flags;
    }

    // ------------------------------------------------------------------
    // P/Invoke
    // ------------------------------------------------------------------

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx([In, Out] Mem m);

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int c, ref int command, int length);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupPrivilegeValue(string s, string n, out long l);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr t, bool d, ref Priv p, uint n, IntPtr a, IntPtr b);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);

    [DllImport("ntdll.dll", EntryPoint = "NtSetSystemInformation")]
    private static extern int SetMemoryInfo(int type, IntPtr data, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetSystemFileCacheSize(IntPtr minimum, IntPtr maximum, uint flags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushFileBuffers(SafeFileHandle handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFirmwareType(out uint firmware);

    // ------------------------------------------------------------------
    // Memory
    // ------------------------------------------------------------------

    private static Mem Read()
    {
        Mem m = new Mem();
        if (!GlobalMemoryStatusEx(m))
        {
            throw new Exception("Cannot read memory status.");
        }
        return m;
    }

    private static void Clean(bool deep)
    {
        IntPtr token;
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 40, out token))
        {
            throw new Exception("Cannot open memory privilege.");
        }
        try
        {
            long luid;
            if (!LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out luid))
            {
                throw new Exception("Privilege unavailable.");
            }
            Priv priv = new Priv { count = 1, luid = luid, flags = 2 };
            if (!(AdjustTokenPrivileges(token, false, ref priv, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0))
            {
                throw new Exception("Administrator access is required.");
            }
            foreach (int command in deep ? new int[] { 2, 4 } : new int[] { 4 })
            {
                int value = command;
                int result = NtSetSystemInformation(80, ref value, 4);
                if (result < 0)
                {
                    throw new Exception("Memory cleanup failed: 0x" + result.ToString("X8"));
                }
            }
        }
        finally
        {
            CloseHandle(token);
        }
    }

    private static void EnableCleanupPrivilege(string name)
    {
        IntPtr token;
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 40, out token))
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        try
        {
            long luid;
            if (!LookupPrivilegeValue(null, name, out luid))
            {
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            Priv priv = new Priv { count = 1, luid = luid, flags = 2 };
            if (!(AdjustTokenPrivileges(token, false, ref priv, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0))
            {
                throw new Exception("Administrator privilege unavailable: " + name);
            }
        }
        finally
        {
            CloseHandle(token);
        }
    }

    private static void MemoryCommand(int command)
    {
        int result = NtSetSystemInformation(80, ref command, 4);
        if (result < 0)
        {
            throw new Exception("Windows returned 0x" + result.ToString("X8"));
        }
    }

    private static void MemoryStructure<T>(int type, T value)
    {
        int size = Marshal.SizeOf(typeof(T));
        IntPtr data = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(value, data, false);
            int result = SetMemoryInfo(type, data, size);
            if (result < 0)
            {
                throw new Exception("Windows returned 0x" + result.ToString("X8"));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(data);
        }
    }

    private static void TrimFileCache()
    {
        EnableCleanupPrivilege("SeIncreaseQuotaPrivilege");
        UIntPtr unlimited = new UIntPtr(ulong.MaxValue);
        MemoryStructure(21, new FileCacheInfo { minimum = unlimited, maximum = unlimited });
        if (!SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0))
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private static void FlushVolumes()
    {
        List<string> failed = new List<string>();
        int flushed = 0;
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (!(drive.DriveType == DriveType.Fixed && drive.IsReady))
            {
                continue;
            }
            using (SafeFileHandle handle = CreateFile("\\\\.\\" + drive.Name.TrimEnd('\\'), 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (!(!handle.IsInvalid && FlushFileBuffers(handle)))
                {
                    failed.Add(drive.Name + " (" + Marshal.GetLastWin32Error() + ")");
                }
                else
                {
                    flushed++;
                }
            }
        }
        if (failed.Count > 0)
        {
            throw new Exception("Unavailable volumes: " + string.Join(", ", failed));
        }
        if (flushed == 0)
        {
            throw new Exception("No fixed volumes available.");
        }
    }

    private static List<string> ExecuteCleanup(Action<int> run)
    {
        List<string> results = new List<string>();
        for (int i = 0; i < CleanupNames.Length; i++)
        {
            try
            {
                run(i);
                results.Add("OK | " + CleanupNames[i]);
            }
            catch (Exception ex)
            {
                results.Add("Unavailable | " + CleanupNames[i] + ": " + ex.Message);
            }
        }
        return results;
    }

    private static List<string> CleanAllMemory()
    {
        EnableCleanupPrivilege("SeProfileSingleProcessPrivilege");
        List<string> results = ExecuteCleanup(i =>
        {
            switch (i)
            {
                case 0:
                    MemoryCommand(2);
                    break;
                case 1:
                    TrimFileCache();
                    break;
                case 2:
                    FlushVolumes();
                    break;
                case 3:
                    {
                        int result = SetMemoryInfo(155, IntPtr.Zero, 0);
                        if (result < 0)
                        {
                            throw new Exception("Windows returned 0x" + result.ToString("X8"));
                        }
                        break;
                    }
                case 4:
                    MemoryStructure(130, new CombinePages());
                    break;
                case 5:
                    MemoryCommand(3);
                    break;
                case 6:
                    MemoryCommand(4);
                    break;
            }
        });
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return results;
    }

    private static void TestCleanup()
    {
        if (!(Marshal.SizeOf(typeof(FileCacheInfo)) == 64 && Marshal.SizeOf(typeof(CombinePages)) == 24 && Marshal.SizeOf(typeof(Priv)) == 16))
        {
            throw new Exception("Native layout failed.");
        }
        List<int> order = new List<int>();
        List<string> results = ExecuteCleanup(i =>
        {
            order.Add(i);
            if (i == 2)
            {
                throw new Exception("Mock unavailable volume");
            }
        });
        if (!(order.Count == 7 && order[6] == 6 && results[2].StartsWith("Unavailable") && results[6].StartsWith("OK")))
        {
            throw new Exception("Cleanup continuation test failed.");
        }
    }

    // ------------------------------------------------------------------
    // Advanced page
    // ------------------------------------------------------------------

    private static void SetupAdvancedPage()
    {
        Button arrow = (Button)w.FindName("AdvancedArrow");
        StackPanel root = (StackPanel)arrow.Parent;
        standardPage = new StackPanel();
        int index = root.Children.IndexOf(arrow) + 1;
        while (root.Children.Count > index)
        {
            UIElement child = root.Children[index];
            root.Children.RemoveAt(index);
            standardPage.Children.Add(child);
        }
        root.Children.Add(standardPage);
        advancedPage = new StackPanel { Visibility = Visibility.Collapsed, MinHeight = 380 };
        root.Children.Add(advancedPage);
        BuildAdvanced(w, advancedPage);
    }

    private static void OpenAdvanced()
    {
        if (busy)
        {
            return;
        }
        advancedVisible = !advancedVisible;
        standardPage.Visibility = advancedVisible ? Visibility.Collapsed : Visibility.Visible;
        advancedPage.Visibility = advancedVisible ? Visibility.Visible : Visibility.Collapsed;
        Button arrow = (Button)w.FindName("AdvancedArrow");
        ((System.Windows.Shapes.Path)arrow.Content).Data = Geometry.Parse(advancedVisible ? "M6,0 L1,5 L6,10" : "M0,0 L5,5 L0,10");
        arrow.ToolTip = advancedVisible ? "Back to CPU / GPU" : "Advanced options";
    }

    private static void BuildAdvanced(Window dialog, StackPanel panel)
    {
        panel.Children.Clear();
        Button nvidia = new Button
        {
            Content = "NVIDIA",
            Background = Color("#454B53"),
            BorderBrush = Color("#858C95"),
            FontWeight = FontWeights.Normal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Width = 240,
            FontSize = 14,
            Margin = new Thickness(0, 6, 0, 14)
        };
        panel.Children.Add(nvidia);

        string dir = Path.Combine(ToolsRoot, "NVIDIA Profile Inspector");
        Func<string> find = () => Directory.Exists(dir)
            ? Directory.GetFiles(dir, "nvidiaProfileInspector.exe", SearchOption.AllDirectories).FirstOrDefault()
            : null;

        Button inspector = new Button
        {
            Content = "Profile Inspector",
            ToolTip = find() != null ? "Launch NVIDIA Profile Inspector" : "Download and launch NVIDIA Profile Inspector",
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(18, 11, 18, 11)
        };
        inspectorLaunch = inspector;
        panel.Children.Add(inspector);
        AddMw4Button(panel, inspector);

        TextBlock progress = new TextBlock
        {
            Foreground = Color("#A9ACB3"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 14, 0, 20)
        };
        panel.Children.Add(progress);

        Canvas ring = new Canvas
        {
            Width = 36,
            Height = 36,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 0, 18),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform()
        };
        for (int i = 0; i < 12; i++)
        {
            double angle = Math.PI * 2 * i / 12;
            System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse
            {
                Width = 4,
                Height = 4,
                Fill = Color("#CBD0D8"),
                Opacity = 0.15 + 0.85 * i / 11
            };
            Canvas.SetLeft(dot, 16 + 14 * Math.Cos(angle));
            Canvas.SetTop(dot, 16 + 14 * Math.Sin(angle));
            ring.Children.Add(dot);
        }
        ((RotateTransform)ring.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2))
        {
            RepeatBehavior = RepeatBehavior.Forever
        });
        panel.Children.Add(ring);

        inspector.Click += async (s, e) =>
        {
            if (inspectorPreparing)
            {
                return;
            }
            inspectorPreparing = true;
            inspector.IsEnabled = false;
            ((Button)w.FindName("AdvancedArrow")).IsEnabled = false;
            ring.Visibility = Visibility.Visible;
            try
            {
                try
                {
                    string exe = find();
                    if (exe == null)
                    {
                        Directory.CreateDirectory(dir);
                        string downloads = Path.Combine(ToolsRoot, "Downloads");
                        Directory.CreateDirectory(downloads);
                        string zip = Path.Combine(downloads, "nvidiaProfileInspector.zip");
                        string part = zip + ".part";
                        try
                        {
                            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                            using (WebClient client = new WebClient())
                            {
                                client.Headers["User-Agent"] = "OCDeck/1.0";
                                client.DownloadProgressChanged += (sender, args) =>
                                {
                                    progress.Text = "Downloading · " + args.ProgressPercentage + "%";
                                };
                                await client.DownloadFileTaskAsync(new Uri("https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/v3.0.2.1/nvidiaProfileInspector.zip"), part);
                            }
                            if (Hash(part) != "88DCF3514111E8DE630688467C03C36D8C2A8AD9EBC8073F27C069F82B75BB40")
                            {
                                throw new Exception("Download verification failed.");
                            }
                            File.Copy(part, zip, true);
                        }
                        finally
                        {
                            if (File.Exists(part))
                            {
                                File.Delete(part);
                            }
                        }
                        progress.Text = "Extracting…";
                        await Task.Run(() => Unpack(zip, dir));
                        progress.Text = "Setting up…";
                        exe = find();
                        if (exe == null)
                        {
                            throw new Exception("Inspector executable missing.");
                        }
                    }
                    CheckExe(exe);
                    Process.Start(new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = Path.GetDirectoryName(exe),
                        UseShellExecute = true
                    });
                    progress.Text = "NVIDIA Profile Inspector opened.";
                    inspector.ToolTip = "Launch NVIDIA Profile Inspector";
                }
                catch (Exception ex)
                {
                    progress.Text = ex.Message;
                }
            }
            finally
            {
                inspectorPreparing = false;
                inspector.IsEnabled = true;
                ((Button)w.FindName("AdvancedArrow")).IsEnabled = true;
                ring.Visibility = Visibility.Collapsed;
                UpdateLaunchState();
            }
        };
    }

    // ------------------------------------------------------------------
    // Theme
    // ------------------------------------------------------------------

    private static Brush DarkBlueBackground(double width, double height)
    {
        double scale = 1;
        PresentationSource source = PresentationSource.FromVisual(w);
        if (source != null)
        {
            scale = source.CompositionTarget.TransformToDevice.M11;
        }
        int pixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
        int pixelHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
        byte[] pixels = new byte[pixelWidth * pixelHeight * 4];
        uint seed = 71837;
        for (int y = 0; y < pixelHeight; y++)
        {
            for (int x = 0; x < pixelWidth; x++)
            {
                double t = (double)x / Math.Max(1, pixelWidth - 1);
                t = t * t * (3 - 2 * t);
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                double noise = (seed & 65535) / 65535.0 - 0.5;
                int index = (y * pixelWidth + x) * 4;
                pixels[index] = (byte)Math.Max(0.0, Math.Min(255.0, Math.Round(40 - 23 * t + noise)));
                pixels[index + 1] = (byte)Math.Max(0.0, Math.Min(255.0, Math.Round(17 - 10 * t + noise)));
                pixels[index + 2] = (byte)Math.Max(0.0, Math.Min(255.0, Math.Round(4 - 2 * t + noise)));
                pixels[index + 3] = 255;
            }
        }
        BitmapSource bitmap = BitmapSource.Create(pixelWidth, pixelHeight, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, pixels, pixelWidth * 4);
        bitmap.Freeze();
        ImageBrush brush = new ImageBrush(bitmap) { Stretch = Stretch.Fill };
        brush.Freeze();
        return brush;
    }

    private static void ApplyDarkBlueTheme()
    {
        w.Background = DarkBlueBackground(540, 800);
        w.SizeChanged += (s, e) =>
        {
            w.Background = DarkBlueBackground(Math.Max(1.0, w.ActualWidth), Math.Max(1.0, w.ActualHeight));
        };
    }

    private static void SmoothButtonEdges()
    {
        ControlTemplate template = new ControlTemplate(typeof(Button));
        FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
        FrameworkElementFactory chrome = new FrameworkElementFactory(typeof(SmoothButtonChrome));
        chrome.SetValue(UIElement.SnapsToDevicePixelsProperty, false);
        chrome.SetBinding(SmoothButtonChrome.FillProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        chrome.SetBinding(SmoothButtonChrome.OutlineProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        grid.AppendChild(chrome);
        FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
        FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        grid.AppendChild(border);
        template.VisualTree = grid;
        Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.8));
        template.Triggers.Add(hover);
        Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5));
        template.Triggers.Add(disabled);
        Style style = new Style(typeof(Button), (Style)w.Resources[typeof(Button)]);
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        w.Resources[typeof(Button)] = style;
    }

    // ------------------------------------------------------------------
    // BIOS restart
    // ------------------------------------------------------------------

    private static async Task RestartBios()
    {
        if (busy)
        {
            return;
        }
        if (MessageBox.Show("Restart into BIOS now? Save your work before continuing.", "Restart to BIOS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }
        Button button = (Button)w.FindName("Bios");
        button.IsEnabled = false;
        try
        {
            try
            {
                status.Text = "Approve Windows administrator access to restart into BIOS.";
                using (Process shutdown = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "shutdown.exe"), "/r /fw /t 0")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                }))
                {
                    await Task.Run(() => shutdown.WaitForExit());
                    if (shutdown.ExitCode != 0)
                    {
                        status.Text = string.Concat(new object[]
                        {
                            "Windows could not restart into firmware: ",
                            new System.ComponentModel.Win32Exception(shutdown.ExitCode).Message,
                            " (",
                            shutdown.ExitCode,
                            ")."
                        });
                        return;
                    }
                }
                status.Text = "BIOS restart requested.";
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                status.Text = ex.NativeErrorCode == 1223 ? "BIOS restart cancelled." : "BIOS restart failed: " + ex.Message;
            }
            catch (Exception ex)
            {
                status.Text = "BIOS restart failed: " + ex.Message;
            }
        }
        finally
        {
            button.IsEnabled = true;
        }
    }
}

// ----------------------------------------------------------------------
// Top-level helper controls
// ----------------------------------------------------------------------

class CenteredTabs : WrapPanel
{
    protected override Size ArrangeOverride(Size size)
    {
        List<UIElement> row = new List<UIElement>();
        double width = 0;
        double height = 0;
        double y = 0;
        Action flush = () =>
        {
            double x = Math.Max(0.0, (size.Width - width) / 2);
            foreach (UIElement item in row)
            {
                item.Arrange(new Rect(x, y, item.DesiredSize.Width, height));
                x += item.DesiredSize.Width;
            }
            y += height;
            row.Clear();
            width = height = 0;
        };
        foreach (UIElement child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }
            Size desired = child.DesiredSize;
            if (row.Count > 0 && width + desired.Width > size.Width)
            {
                flush();
            }
            row.Add(child);
            width += desired.Width;
            height = Math.Max(height, desired.Height);
        }
        if (row.Count > 0)
        {
            flush();
        }
        return size;
    }
}

class SmoothButtonChrome : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(SmoothButtonChrome), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OutlineProperty = DependencyProperty.Register("Outline", typeof(Brush), typeof(SmoothButtonChrome), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }
        double scale = 1;
        PresentationSource source = PresentationSource.FromVisual(this);
        if (source != null)
        {
            scale = source.CompositionTarget.TransformToDevice.M11;
        }
        double factor = 3 * scale;
        DrawingVisual visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            Brush fill = (Brush)GetValue(FillProperty);
            Brush outline = (Brush)GetValue(OutlineProperty);
            context.DrawRoundedRectangle(fill, outline != null ? new Pen(outline, 1) : null, new Rect(0.5, 0.5, width - 1, height - 1), 7.5, 7.5);
        }
        RenderTargetBitmap bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * factor), (int)Math.Ceiling(height * factor), 96 * factor, 96 * factor, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        dc.DrawImage(bitmap, new Rect(0, 0, bitmap.PixelWidth / factor, bitmap.PixelHeight / factor));
    }
}
