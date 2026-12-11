Imports System.Text
Imports Avalonia
Imports Avalonia.Media
Imports Avalonia.Threading

Public Module Program

    <STAThread>
    Public Sub Main(args As String())
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)
        MeloongCore.Main.Init("PCL.Avalonia")
        Dim RemainingArgs = args
        '以管理员权限重启后的内部调用：不初始化界面，执行完直接退出（与原版一致）
        If args.Length > 0 AndAlso (args(0) = "--gpu" OrElse args(0) = "--memory") Then
            Environment.Exit(RunInternalCommand(args))
        End If
        '决定数据目录：ConfigPath.ini 有记录就按记录，没有记录时能写程序目录就用单实例，否则用全局。
        '启动阶段不再询问用户；两者都不可用时提示无法创建配置文件并退出。
        Try
            BasePathResolved = ModDataPath.ResolveBasePath()
        Catch ex As Exception
            Logger.Warn(ex, "解析数据目录失败")
            BasePathResolved = Nothing
        End Try
        If String.IsNullOrWhiteSpace(BasePathResolved) Then
            Dim Message As String =
                "PCL.Avalonia 无法创建和读取配置文件。" & vbLf & vbLf &
                "已尝试以下位置：" & vbLf &
                "· 启动器所在文件夹：" & ModDataPath.ExeBasePath & vbLf &
                "· 用户目录：" & ModDataPath.SystemDataPath & vbLf & vbLf &
                "请检查这些位置的写入权限，或把启动器放到有写入权限的目录后重试。"
            Logger.Error(Message)
            ShowStartupError(ModDataPath.SystemDataPath, New IOException(Message))
            Environment.Exit(4)
        End If
        Try
            EnsureDataPath()
        Catch ex As Exception
            ShowStartupError(GetDefaultPathData(), ex)
            Environment.Exit(4)
        End Try
        Logger.Instance = New FileLogger With {
            .logFolder = PathData,
            .MinLevel = If(ModeDebug, LogLevel.Trace, LogLevel.Info)
        }
        If Not OperatingSystem.IsWindows() Then
            Try
                DirectoryUtils.Create(PathConfigFolder)
            Catch ex As Exception
                Logger.Warn(ex, "创建用户配置文件夹失败")
            End Try
        End If
        ApplyLinuxCursorTheme()
        RegisterGlobalExceptionHandlers()
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(RemainingArgs)
    End Sub

    '注册全局异常处理：界面线程上的异常记录日志后继续运行，避免因为单个图标、单个文件读取失败就整程序退出
    Private Sub RegisterGlobalExceptionHandlers()
        Try
            AddHandler Dispatcher.UIThread.UnhandledException,
                Sub(sender, e)
                    Try
                        Logger.Error(e.Exception, "界面线程未处理异常", LogBehavior.None)
                        e.Handled = True
                    Catch
                    End Try
                End Sub
        Catch ex As Exception
            Logger.Warn(ex, "注册界面线程异常处理失败")
        End Try
        Try
            AddHandler AppDomain.CurrentDomain.UnhandledException,
                Sub(sender, e)
                    Try
                        Dim Err = TryCast(e.ExceptionObject, Exception)
                        If Err IsNot Nothing Then
                            Logger.Error(Err, "未处理异常", LogBehavior.None)
                        Else
                            Logger.Error($"未处理异常：{e.ExceptionObject}", LogBehavior.None)
                        End If
                    Catch
                    End Try
                End Sub
        Catch ex As Exception
            Logger.Warn(ex, "注册全局异常处理失败")
        End Try
        Try
            AddHandler TaskScheduler.UnobservedTaskException,
                Sub(sender, e)
                    Try
                        Logger.Warn(e.Exception, "未观察的任务异常")
                        e.SetObserved()
                    Catch
                    End Try
                End Sub
        Catch ex As Exception
            Logger.Warn(ex, "注册任务异常处理失败")
        End Try
    End Sub

    ''' <summary>
    ''' 处理需要管理员权限的内部命令，返回进程退出码。
    ''' --gpu 可执行文件：调整显卡首选项；--memory：执行内存优化并返回清理的内存量（KB）。
    ''' </summary>
    Private Function RunInternalCommand(args As String()) As Integer
        Select Case args(0)
            Case "--gpu"
                If args.Length < 2 Then Return CInt(ProcessReturnValues.Fail)
                Try
                    SetGPUPreference(args(1).Trim(""""c))
                    Return CInt(ProcessReturnValues.TaskDone)
                Catch ex As Exception
                    Console.Error.WriteLine(ex)
                    Return CInt(ProcessReturnValues.Fail)
                End Try

            Case "--memory"
                Dim RamBefore As Long = GetAvailablePhysicalMemory()
                Try
                    PageOtherTest.MemoryOptimizeInternal(False)
                Catch ex As Exception
                    Console.Error.WriteLine(ex)
                    Return -1
                End Try
                Dim RamAfter As Long = GetAvailablePhysicalMemory()
                If RamAfter <= RamBefore Then Return 0
                '返回清理的内存量（KB），不能超过 Integer 范围
                Return CInt(Math.Min((RamAfter - RamBefore) \ 1024, Integer.MaxValue))

            Case Else
                Return CInt(ProcessReturnValues.Fail)
        End Select
    End Function

    ''' <summary>
    ''' 配置文件夹不可写时显示与原版一致的错误提示，随后由调用方退出程序。
    ''' </summary>
    Private Sub ShowStartupError(Folder As String, ex As Exception)
        Dim Text As String = $"PCL 没有对当前文件夹的权限（{Folder}），请尝试：" & vbLf &
            "1. 将 PCL 移动到其他文件夹。" & vbLf &
            $"2. 删除当前目录中的 PCL.Avalonia 文件夹，然后再试。"
        If OperatingSystem.IsWindows() Then
            Text &= vbLf & "3. 右键 PCL 选择属性，打开 兼容性 中的 以管理员身份运行此程序。"
        Else
            Text &= vbLf & "3. 检查当前用户对该文件夹是否有写入权限。"
        End If
        Console.Error.WriteLine(ex)
        ShowStartupMessage(Text, "运行环境错误")
    End Sub

    ''' <summary>
    ''' 在 Avalonia 启动前显示错误提示；Windows 使用系统消息框，Linux 使用 zenity / kdialog。
    ''' </summary>
    Private Sub ShowStartupMessage(Text As String, Title As String)
        Console.Error.WriteLine(Text)
        If OperatingSystem.IsWindows() Then
            MessageBoxW(IntPtr.Zero, Text, Title, &H10UI Or &H10000UI)
        ElseIf OperatingSystem.IsMacOS() Then
            ShowMacStartupMessage(Text, Title)
        ElseIf OperatingSystem.IsLinux() OrElse ModPlatform.IsBSD Then
            ShowLinuxStartupMessage(Text, Title)
        End If
    End Sub

    ''' <summary>
    ''' 启动阶段的是/否询问，返回 True 表示选择“是”（便携模式）。
    ''' 没有可用的图形工具时返回 False，即使用系统模式。
    ''' </summary>
    Private Function AskStartupChoice(Text As String, Title As String) As Boolean
        Console.Error.WriteLine(Text)
        If OperatingSystem.IsWindows() Then
            'MB_YESNO | MB_ICONQUESTION | MB_TOPMOST，返回 6 表示“是”
            Return MessageBoxW(IntPtr.Zero, Text, Title, &H4UI Or &H20UI Or &H40000UI) = 6
        ElseIf OperatingSystem.IsMacOS() Then
            Try
                Dim Script As String = "display dialog " & QuoteAppleScript(Text) & " with title " & QuoteAppleScript(Title) &
                    " buttons {" & QuoteAppleScript("系统模式") & ", " & QuoteAppleScript("便携模式") & "} default button " &
                    QuoteAppleScript("系统模式") & " with icon caution"
                Dim Info As New ProcessStartInfo("/usr/bin/osascript") With {
                    .UseShellExecute = False,
                    .CreateNoWindow = True,
                    .RedirectStandardOutput = True}
                Info.ArgumentList.Add("-e")
                Info.ArgumentList.Add(Script)
                Using Proc = Process.Start(Info)
                    If Proc Is Nothing Then Return False
                    Dim Output = Proc.StandardOutput.ReadToEnd()
                    Proc.WaitForExit(60000)
                    Return Proc.ExitCode = 0 AndAlso Output.Contains("便携模式")
                End Using
            Catch ex As Exception
                Console.Error.WriteLine($"显示选择对话框失败：{ex.Message}")
                Return False
            End Try
        Else
            For Each Tool In {"zenity", "kdialog"}
                Try
                    Dim Info As New ProcessStartInfo(Tool) With {.UseShellExecute = False, .CreateNoWindow = True}
                    If Tool = "zenity" Then
                        Info.ArgumentList.Add("--question")
                        Info.ArgumentList.Add("--title=" & Title)
                        Info.ArgumentList.Add("--text=" & Text)
                        Info.ArgumentList.Add("--ok-label=便携模式")
                        Info.ArgumentList.Add("--cancel-label=系统模式")
                    Else
                        Info.ArgumentList.Add("--title")
                        Info.ArgumentList.Add(Title)
                        Info.ArgumentList.Add("--yesno")
                        Info.ArgumentList.Add(Text)
                        Info.ArgumentList.Add("--yes-label")
                        Info.ArgumentList.Add("便携模式")
                        Info.ArgumentList.Add("--no-label")
                        Info.ArgumentList.Add("系统模式")
                    End If
                    Using Proc = Process.Start(Info)
                        If Proc Is Nothing Then Continue For
                        Proc.WaitForExit()
                        If Proc.ExitCode = 0 Then Return True
                        If Proc.ExitCode = 1 Then Return False
                    End Using
                Catch
                End Try
            Next
            Return False
        End If
    End Function

    ''' <summary>
    ''' macOS 使用 osascript 弹出原生警告框；失败时只把错误输出到标准错误。
    ''' </summary>
    Private Sub ShowMacStartupMessage(Text As String, Title As String)
        Try
            Dim Script As String = "display alert " & QuoteAppleScript(Title) &
                " message " & QuoteAppleScript(Text) & " as critical"
            Dim Info As New ProcessStartInfo("/usr/bin/osascript") With {
                .UseShellExecute = False,
                .CreateNoWindow = True}
            Info.ArgumentList.Add("-e")
            Info.ArgumentList.Add(Script)
            Using Proc = Process.Start(Info)
                Proc?.WaitForExit(5000)
            End Using
        Catch ex As Exception
            Console.Error.WriteLine($"显示启动错误提示失败：{ex.Message}")
        End Try
    End Sub

    Private Function QuoteAppleScript(Text As String) As String
        Dim Quote As String = Chr(34)
        Dim Escaped As String = If(Text, "").Replace("\", "\\").Replace(Quote, "\" & Quote)
        Return Quote & Escaped & Quote
    End Function

    ''' <summary>
    ''' Linux / BSD 没有统一的系统级消息框，优先尝试桌面环境自带的 zenity / kdialog。
    ''' </summary>
    Private Sub ShowLinuxStartupMessage(Text As String, Title As String)
        For Each Tool As String In {"zenity", "kdialog"}
            Try
                Dim Info As New ProcessStartInfo(Tool) With {
                    .UseShellExecute = False,
                    .CreateNoWindow = True
                }
                If Tool = "zenity" Then
                    Info.ArgumentList.Add("--error")
                    Info.ArgumentList.Add("--title=" & Title)
                    Info.ArgumentList.Add("--text=" & Text)
                Else
                    Info.ArgumentList.Add("--title")
                    Info.ArgumentList.Add(Title)
                    Info.ArgumentList.Add("--error")
                    Info.ArgumentList.Add(Text)
                End If
                Using Proc = Process.Start(Info)
                    If Proc Is Nothing Then Continue For
                    Proc.WaitForExit()
                    If Proc.ExitCode = 0 Then Return
                End Using
            Catch
            End Try
        Next
    End Sub

    <Runtime.InteropServices.DllImport("user32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Function MessageBoxW(hWnd As IntPtr, Text As String, Caption As String, Flags As UInteger) As Integer
    End Function

    Public Function BuildAvaloniaApp() As AppBuilder
        Dim Builder As AppBuilder
        If ModPlatform.IsBSD Then
            'Avalonia 的自动平台检测不包含 BSD，显式使用 X11 后端（需要系统提供 X11 与 Skia 依赖）
            Builder = AppBuilder.Configure(Of App)().UseX11().UseSkia().UseHarfBuzz()
        Else
            Builder = AppBuilder.Configure(Of App)().UsePlatformDetect()
        End If
        'Skia 在某些 Linux 系统上会把无法渲染的位图字体（如 8514fix）当作默认字体，
        '未显式指定字体的控件一旦提前排版就会抛出 glyphTypeface 异常，因此固定使用 PCL 字体
        Builder = Builder.With(FontConfig.Create())
        'Wayland 下禁止协商服务端标题栏，避免启动时先闪出系统标题栏再被移除
        If OperatingSystem.IsLinux() Then
            Builder = Builder _
                .With(New WaylandPlatformOptions With {.ForceDrawnDecorations = True}) _
                .With(New X11PlatformOptions With {.WmClass = "PCL.Avalonia"})
        End If
        Return Builder _
            .UseWaylandWithFallback() _
            .LogToTrace()
    End Function

#Region "系统光标"

    ''' <summary>
    ''' Wayland 下 Avalonia 固定以 "default" 主题加载光标，与系统设置不一致。
    ''' 启动前从 GTK、KDE、GSettings 配置中读取光标主题，生成一个继承该主题的 default 主题覆盖，
    ''' 并通过 XCURSOR_PATH 让 libwayland-cursor 优先读取它。
    ''' </summary>
    Private Sub ApplyLinuxCursorTheme()
        If Not OperatingSystem.IsLinux() Then Return
        Try
            Dim ThemeName = Environment.GetEnvironmentVariable("XCURSOR_THEME")
            Dim ThemeSize = Environment.GetEnvironmentVariable("XCURSOR_SIZE")
            If String.IsNullOrWhiteSpace(ThemeName) Then ThemeName = ReadGtkCursorSetting("gtk-cursor-theme-name")
            If String.IsNullOrWhiteSpace(ThemeSize) Then ThemeSize = ReadGtkCursorSetting("gtk-cursor-theme-size")
            If String.IsNullOrWhiteSpace(ThemeName) Then ThemeName = ReadKdeCursorSetting("cursorTheme")
            If String.IsNullOrWhiteSpace(ThemeSize) Then ThemeSize = ReadKdeCursorSetting("cursorSize")
            If String.IsNullOrWhiteSpace(ThemeName) Then ThemeName = ReadGSettings("org.gnome.desktop.interface", "cursor-theme")
            If String.IsNullOrWhiteSpace(ThemeSize) Then ThemeSize = ReadGSettings("org.gnome.desktop.interface", "cursor-size")
            If String.IsNullOrWhiteSpace(ThemeName) Then Return
            If Not String.IsNullOrWhiteSpace(ThemeSize) Then SetProcessEnvironment("XCURSOR_SIZE", ThemeSize)

            If Not ThemeName.Equals("default", StringComparison.OrdinalIgnoreCase) Then
                Dim OverrideFolder = IO.Path.Combine(PathData, "CursorTheme")
                IO.Directory.CreateDirectory(IO.Path.Combine(OverrideFolder, "default"))
                IO.File.WriteAllText(IO.Path.Combine(OverrideFolder, "default", "index.theme"),
                    $"[Icon Theme]{vbLf}Name=Default{vbLf}Inherits={ThemeName}{vbLf}")
                SetProcessEnvironment("XCURSOR_PATH", OverrideFolder & ":" & CursorSearchPaths)
            End If
            Logger.Info($"已应用系统光标设置：{ThemeName}，{If(ThemeSize, "默认")}px")
        Catch ex As Exception
            Logger.Warn(ex, "读取系统光标设置失败")
        End Try
    End Sub

    ''' <summary>
    ''' libwayland-cursor 1.26 在未设置 XCURSOR_PATH 时使用的默认搜索路径。
    ''' </summary>
    Private ReadOnly Property CursorSearchPaths As String
        Get
            Dim Existing = Environment.GetEnvironmentVariable("XCURSOR_PATH")
            If Not String.IsNullOrWhiteSpace(Existing) Then Return Existing
            Dim DataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME")
            If String.IsNullOrWhiteSpace(DataHome) Then DataHome = IO.Path.Combine(UserProfile, ".local", "share")
            Return String.Join(":",
                IO.Path.Combine(DataHome, "icons"),
                IO.Path.Combine(UserProfile, ".icons"),
                "/usr/share/icons",
                "/usr/share/pixmaps",
                IO.Path.Combine(UserProfile, ".cursors"),
                "/usr/share/cursors/xorg-x11")
        End Get
    End Property

    ''' <summary>
    ''' 同时更新托管环境变量与原生 environ。
    ''' .NET 在 Unix 上仅维护托管副本，原生库通过 getenv 读不到。
    ''' </summary>
    Private Sub SetProcessEnvironment(Name As String, Value As String)
        Environment.SetEnvironmentVariable(Name, Value)
        If Not OperatingSystem.IsWindows() Then
            NativeSetenv(Name, Value, 1)
        End If
    End Sub

    <Runtime.InteropServices.DllImport("libc", EntryPoint:="setenv", CharSet:=Runtime.InteropServices.CharSet.Ansi, SetLastError:=True)>
    Private Function NativeSetenv(Name As String, Value As String, Overwrite As Integer) As Integer
    End Function

    Private Function ReadGtkCursorSetting(Key As String) As String
        For Each FileName In {"gtk-4.0/settings.ini", "gtk-3.0/settings.ini"}
            Dim Value = ReadIniValue(Path.Combine(ConfigHome, FileName), "Settings", Key)
            If Not String.IsNullOrWhiteSpace(Value) Then Return Value.Trim(""""c)
        Next
        Return Nothing
    End Function

    Private Function ReadKdeCursorSetting(Key As String) As String
        Return ReadIniValue(Path.Combine(ConfigHome, "kcminputrc"), "Mouse", Key)
    End Function

    Private ReadOnly Property UserProfile As String
        Get
            Return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        End Get
    End Property

    Private ReadOnly Property ConfigHome As String
        Get
            Dim Path = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")
            If String.IsNullOrWhiteSpace(Path) Then Path = IO.Path.Combine(UserProfile, ".config")
            Return Path
        End Get
    End Property

    Private Function ReadIniValue(FilePath As String, Section As String, Key As String) As String
        If Not IO.File.Exists(FilePath) Then Return Nothing
        Dim InSection As Boolean = False
        For Each Line In IO.File.ReadLines(FilePath)
            Dim Trimmed = Line.Trim()
            If Trimmed.StartsWith("[") AndAlso Trimmed.EndsWith("]") Then
                InSection = Trimmed.Substring(1, Trimmed.Length - 2).Trim().Equals(Section, StringComparison.OrdinalIgnoreCase)
                Continue For
            End If
            If Not InSection OrElse Trimmed.StartsWith(";") OrElse Trimmed.StartsWith("#") Then Continue For
            Dim Index = Trimmed.IndexOf("="c)
            If Index <= 0 Then Continue For
            If Trimmed.Substring(0, Index).Trim().Equals(Key, StringComparison.OrdinalIgnoreCase) Then
                Return Trimmed.Substring(Index + 1).Trim()
            End If
        Next
        Return Nothing
    End Function

    Private Function ReadGSettings(Schema As String, Key As String) As String
        Try
            Using Proc = Process.Start(New ProcessStartInfo("gsettings") With {
                .Arguments = $"get {Schema} {Key}",
                .UseShellExecute = False,
                .RedirectStandardOutput = True,
                .RedirectStandardError = True,
                .CreateNoWindow = True})
                If Proc Is Nothing Then Return Nothing
                If Not Proc.WaitForExit(1500) Then
                    Try
                        Proc.Kill()
                    Catch
                    End Try
                    Return Nothing
                End If
                Dim Output = Proc.StandardOutput.ReadToEnd().Trim().Trim("'"c)
                If Proc.ExitCode = 0 AndAlso Output <> "" Then Return Output
            End Using
        Catch
        End Try
        Return Nothing
    End Function

#End Region

#Region "桌面集成"

    ''' <summary>
    ''' Wayland 下窗口不携带图标，合成器按 AppId 匹配已安装的 .desktop 文件来显示任务栏图标。
    ''' 启动时在用户数据目录写入一份桌面项与图标，已有系统安装的桌面项时不覆盖。
    ''' </summary>
    Public Sub EnsureLinuxDesktopEntry()
        If Not OperatingSystem.IsLinux() Then Return
        Try
            Dim DesktopFile = IO.Path.Combine(DataHome, "applications", "PCL.Avalonia.desktop")
            Dim Existing = FindDesktopEntry("PCL.Avalonia.desktop")
            If Existing IsNot Nothing AndAlso Not IO.File.ReadAllText(Existing).Contains("X-PCL-Generated=true") Then Return
            '清理旧版本生成的 PCL.desktop，避免开始菜单出现两个图标
            Try
                Dim LegacyEntry = FindDesktopEntry("PCL.desktop")
                If LegacyEntry IsNot Nothing AndAlso IO.File.ReadAllText(LegacyEntry).Contains("X-PCL-Generated=true") Then IO.File.Delete(LegacyEntry)
            Catch ex As Exception
                Logger.Warn(ex, "清理旧桌面图标项失败")
            End Try
            'AppImage 运行时 ProcessPath 指向临时挂载目录，桌面项应指向 AppImage 文件本身
            Dim ExePath = Environment.GetEnvironmentVariable("APPIMAGE")
            If String.IsNullOrWhiteSpace(ExePath) Then ExePath = Environment.ProcessPath
            If String.IsNullOrWhiteSpace(ExePath) Then Return
            '图标放入 hicolor 主题
            Dim IconFile = IO.Path.Combine(DataHome, "icons", "hicolor", "256x256", "apps", "PCL.Avalonia.png")
            Using Stream = Platform.AssetLoader.Open(New Uri("avares://PCL.Avalonia/Assets/Images/icon.png"))
                Using Memory As New IO.MemoryStream()
                    Stream.CopyTo(Memory)
                    Dim Bytes = Memory.ToArray()
                    If Not IO.File.Exists(IconFile) OrElse Not IO.File.ReadAllBytes(IconFile).SequenceEqual(Bytes) Then
                        IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(IconFile))
                        IO.File.WriteAllBytes(IconFile, Bytes)
                    End If
                End Using
            End Using
            Dim ExecPath = """" & ExePath & """"
            If IO.Path.GetFileNameWithoutExtension(ExePath).Equals("dotnet", StringComparison.OrdinalIgnoreCase) Then
                Dim EntryAssembly = Reflection.Assembly.GetEntryAssembly()?.Location
                If Not String.IsNullOrWhiteSpace(EntryAssembly) Then ExecPath &= " """ & EntryAssembly & """"
            End If
            '任务管理器会先用 QIcon::hasThemeIcon 查询图标名，而 plasmashell 的图标主题缓存可能早于图标写入；
            '使用绝对路径可让 Plasma 直接加载文件，不受主题缓存影响
            Dim Content = String.Join(vbLf, {
                "[Desktop Entry]",
                "Type=Application",
                "Name=PCL.Avalonia",
                "GenericName=Game Launcher",
                "Comment=An unofficial cross-platform version of the Plain Craft Launcher.",
                "Comment[zh_CN]=PCL的非官方跨平台版本。",
                "Exec=" & ExecPath,
                "Icon=" & IconFile,
                "Terminal=false",
                "Categories=Game;",
                "StartupWMClass=PCL.Avalonia",
                "X-PCL-Generated=true",
                ""
            })
            If Not IO.File.Exists(DesktopFile) OrElse IO.File.ReadAllText(DesktopFile) <> Content Then
                IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(DesktopFile))
                IO.File.WriteAllText(DesktopFile, Content)
                Logger.Info($"已写入桌面图标项：{DesktopFile}")
                RefreshKdeServiceCache()
            End If
        Catch ex As Exception
            Logger.Warn(ex, "写入桌面图标项失败")
        End Try
    End Sub

    ''' <summary>
    ''' KDE 的服务数据库不会立即感知新写入的桌面项，后台重建一次缓存，让任务栏马上使用新图标。
    ''' </summary>
    Private Sub RefreshKdeServiceCache()
        If TypeOf Application.Current?.ApplicationLifetime IsNot Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime Then Return
        If Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")?.Contains("KDE", StringComparison.OrdinalIgnoreCase) <> True Then Return
        Try
            Dim FileName = If(IO.File.Exists("/usr/bin/kbuildsycoca6"), "/usr/bin/kbuildsycoca6",
                If(IO.File.Exists("/usr/bin/kbuildsycoca5"), "/usr/bin/kbuildsycoca5", Nothing))
            If FileName Is Nothing Then Return
            Process.Start(New ProcessStartInfo(FileName) With {
                .Arguments = "--noincremental",
                .UseShellExecute = False,
                .CreateNoWindow = True
            })
        Catch ex As Exception
            Logger.Warn(ex, "刷新 KDE 桌面项缓存失败")
        End Try
    End Sub

    Private Function FindDesktopEntry(FileName As String) As String
        Dim Folders As New List(Of String) From {DataHome}
        Dim DataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS")
        If String.IsNullOrWhiteSpace(DataDirs) Then DataDirs = "/usr/local/share:/usr/share"
        Folders.AddRange(DataDirs.Split(":"c, StringSplitOptions.RemoveEmptyEntries))
        For Each Folder In Folders
            Dim Candidate = IO.Path.Combine(Folder, "applications", FileName)
            If IO.File.Exists(Candidate) Then Return Candidate
        Next
        Return Nothing
    End Function

    Private ReadOnly Property DataHome As String
        Get
            Dim Folder = Environment.GetEnvironmentVariable("XDG_DATA_HOME")
            If String.IsNullOrWhiteSpace(Folder) Then Folder = IO.Path.Combine(UserProfile, ".local", "share")
            Return Folder
        End Get
    End Property

#End Region

End Module
