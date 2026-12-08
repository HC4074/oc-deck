// Part A: Studio fields (+ static initializers), Main and its lambdas, Args, Engine,
// Number, Refresh, Color, SetupWindowIcons.
using System;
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
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Management;
using System.IO.Compression;
using System.Windows.Automation;

partial class Studio
{
    static Window w;
    static TextBlock ram;
    static TextBlock status;
    static TextBlock preview;
    static TextBlock hint;
    static ComboBox mode;
    static TextBox memory;
    static TextBox duration;
    static TextBox limit;
    static TextBox custom;
    static WrapPanel tests;
    static string tool = "y-cruncher";
    static bool busy = false;
    static string ToolsRoot = "C:\\OC";
    static string[] Names = new string[]
    {
        "y-cruncher",
        "TestMem5",
        "RAM Test Pro",
        "AIDA64",
        "MSI Afterburner",
        "OCCT",
        "ZenTimings Beta",
        "HWiNFO64",
        "MoreClockTool",
        "Vulkan Memory Test",
        "Ryzen SDT",
        "GPU-Z",
        "MVolt+"
    };
    static string[] Websites = new string[]
    {
        "https://www.numberworld.org/y-cruncher/",
        "https://github.com/CoolCmd/TestMem5",
        "https://pcstonks.com/en/ram-test-pro",
        "https://www.aida64.com/downloads",
        "https://www.msi.com/Landing/Afterburner",
        "https://www.ocbase.com/download-personal",
        "https://github.com/irusanov/ZenTimings/releases/tag/v141.704",
        "https://www.hwinfo.com/download/",
        "https://www.igorslab.de/en/download-area-new-version-of-morepowertool-mpt-and-final-release-of-redbioseditor-rbe/",
        "https://github.com/GpuZelenograd/memtest_vulkan",
        "https://github.com/irusanov/SMUDebugTool",
        "https://www.techpowerup.com/download/techpowerup-gpu-z/",
        "C:\\OC\\MVolt+"
    };
    static Button inspectorLaunch;
    static bool inspectorPreparing;
    static StackPanel standardPage;
    static StackPanel advancedPage;
    static bool advancedVisible;
    static string[] CleanupNames = new string[]
    {
        "Working sets",
        "System file cache",
        "Modified file cache",
        "Registry cache",
        "Combined pages",
        "Modified pages",
        "Standby list"
    };
    static Dictionary<string, TextBlock> infoFields = new Dictionary<string, TextBlock>();
    static bool infoReading;
    static Grid infoGrid;
    static Process sensorWorker;
    static string sensorReport;
    static Button sensorButton;
    static bool sensorStarting;
    static bool AutoSensorStart = true;

    static void SetupWindowIcons()
    {
        foreach (string name in new string[] { "Minimize", "CloseApp" })
        {
            bool close = name == "CloseApp";
            Button button = (Button)w.FindName(name);
            button.Width = 36;
            button.Height = 28;
            button.Padding = new Thickness(0);
            button.Margin = new Thickness(3, 0, 0, 0);
            button.VerticalAlignment = VerticalAlignment.Center;
            button.ToolTip = close ? "Close" : "Minimize";
            AutomationProperties.SetName(button, close ? "Close" : "Minimize");
            Canvas canvas = new Canvas
            {
                Width = 16,
                Height = 16,
                SnapsToDevicePixels = false,
                UseLayoutRounding = false
            };
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(close ? "M4,4 L12,12 M12,4 L4,12" : "M3.5,8.5 L12.5,8.5"),
                Stroke = Color("#AAB5C4"),
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                SnapsToDevicePixels = false
            };
            canvas.Children.Add(icon);
            button.Content = canvas;
            button.Background = Brushes.Transparent;
            button.BorderBrush = Brushes.Transparent;
            button.MouseEnter += (s, e) =>
            {
                button.Background = Color(close ? "#3A2029" : "#1C2838");
                button.BorderBrush = Color(close ? "#673443" : "#334255");
                icon.Stroke = Color(close ? "#FFC3CF" : "#F0F4FA");
            };
            button.MouseLeave += (s, e) =>
            {
                button.Background = Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;
                icon.Stroke = Color("#AAB5C4");
            };
        }
    }

    static string Engine()
    {
        string path = FindTool("y-cruncher");
        if (path == null)
            throw new Exception("Download y-cruncher first.");
        return path;
    }

    static double Number(TextBox t, string name, double min)
    {
        double v;
        if (!double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v) || v < min)
            throw new Exception(name + " must be at least " + min + ".");
        return v;
    }

    static string Args()
    {
        if (mode.SelectedIndex == 0)
        {
            double mem = Number(memory, "Memory", 0.1);
            double time = Number(duration, "Time per test", 1);
            double max = Number(limit, "Maximum time", 0);
            if (time != Math.Floor(time) || max != Math.Floor(max))
                throw new Exception("Use whole seconds for time.");
            string[] picked = tests.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => c.Content.ToString()).ToArray();
            if (picked.Length == 0)
                throw new Exception("Select at least one test.");
            return "stress -M:" + mem.ToString(CultureInfo.InvariantCulture) + "G -D:" + time.ToString(CultureInfo.InvariantCulture) + (max > 0 ? " -TL:" + max.ToString(CultureInfo.InvariantCulture) : "") + " " + string.Join(" ", picked);
        }
        string text = custom.Text.Trim();
        switch (mode.SelectedIndex)
        {
            case 1:
                return "bench " + text;
            case 2:
                return "custom " + text;
            case 3:
                return "config \"" + text.Trim('"') + "\"";
            case 4:
                return text;
            default:
                return "";
        }
    }

    static void Refresh()
    {
        UpdateLaunchState();
        Mem m = Read();
        ram.Text = string.Format("{0:0.0} GB available  /  {1:0.0} GB installed", m.available / 1073741824.0, m.total / 1073741824.0);
        ((ProgressBar)w.FindName("Bar")).Value = 100.0 * m.available / m.total;
        try
        {
            preview.Text = "y-cruncher " + Args();
        }
        catch (Exception ex)
        {
            preview.Text = ex.Message;
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--afterburner-install"))
        {
            AfterburnerSetupMain(args);
            return;
        }
        if (args.Contains("--gpu-portable"))
        {
            GpuZPortableMain(args);
            Environment.Exit(Environment.ExitCode);
            return;
        }
        AutoSensorStart = !(args.Contains("--render") || args.Contains("--ui-test") || args.Contains("--setup-test") || args.Contains("--gpuz-setup-test") || args.Contains("--mct-setup-test"));
        if (args.Contains("--sensor-worker"))
        {
            SensorWorkerMain(args);
            return;
        }
        if (args.Contains("--test-root"))
            ToolsRoot = System.IO.Path.GetFullPath(args[Array.IndexOf(args, "--test-root") + 1]);
        if (args.Contains("--clean-all"))
        {
            string reportPath = args.Contains("--clean-report") ? args[Array.IndexOf(args, "--clean-report") + 1] : null;
            try
            {
                List<string> results = CleanAllMemory();
                if (reportPath != null)
                    File.WriteAllLines(reportPath, results);
                Environment.ExitCode = results.Any(line => line.StartsWith("OK")) ? 0 : 1;
            }
            catch (Exception ex)
            {
                if (reportPath != null)
                    File.WriteAllText(reportPath, ex.Message);
                Environment.ExitCode = 1;
            }
            return;
        }
        if (args.Contains("--clean") || args.Contains("--deep-clean"))
        {
            try
            {
                Clean(args.Contains("--deep-clean"));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Memory cleanup");
                Environment.ExitCode = 1;
            }
            return;
        }
        if (args.Contains("--self-test"))
        {
            Engine();
            return;
        }

        string xaml = "<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' UseLayoutRounding='True' SnapsToDevicePixels='True' TextOptions.TextFormattingMode='Ideal' TextOptions.TextRenderingMode='Grayscale' WindowStyle='None' Title='OC deck' Width='540' SizeToContent='Height' ResizeMode='CanMinimize' WindowStartupLocation='CenterScreen' Background='#0F1115'  Foreground='#E9ECF4'>\r\n <Window.Resources><Style TargetType='Button'><Setter Property='FontWeight' Value='Normal'/><Setter Property='Foreground' Value='#EEF0F6'/><Setter Property='Background' Value='#101925'/><Setter Property='BorderBrush' Value='#263342'/><Setter Property='Padding' Value='13,8'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='TextBox'><Setter Property='Background' Value='#060F1C'/><Setter Property='Foreground' Value='#EEF0F6'/><Setter Property='CaretBrush' Value='#BEC7D5'/><Setter Property='FontWeight' Value='Normal'/><Setter Property='FontSize' Value='12'/><Setter Property='Padding' Value='11,8'/><Setter Property='BorderBrush' Value='#263342'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='Frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'><ScrollViewer x:Name='PART_ContentHost'/></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#B8C0CC'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='BorderBrush' Value='#484E5D'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>\r\n<Style TargetType='ScrollBar'><Setter Property='Width' Value='7'/><Setter Property='Background' Value='Transparent'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent' Width='5' HorizontalAlignment='Center' Margin='0,4'><Track x:Name='PART_Track' IsDirectionReversed='True' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' Value='{TemplateBinding Value}' ViewportSize='{TemplateBinding ViewportSize}'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='Grip' Background='#424959' CornerRadius='3'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#788297'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='Grip' Property='Background' Value='#B8C0CC'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='ComboBox'><Setter Property='Background' Value='#101925'/><Setter Property='Foreground' Value='#E9ECF4'/><Setter Property='FontSize' Value='14'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='#101925' BorderBrush='#263342' BorderThickness='1' CornerRadius='8'><TextBlock Text='\u2304' Foreground='#A9ACB3' HorizontalAlignment='Right' Margin='0,0,13,0' VerticalAlignment='Center'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton><ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' IsHitTestVisible='False' Margin='12,9,32,9'/><Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'><Border Background='#101925' BorderBrush='#263342' BorderThickness='1' CornerRadius='8' Padding='5' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'><ScrollViewer><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='#E9ECF4'/><Setter Property='Padding' Value='10,9'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='Item' Background='Transparent' CornerRadius='5' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Item' Property='Background' Value='#133350'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Item' Property='Background' Value='#133350'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='CheckBox'><Setter Property='Foreground' Value='#DCE1EC'/><Setter Property='Margin' Value='0,0,12,10'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='17'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions><Border x:Name='Box' Width='13' Height='13' CornerRadius='3' Background='#252A32' BorderBrush='#58616F' BorderThickness='1' VerticalAlignment='Center'><TextBlock x:Name='Check' Text='\u2713' FontFamily='Segoe UI' FontSize='10' Foreground='#EEF2F7' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ContentPresenter Grid.Column='1' VerticalAlignment='Center' Margin='4,0,0,0'/></Grid><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Check' Property='Visibility' Value='Visible'/><Setter TargetName='Box' Property='Background' Value='#4A6B8B'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#B8C0CC'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='Expander'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Expander'><StackPanel><ToggleButton x:Name='HeaderToggle' IsChecked='{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' Foreground='#C6CCD6' HorizontalContentAlignment='Left'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><StackPanel Orientation='Horizontal' Cursor='Hand'><TextBlock Text='\u203A' FontSize='17' Foreground='#9BA5B5' Margin='0,0,10,0'/><ContentPresenter VerticalAlignment='Center'/></StackPanel></ControlTemplate></ToggleButton.Template><ContentPresenter Content='{TemplateBinding Header}'/></ToggleButton><ContentPresenter x:Name='Body' Visibility='Collapsed' Content='{TemplateBinding Content}'/></StackPanel><ControlTemplate.Triggers><Trigger Property='IsExpanded' Value='True'><Setter TargetName='Body' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></Window.Resources>\r\n <DockPanel><Border x:Name='Caption' DockPanel.Dock='Top' Background='Transparent' Height='38' Padding='12,0,5,0'><DockPanel><StackPanel DockPanel.Dock='Right' Orientation='Horizontal'><Button x:Name='Minimize' Content='\u2500' FontFamily='Segoe UI' FontSize='13' Background='Transparent' BorderBrush='Transparent' Padding='14,8'/><Button x:Name='CloseApp' Content='\u2715' FontFamily='Segoe UI' FontSize='13' Background='Transparent' BorderBrush='Transparent' Padding='14,8'/></StackPanel><StackPanel Orientation='Horizontal' VerticalAlignment='Center'><Viewbox Width='26' Height='20' Margin='0,0,10,0' VerticalAlignment='Center'><Path Width='313' Height='245' Stretch='Uniform' Fill='#9B9EA5' Data='M93,146 L174,145 L218,187 L164,207 Z M385,128 L175,221 L225,269 L109,373 L327,285 L266,237 Z M280,320 L337,299 L406,360 L327,361 Z'/></Viewbox><TextBlock Text='OC deck' FontSize='13' Foreground='#C8CBD1' VerticalAlignment='Center'/></StackPanel></DockPanel></Border><ScrollViewer VerticalScrollBarVisibility='Hidden'><StackPanel Margin='25,20'>\r\n\r\n<Button x:Name='AdvancedArrow' HorizontalAlignment='Right' Width='28' Height='24' Padding='6,5' Background='Transparent' BorderBrush='Transparent' ToolTip='Advanced menu'><Path Data='M0,0 L5,5 L0,10' Stroke='#A9ACB3' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/></Button><Grid Margin='0,6,0,10'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition/></Grid.ColumnDefinitions><Button x:Name='CpuTab' Content='CPU' FontSize='14' Margin='0,0,6,0'/><Button x:Name='GpuTab' Grid.Column='1' Content='GPU' FontSize='14' Margin='0,0,6,0'/></Grid>\r\n<WrapPanel x:Name='ToolList' HorizontalAlignment='Center'/>\r\n<Border x:Name='ToolInfo' Visibility='Collapsed' CornerRadius='13' Padding='18' Margin='0,8,0,16' BorderBrush='#263342' BorderThickness='1'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#091A2B' Offset='0'/><GradientStop Color='#060F1C' Offset='1'/></LinearGradientBrush></Border.Background><StackPanel><TextBlock x:Name='ToolTitle' FontSize='18' Margin='0,0,0,12'/><TextBlock x:Name='ToolDescription' TextWrapping='Wrap' Foreground='#B9BCC3' FontSize='12' LineHeight='19'/><TextBlock x:Name='ToolPath' Foreground='#B9BCC3' Margin='0,14,0,14' FontSize='12'/><StackPanel Orientation='Horizontal'><Button x:Name='ToolSite' Content='Official website' Margin='0,0,8,0'/><Button x:Name='ImportOCCT' Content='Add licensed OCCT' Visibility='Collapsed'/></StackPanel></StackPanel></Border>\r\n <Border x:Name='MemoryCard' CornerRadius='13' Padding='14' BorderThickness='1' BorderBrush='#263342' Margin='0,12,0,12'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#091A2B' Offset='0'/><GradientStop Color='#060F1C' Offset='1'/></LinearGradientBrush></Border.Background><StackPanel><TextBlock Text='MEMORY' FontSize='12' FontWeight='Normal' Foreground='#A9ACB3'/><DockPanel Margin='0,6,0,0' LastChildFill='True'><Button x:Name='Clean' Content='Free memory' DockPanel.Dock='Right' FontSize='11' Padding='10,7' Margin='10,0,0,0' ToolTip='Full cleanup requires administrator access.'/><TextBlock x:Name='Ram' VerticalAlignment='Center' FontSize='12' FontWeight='Normal'/></DockPanel><ProgressBar Visibility='Collapsed' x:Name='Bar' Height='5' Foreground='#B8C0CC' Background='#303544' BorderThickness='0'/><CheckBox x:Name='Deep' Visibility='Collapsed' Content='Trim working sets too'/></StackPanel></Border>\r\n<Border x:Name='InstallPanel' CornerRadius='13' Background='#060F1C' BorderBrush='#263342' BorderThickness='1' Padding='28' Margin='0,12,0,18'><StackPanel HorizontalAlignment='Center'><Canvas x:Name='Spinner' Width='44' Height='44' Margin='0,0,0,20' RenderTransformOrigin='0.5,0.5' Visibility='Collapsed'><Canvas.RenderTransform><RotateTransform/></Canvas.RenderTransform><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.150' Canvas.Left='36.50' Canvas.Top='19.50'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.227' Canvas.Left='34.22' Canvas.Top='28.00'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.305' Canvas.Left='28.00' Canvas.Top='34.22'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.382' Canvas.Left='19.50' Canvas.Top='36.50'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.459' Canvas.Left='11.00' Canvas.Top='34.22'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.536' Canvas.Left='4.78' Canvas.Top='28.00'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.614' Canvas.Left='2.50' Canvas.Top='19.50'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.691' Canvas.Left='4.78' Canvas.Top='11.00'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.768' Canvas.Left='11.00' Canvas.Top='4.78'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.845' Canvas.Left='19.50' Canvas.Top='2.50'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='0.923' Canvas.Left='28.00' Canvas.Top='4.78'/><Ellipse Width='5' Height='5' Fill='#CBD0D8' Opacity='1.000' Canvas.Left='34.22' Canvas.Top='11.00'/></Canvas><TextBlock x:Name='InstallTitle' FontSize='20' FontWeight='Normal' HorizontalAlignment='Center'/><TextBlock x:Name='InstallHint' Foreground='#A9ACB3' FontSize='12' Margin='0,10,0,20' HorizontalAlignment='Center'/><StackPanel x:Name='InstallSteps' Visibility='Collapsed' HorizontalAlignment='Center'><TextBlock x:Name='Step0' Margin='0,0,0,10'/><TextBlock x:Name='Step1' Margin='0,0,0,10'/><TextBlock x:Name='Step2'/></StackPanel></StackPanel></Border> <StackPanel x:Name='YOptions'>\r\n <TextBlock Text='WORKLOAD' Foreground='#A9ACB3' FontSize='12' FontWeight='Normal' Margin='0,0,0,7'/><ComboBox x:Name='Mode' SelectedIndex='0'><ComboBoxItem Content='Component stress test'/><ComboBoxItem Content='Pi benchmark'/><ComboBoxItem Content='Custom computation'/><ComboBoxItem Content='Saved configuration'/><ComboBoxItem Content='Advanced command'/><ComboBoxItem Content='Full y-cruncher console'/></ComboBox>\r\n <StackPanel x:Name='Stress' Margin='0,16,0,0'><Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='12'/><ColumnDefinition/></Grid.ColumnDefinitions><StackPanel><TextBlock Text='Memory allocation (GB)' FontWeight='Normal' Margin='0,0,0,6'/><TextBox x:Name='Memory' Text='24'/></StackPanel><StackPanel Grid.Column='2'><TextBlock Text='Maximum time (seconds)' FontWeight='Normal' Margin='0,0,0,6'/><TextBox x:Name='Limit' Text='0'/></StackPanel></Grid><Grid Margin='0,12,0,0'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='12'/><ColumnDefinition/></Grid.ColumnDefinitions><StackPanel><TextBlock Text='Time per test (seconds)' FontWeight='Normal' Margin='0,0,0,6'/><TextBox x:Name='Duration' Text='120'/></StackPanel><TextBlock Grid.Column='2' Text='0 maximum time = unlimited.&#10;Ctrl+C stops the console.' Foreground='#A9ACB3' FontSize='12' VerticalAlignment='Center'/></Grid><DockPanel Margin='0,17,0,10'><TextBlock Text='Tests' FontWeight='Normal'/><StackPanel Orientation='Horizontal' HorizontalAlignment='Right'><Button x:Name='All' Content='All' Padding='9,3' Margin='0,0,5,0'/><Button x:Name='None' Content='None' Padding='9,3'/></StackPanel></DockPanel><WrapPanel x:Name='Tests'/></StackPanel>\r\n <StackPanel x:Name='Other' Visibility='Collapsed' Margin='0,16,0,0'><TextBlock x:Name='Hint' TextWrapping='Wrap' Foreground='#A9ACB3' Margin='0,0,0,8'/><TextBox x:Name='Custom' MinHeight='70' TextWrapping='Wrap'/><Button x:Name='Browse' Content='Choose configuration...' Margin='0,8,0,0' Visibility='Collapsed'/></StackPanel>\r\n <Expander Foreground='#DCE1EC' Header='Launch options' Margin='0,10,0,0'><StackPanel Margin='0,9,0,0'><CheckBox x:Name='Skip' Content='Skip startup warnings' IsChecked='True'/><CheckBox x:Name='Pause' Content='Keep console open after completion' IsChecked='True'/><Button x:Name='Manual' Content='Command-line reference' HorizontalAlignment='Left'/></StackPanel></Expander>\r\n <Border Visibility='Collapsed' Background='#091A2B' CornerRadius='8' Padding='11' Margin='0,12,0,10'><TextBlock x:Name='Preview' TextWrapping='Wrap'  FontSize='12' Foreground='#B9BCC3'/></Border></StackPanel><TextBlock x:Name='Status' Foreground='#A9ACB3' TextWrapping='Wrap' FontSize='12' Margin='0,0,0,10' Text=''/><Grid Margin='0,8,0,0'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><Button x:Name='Bios' Content='Restart to BIOS' HorizontalAlignment='Left' Background='#060F1C' BorderBrush='#263342' FontSize='12' Padding='13,10'/><Button Grid.Column='1' x:Name='Start' Content='Launch' MinWidth='145' Background='#133350' Foreground='#E8E9EB' BorderBrush='#4A6B8B' FontSize='13' FontWeight='Normal' Padding='22,10'/></Grid></StackPanel></ScrollViewer></DockPanel></Window>";
        string fonts = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrunchStudio", "fonts");
        Directory.CreateDirectory(fonts);
        string michroma = System.IO.Path.Combine(fonts, "Michroma-Regular.ttf");
        if (!File.Exists(michroma))
        {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("font.ttf"))
            using (FileStream target = File.Create(michroma))
                source.CopyTo(target);
        }
        w = (Window)XamlReader.Parse(xaml);
        SmoothButtonEdges();
        ApplyDarkBlueTheme();
        w.MaxHeight = SystemParameters.WorkArea.Height - 24;
        using (Stream iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("window-icon.png"))
        {
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = iconStream;
            bitmap.EndInit();
            bitmap.Freeze();
            w.Icon = bitmap;
        }
        Geometry logo = Geometry.Parse("M93,146 L174,145 L218,187 L164,207 Z M385,128 L175,221 L225,269 L109,373 L327,285 L266,237 Z M280,320 L337,299 L406,360 L327,361 Z");
        GeometryDrawing drawing = new GeometryDrawing(new SolidColorBrush(System.Windows.Media.Color.FromRgb(155, 158, 165)), null, logo);
        DrawingImage image = new DrawingImage(drawing);
        image.Freeze();
        w.Icon = image;
        string montserrat = System.IO.Path.Combine(fonts, "Montserrat-Medium.ttf");
        if (!File.Exists(montserrat))
        {
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("body.ttf"))
            using (FileStream target = File.Create(montserrat))
                source.CopyTo(target);
        }
        w.FontFamily = new FontFamily(new Uri(fonts + System.IO.Path.DirectorySeparatorChar), "./#Michroma");
        w.FontSize = 13;
        w.FontWeight = FontWeights.Normal;
        ((TextBlock)w.FindName("Preview")).FontFamily = w.FontFamily;
        w.SourceInitialized += (s, e) =>
        {
            int dark = 1;
            IntPtr handle = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
            int color = 1380623;
            DwmSetWindowAttribute(handle, 34, ref color, 4);
            DwmSetWindowAttribute(handle, 35, ref color, 4);
        };
        ram = (TextBlock)w.FindName("Ram");
        status = (TextBlock)w.FindName("Status");
        preview = (TextBlock)w.FindName("Preview");
        hint = (TextBlock)w.FindName("Hint");
        mode = (ComboBox)w.FindName("Mode");
        memory = (TextBox)w.FindName("Memory");
        limit = (TextBox)w.FindName("Limit");
        duration = (TextBox)w.FindName("Duration");
        custom = (TextBox)w.FindName("Custom");
        tests = (WrapPanel)w.FindName("Tests");
        foreach (string test in new string[] { "BKT", "BBP", "SFTv4", "SNT", "SVT", "FFTv4", "NTT63", "VT3" })
            tests.Children.Add(new CheckBox { Content = test, Width = 98, IsChecked = test == "VT3" });
        ((Button)w.FindName("All")).Click += (s, e) =>
        {
            foreach (CheckBox c in tests.Children)
                c.IsChecked = true;
            Refresh();
        };
        ((Button)w.FindName("None")).Click += (s, e) =>
        {
            foreach (CheckBox c in tests.Children)
                c.IsChecked = false;
            Refresh();
        };
        mode.SelectionChanged += (s, e) =>
        {
            int i = mode.SelectedIndex;
            ((StackPanel)w.FindName("Stress")).Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            ((StackPanel)w.FindName("Other")).Visibility = i > 0 && i < 5 ? Visibility.Visible : Visibility.Collapsed;
            ((Button)w.FindName("Browse")).Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
            hint.Text = new string[]
            {
                "",
                "Digits: 25m, 100m, 1b, 2.5b\u2026 Optional flags may follow.",
                "Constant and options, e.g. pi -dec:1b -mode:ram",
                "Export a configuration from y-cruncher for all saved settings.",
                "Full command after y-cruncher. The reference covers all options.",
                ""
            }[i];
            custom.Text = i == 1 ? "1b" : (i == 2 ? "pi -dec:1b -mode:ram" : "");
            Refresh();
        };
        ((Button)w.FindName("Browse")).Click += (s, e) =>
        {
            OpenFileDialog dialog = new OpenFileDialog { Filter = "Configurations|*.cfg;*.ini|All files|*.*" };
            if (dialog.ShowDialog() == true)
                custom.Text = dialog.FileName;
        };
        ((Button)w.FindName("Manual")).Click += (s, e) =>
        {
            try
            {
                string engine = Engine();
                Process.Start(new ProcessStartInfo(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(engine), "Command Lines.txt")) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
            }
        };
        ((Button)w.FindName("Clean")).Click += async (s, e) =>
        {
            if (busy)
                return;
            Button b = (Button)s;
            busy = true;
            b.IsEnabled = false;
            b.Content = "Freeing\u2026";
            ((Button)w.FindName("Start")).IsEnabled = false;
            status.Text = "Waiting for administrator access\u2026";
            ulong before = Read().available;
            string report = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OCdeck-clean-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                try
                {
                    Process p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--clean-all --clean-report \"" + report + "\"")
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden
                    });
                    status.Text = "Freeing memory\u2026";
                    await Task.Run(() => p.WaitForExit());
                    double change = Read().available / 1073741824.0 - before / 1073741824.0;
                    string[] lines = File.Exists(report) ? File.ReadAllLines(report) : new string[] { "Cleanup report unavailable." };
                    int completed = lines.Count(line => line.StartsWith("OK"));
                    status.Text = string.Format("{0}/7 cleanup areas completed \u00B7 Available RAM changed by {1:+0.0;-0.0;0.0} GB.", completed, change);
                    if (completed < 7)
                        status.Text += "\n" + string.Join("\n", lines.Where(line => !line.StartsWith("OK")));
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    status.Text = "Memory cleanup cancelled.";
                }
                catch (Exception ex)
                {
                    status.Text = ex.Message;
                }
            }
            finally
            {
                if (File.Exists(report))
                    File.Delete(report);
                busy = false;
                b.IsEnabled = true;
                b.Content = "Free memory";
                ((Button)w.FindName("Start")).IsEnabled = true;
                Refresh();
            }
        };
        ((Button)w.FindName("Start")).Click += async (s, e) =>
        {
            Button b = (Button)s;
            if (busy)
                return;
            if (FindTool(tool) == null)
            {
                await LaunchTool(true);
                return;
            }
            if (tool != "y-cruncher")
            {
                await LaunchTool(false);
                return;
            }
            try
            {
                string a = Args();
                if (mode.SelectedIndex == 0)
                {
                    double bytes = Number(memory, "Memory", 0.1) * 1073741824;
                    Mem m = Read();
                    if (bytes > m.total)
                        throw new Exception("Allocation exceeds installed physical RAM.");
                    if (bytes > m.available && MessageBox.Show("Allocation exceeds currently available RAM. Continue?", "Memory allocation", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes)
                        return;
                }
                if (mode.SelectedIndex > 0 && mode.SelectedIndex < 5 && string.IsNullOrWhiteSpace(custom.Text))
                    throw new Exception("Enter workload settings.");
                if (mode.SelectedIndex == 3 && !File.Exists(custom.Text.Trim().Trim('"')))
                    throw new Exception("Choose an existing configuration.");
                b.IsEnabled = false;
                status.Text = "Preparing bundled y-cruncher\u2026";
                string exe = await Task.Run(() => Engine());
                string startup = (((CheckBox)w.FindName("Skip")).IsChecked == true ? "skip-warnings " : "") + (((CheckBox)w.FindName("Pause")).IsChecked == true ? "pause:1 " : "");
                Process.Start(new ProcessStartInfo(exe, startup + a)
                {
                    WorkingDirectory = System.IO.Path.GetDirectoryName(exe),
                    UseShellExecute = true
                });
                w.Close();
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
                b.IsEnabled = true;
            }
        };
        ((Button)w.FindName("Minimize")).Click += (sender, e) => w.WindowState = WindowState.Minimized;
        ((Button)w.FindName("CloseApp")).Click += (sender, e) => w.Close();
        ((Border)w.FindName("Caption")).MouseLeftButtonDown += (sender, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                w.DragMove();
        };
        SetupTools();
        SetupSystemInfo();
        SetupAdvancedPage();
        SetupWindowIcons();
        AddDotGrid();
        ((Button)w.FindName("AdvancedArrow")).Click += (sender, e) => OpenAdvanced();
        if (args.Contains("--ui-test"))
        {
            TestCleanup();
            OpenAdvanced();
            if (!(advancedPage.Visibility == Visibility.Visible && standardPage.Visibility == Visibility.Collapsed))
                throw new Exception("Advanced navigation failed");
            OpenAdvanced();
            if (standardPage.Visibility != Visibility.Visible)
                throw new Exception("Back navigation failed");
            foreach (string name in Names)
            {
                SelectTool(name);
                bool visible = ((StackPanel)w.FindName("YOptions")).Visibility == Visibility.Visible;
                if (visible != (name == "y-cruncher" && FindTool(name) != null))
                    throw new Exception("Wrong options visibility for " + name);
            }
            ShowCategory(true);
            if (((WrapPanel)w.FindName("ToolList")).Children.Count != 6)
                throw new Exception("GPU list failed");
            ShowCategory(false);
            if (((WrapPanel)w.FindName("ToolList")).Children.Count != 7)
                throw new Exception("CPU list failed");
            if (Args() != "stress -M:24G -D:120 VT3")
                throw new Exception("y-cruncher command failed");
            return;
        }
        if (args.Contains("--gpuz-setup-test"))
        {
            w.Loaded += async (sender, eventArgs) =>
            {
                ShowCategory(true);
                SelectTool("GPU-Z");
                await LaunchTool(true);
                File.WriteAllText(System.IO.Path.Combine(ToolsRoot, "gpuz-setup-result.txt"), FindTool("GPU-Z") != null ? "PASS \u00B7 " + status.Text : status.Text);
                w.Close();
            };
            new Application().Run(w);
            return;
        }
        if (args.Contains("--mct-setup-test"))
        {
            w.Loaded += async (sender, eventArgs) =>
            {
                ShowCategory(true);
                SelectTool("MoreClockTool");
                await LaunchTool(true);
                File.WriteAllText(System.IO.Path.Combine(ToolsRoot, "mct-setup-result.txt"), FindTool("MoreClockTool") != null ? "PASS \u00B7 " + status.Text : status.Text);
                w.Close();
            };
            new Application().Run(w);
            return;
        }
        if (args.Contains("--setup-test"))
        {
            w.Loaded += async (sender, eventArgs) =>
            {
                await LaunchTool(true);
                bool ready = FindTool("y-cruncher") != null && ((StackPanel)w.FindName("YOptions")).Visibility == Visibility.Visible;
                File.WriteAllText(System.IO.Path.Combine(ToolsRoot, "setup-result.txt"), ready ? "PASS" : status.Text);
                w.Close();
            };
            new Application().Run(w);
            return;
        }
        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (s, e) => Refresh();
        timer.Start();
        Refresh();
        if (args.Contains("--render"))
        {
            if (args.Contains("--advanced"))
                OpenAdvanced();
            if (args.Contains("--render-progress"))
                SetStage(1);
            if (args.Contains("--gpu"))
                ShowCategory(true);
            if (args.Contains("--zen"))
                SelectTool("ZenTimings Beta");
            if (args.Contains("--tm5"))
                SelectTool("TestMem5");
            if (args.Contains("--mct"))
                SelectTool("MoreClockTool");
            w.Show();
            w.UpdateLayout();
            RenderTargetBitmap shot = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            shot.Render(w);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(shot));
            using (FileStream output = File.Create(args[Array.IndexOf(args, "--render") + 1]))
                encoder.Save(output);
            w.Close();
        }
        else
        {
            new Application().Run(w);
        }
    }

    static Brush Color(string c)
    {
        return new BrushConverter().ConvertFromString(c) as Brush;
    }
}
