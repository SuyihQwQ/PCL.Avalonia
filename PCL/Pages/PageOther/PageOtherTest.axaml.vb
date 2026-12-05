Imports System.Globalization
Imports Avalonia.LogicalTree

''' <summary>
''' “更多”页面的百宝箱子页面。
''' </summary>
Public Class PageOtherTest
    Inherits MyPageRight

    Public Sub New()
        InitControls()
    End Sub

#Region "系统信息"

    Private _SystemInfoRefreshing As Boolean

    Private Sub PageOtherTest_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        ApplySystemInfoLanguageFallbacks()
        RefreshSystemInfo()
        '内存清理依赖 Windows API，其他平台置灰
        BtnMemoryOptimize.IsEnabled = ModPlatform.SupportsRamOptimize
    End Sub

    ''' <summary>
    ''' 译文词条尚未加入语言资源时（LangSystemInfoTitle 缺失），用 Tag 中的中文兜底，避免卡片标题与字段名显示为空。
    ''' 译文加入后 DynamicResource 会正常生效，这段兜底不再执行。
    ''' </summary>
    Private Sub ApplySystemInfoLanguageFallbacks()
        Try
            If ModSystemInfo.GetLangText("LangSystemInfoTitle", Nothing) IsNot Nothing Then Return
            If String.IsNullOrEmpty(CardSystemInfo.Title) Then CardSystemInfo.Title = "系统信息"
            For Each LogicalChild In CardSystemInfo.GetLogicalDescendants()
                Dim Label = TryCast(LogicalChild, TextBlock)
                If Label Is Nothing Then Continue For
                Dim Fallback = TryCast(Label.Tag, String)
                If Not String.IsNullOrEmpty(Fallback) AndAlso String.IsNullOrEmpty(Label.Text) Then Label.Text = Fallback
            Next
        Catch ex As Exception
            Logger.Warn(ex, "初始化系统信息卡片语言兜底失败")
        End Try
    End Sub

    ''' <summary>
    ''' 异步刷新系统信息卡片：所有字段在后台线程读取，完成后回到 UI 线程更新文本。
    ''' 数据由 ModSystemInfo 缓存，页面反复进入不会重复读取文件；页面已销毁时更新的只是普通属性，不会崩溃。
    ''' </summary>
    Public Sub RefreshSystemInfo()
        If _SystemInfoRefreshing Then Return
        _SystemInfoRefreshing = True
        RunInNewThread(
        Sub()
            Dim Info = ModSystemInfo.GetSystemInfo(ForceRefresh:=True)
            RunInUi(
            Sub()
                _SystemInfoRefreshing = False
                Try
                    ApplySystemInfo(Info)
                Catch ex As Exception
                    Logger.Warn(ex, "更新系统信息卡片失败")
                End Try
            End Sub)
        End Sub, "Refresh System Info")
    End Sub

    Private Sub ApplySystemInfo(Info As ModSystemInfo.SystemInfoData)
        If Info Is Nothing Then Return
        LabSystemInfoHostname.Text = ModSystemInfo.LocalizeUnknown(Info.Hostname)
        LabSystemInfoOperatingSystem.Text = ModSystemInfo.LocalizeUnknown(Info.OperatingSystem)
        LabSystemInfoArchitecture.Text = ModSystemInfo.LocalizeUnknown(Info.Architecture)
        LabSystemInfoUptime.Text = ModSystemInfo.LocalizeUnknown(Info.Uptime)
        LabSystemInfoDesktop.Text = ModSystemInfo.LocalizeUnknown(Info.DesktopEnvironment)
        LabSystemInfoCpu.Text = ModSystemInfo.LocalizeUnknown(Info.Cpu)
        LabSystemInfoGpu.Text = ModSystemInfo.LocalizeUnknown(Info.Gpu)
        LabSystemInfoMemory.Text = ModSystemInfo.LocalizeUnknown(Info.Memory)
        LabSystemInfoLauncher.Text = ModSystemInfo.LocalizeUnknown(Info.Launcher)

        Dim LogoData = ModSystemInfo.GetOsLogoData(Info.OsLogoKey)
        If String.IsNullOrEmpty(LogoData) Then Return
        Try
            PathOsLogo.Data = Geometry.Parse(LogoData)
        Catch ex As Exception
            Logger.Warn(ex, "解析操作系统图标失败")
        End Try
    End Sub

#End Region

    Public Shared Sub StartCustomDownload(Url As String, FileName As String, Optional Folder As String = Nothing)
    End Sub
    Public Shared Sub Jrrp()
    End Sub
    Public Shared Sub RubbishClear()
    End Sub
    ''' <summary>
    ''' 手动清理内存：无管理员权限时以管理员权限重启自身执行，Windows 之外不可用。
    ''' </summary>
    Public Shared Sub MemoryOptimize(ShowHint As Boolean)
        If Not OperatingSystem.IsWindows() Then
            If ShowHint Then Hint("内存清理目前仅在 Windows 上可用", HintType.Red)
            Return
        End If
        Try
            Dim ClearedKb As Long
            If WindowsUtils.HasAdminRole() Then
                Dim RamBefore As Long = GetAvailablePhysicalMemory()
                MemoryOptimizeInternal(False)
                Dim RamAfter As Long = GetAvailablePhysicalMemory()
                ClearedKb = Math.Max(0, (RamAfter - RamBefore) \ 1024)
            Else
                '清理系统文件缓存需要管理员权限，与原版一致：以管理员权限重启后执行
                Dim Code As Integer = RunAsAdmin("--memory")
                If Code < 0 Then
                    If ShowHint Then Hint("内存清理失败，请以管理员身份运行 PCL 后重试", HintType.Red)
                    Return
                End If
                ClearedKb = Code
            End If
            If ShowHint Then
                If ClearedKb >= 1024 Then
                    Hint($"已清理 {ClearedKb / 1024.0:0.0} MB 内存", HintType.Green)
                Else
                    Hint($"已清理 {ClearedKb} KB 内存", HintType.Green)
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "内存清理失败")
            If ShowHint Then Hint("内存清理失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    ''' <summary>
    ''' 实际执行内存清理：清空各进程工作集与系统文件缓存（后者需要管理员权限）。
    ''' </summary>
    Public Shared Sub MemoryOptimizeInternal(ShowHint As Boolean)
        If Not OperatingSystem.IsWindows() Then Return
        Dim CurrentId As Integer = Environment.ProcessId
        For Each Proc In Process.GetProcesses()
            Try
                If Proc.Id = CurrentId Then Continue For
                EmptyWorkingSet(Proc.Handle)
            Catch
                '权限不足或进程已退出，跳过
            End Try
        Next
        Try
            EmptyWorkingSet(Process.GetCurrentProcess().Handle)
        Catch
        End Try
        Try
            '清空系统文件缓存（需要 SeIncreaseQuotaPrivilege，即管理员权限）
            SetSystemFileCacheSize(-1, -1, 0)
        Catch
        End Try
        If ShowHint Then Hint("已清理内存", HintType.Green)
    End Sub

    <Runtime.InteropServices.DllImport("psapi.dll", SetLastError:=True)>
    Private Shared Function EmptyWorkingSet(hProcess As IntPtr) As Boolean
    End Function

    <Runtime.InteropServices.DllImport("kernel32.dll", SetLastError:=True)>
    Private Shared Function SetSystemFileCacheSize(MinimumFileCacheSize As IntPtr, MaximumFileCacheSize As IntPtr, Flags As UInteger) As Boolean
    End Function


    ''' <summary>
    ''' 随机“回声洞”内容，对应 {cave} 替换标记。
    ''' </summary>
    Public Shared Function GetRandomCave() As String
        Return RandomOne(New List(Of String) From {
            "百宝箱的彩蛋内容不包含在开源移植版中。",
            "这里是 PCL 的回声洞，原版会随机显示社区留言。",
            "PCL.Avalonia 由社区维护，与原版 PCL 无隶属关系。",
            "如果你发现了 Bug，欢迎在 GitHub 仓库提交反馈。"
        })
    End Function

    Public Shared Function GetRandomHint() As String
        Return RandomOne(New List(Of String) From {
            "你可以在 设置 → 启动 中调整游戏内存分配。",
            "在 设置 → 个性化 中可以更换主题颜色和背景图片。",
            "把背景图片放进 PCL 数据文件夹的 Pictures 文件夹，PCL 会在每次启动时随机加载一张。",
            "PCL.Avalonia 是原版 PCL 的跨平台移植版本。",
            "遇到问题时，可以在 更多 → 帮助 中查找常见问题的解决办法。"
        })
    End Function
    Public Shared Function GetRandomPresetHint() As String
        Return ""
    End Function

    Private Sub BtnMemoryOptimize_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnMemoryOptimize.Click
        RunInNewThread(
        Sub()
            MemoryOptimize(True)
        End Sub, "Memory Optimize")
    End Sub

    '检测中国用户
    Private Sub BtnDetectChinaUser_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnDetectChinaUser.Click
        Hint("正在检测……", Log:=False)
        '字体枚举在 UI 线程执行，避免平台字体服务在后台线程出错
        Dim SongFont = FindSongFont()
        RunInNewThread(
        Sub()
            Try
                Dim Score As Integer = 0
                Dim Lines As New List(Of String)
                '系统时区
                Dim Zone = TimeZoneInfo.Local
                Dim Offset = Zone.GetUtcOffset(Date.Now)
                Dim IsChinaZone As Boolean = Offset = TimeSpan.FromHours(8)
                If IsChinaZone Then Score += 1
                Dim OffsetSign As String = If(Offset < TimeSpan.Zero, "-", "+")
                Lines.Add($"系统时区：{If(IsChinaZone, "+1", "+0")}（{Zone.Id}，UTC{OffsetSign}{Offset.Duration.ToString("hh\:mm")}）")
                '系统语言
                Dim Language = CultureInfo.CurrentUICulture.Name
                Dim IsChineseLanguage As Boolean = Language.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                If IsChineseLanguage Then Score += 1
                Lines.Add($"系统语言：{If(IsChineseLanguage, "+1", "+0")}（{Language}）")
                '安装字体
                If SongFont IsNot Nothing Then Score += 1
                Lines.Add($"安装字体：{If(SongFont IsNot Nothing, "+1", "+0")}（{If(SongFont, "未找到宋体")}）")
                'IP 地区
                Dim Country = GetIpCountry()
                Dim IsChinaIp As Boolean = IsChinaCountry(Country)
                If IsChinaIp Then Score += 1
                Lines.Add($"IP 地区：{If(IsChinaIp, "+1", "+0")}（{If(String.IsNullOrEmpty(Country), "查询失败", Country)}）")
                Dim Result = String.Join(vbCrLf, Lines) & vbCrLf & vbCrLf &
                             GetChinaUserResult(Score) & vbCrLf & "（检测结果仅供参考）"
                RunInUi(Sub() MyMsgBox(Result, "中国用户检测"))
            Catch ex As Exception
                Logger.Error(ex, "检测中国用户失败")
                RunInUi(Sub() MyMsgBox("检测失败：" & ex.Message, "中国用户检测", IsWarn:=True))
            End Try
        End Sub, "Detect China User")
    End Sub

    Private Shared Function GetChinaUserResult(Score As Integer) As String
        Select Case Score
            Case 0
                Return "你应该不是中国用户"
            Case 1
                Return "你有可能是中国用户"
            Case 2
                Return "你很可能是中国用户"
            Case 3
                Return "你极可能是中国用户"
            Case Else
                Return "你就是中国用户😈😈"
        End Select
    End Function

    ''' <summary>
    ''' 查找系统中的宋体类字体，返回字体名；未找到时返回 Nothing。
    ''' </summary>
    Private Shared Function FindSongFont() As String
        Try
            For Each Family In FontManager.Current.SystemFonts
                Dim Name = Family.Name
                If String.IsNullOrEmpty(Name) Then Continue For
                If Name.Contains("SimSun") OrElse Name.Contains("宋体") OrElse Name.Contains("NSimSun") OrElse
                   Name.Contains("新宋体") OrElse Name.Contains("Songti") OrElse Name.Contains("STSong") Then
                    Return Name
                End If
            Next
        Catch ex As Exception
            Logger.Warn(ex, "枚举系统字体失败")
        End Try
        If OperatingSystem.IsWindows() Then
            Dim WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows)
            If Not String.IsNullOrEmpty(WindowsFolder) Then
                For Each FileName In {"simsun.ttc", "simsun.ttf"}
                    If FileUtils.Exists(Path.Combine(WindowsFolder, "Fonts", FileName)) Then Return "SimSun"
                Next
            End If
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' 通过公开 API 查询当前 IP 的国家/地区。失败时返回 Nothing。
    ''' </summary>
    Private Shared Function GetIpCountry() As String
        Try
            Dim Text = NetRequestByLoader("https://myip.ipip.net", 8000, IsJson:=False, SimulateBrowserHeaders:=True)
            Dim Match = System.Text.RegularExpressions.Regex.Match(Text, "来自于[：:]\s*([^\s]+)")
            If Match.Success Then
                Dim Country = Match.Groups(1).Value
                If Not String.IsNullOrEmpty(Country) AndAlso Not Country.Contains(ChrW(&HFFFD)) Then Return Country
            End If
            If Text.Contains("中国") Then Return "中国"
        Catch ex As Exception
            Logger.Warn(ex, "查询 IP 地区失败（myip.ipip.net）")
        End Try
        Try
            Dim Country = NetRequestByLoader("https://api.country.is/", 8000, IsJson:=True, SimulateBrowserHeaders:=True).DeserializeJson(Of JObject)()("country")?.ToString
            If Not String.IsNullOrWhiteSpace(Country) Then Return Country
        Catch ex As Exception
            Logger.Warn(ex, "查询 IP 地区失败（api.country.is）")
        End Try
        Try
            Dim Json = NetRequestByLoader("https://ipwho.is/", 8000, IsJson:=True, SimulateBrowserHeaders:=True).DeserializeJson(Of JObject)
            Dim Country = If(Json("country_code")?.ToString, Json("country")?.ToString)
            If Not String.IsNullOrWhiteSpace(Country) Then Return Country
        Catch ex As Exception
            Logger.Warn(ex, "查询 IP 地区失败（ipwho.is）")
        End Try
        Try
            Dim Country = NetRequestByLoader("https://ipinfo.io/json", 8000, IsJson:=True, SimulateBrowserHeaders:=True).DeserializeJson(Of JObject)()("country")?.ToString
            If Not String.IsNullOrWhiteSpace(Country) Then Return Country
        Catch ex As Exception
            Logger.Warn(ex, "查询 IP 地区失败（ipinfo.io）")
        End Try
        Return Nothing
    End Function

    Private Shared Function IsChinaCountry(Country As String) As Boolean
        If String.IsNullOrWhiteSpace(Country) Then Return False
        Dim Value = Country.Trim
        Return Value.Equals("CN", StringComparison.OrdinalIgnoreCase) OrElse
               Value.Contains("中国") OrElse Value.Contains("China", StringComparison.OrdinalIgnoreCase)
    End Function

End Class
