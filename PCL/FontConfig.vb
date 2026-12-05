' SPDX-License-Identifier: Apache-2.0
Imports Avalonia
Imports Avalonia.Media

''' <summary>
''' 全局字体配置：内嵌 PCLEnglish、MiSans 与 Twemoji，
''' 或按设置完全使用系统字体；emoji 固定走字体回退表，避免 Skia 选中系统彩色 emoji。
''' </summary>
Public Module FontConfig

    '内嵌字体（PCL 英文 + 小米 MiSans 中文 + Twemoji 表情）
    Public Const EmbeddedFamily As String =
        "avares://PCL.Avalonia/Assets/Fonts/PCLEnglish.ttf#PCL English, " &
        "avares://PCL.Avalonia/Assets/Fonts/MiSans-Regular.ttf#MiSans, " &
        "avares://PCL.Avalonia/Assets/Fonts/Twemoji.Mozilla.ttf#Twemoji Mozilla"

    'Twemoji 的 URI 形式（FontFallbacks 用）
    Public Const EmojiFamily As String =
        "avares://PCL.Avalonia/Assets/Fonts/Twemoji.Mozilla.ttf#Twemoji Mozilla"

    '系统 emoji 字体（Twemoji 不可用时的兜底）
    Private ReadOnly EmojiSystemFamily As String =
        If(OperatingSystem.IsWindows(), "Segoe UI Emoji", "Noto Color Emoji")

    'emoji / 符号区段
    Private ReadOnly EmojiRanges As String() =
        {"U+2190-21FF", "U+2300-23FF", "U+25A0-27BF", "U+2B00-2BFF", "U+1F000-1FAFF"}

    ''' <summary>
    ''' 各平台默认 UI 字体链（“使用系统字体”时使用）。
    ''' 优先读取当前桌面环境的字体设置，读不到时才退回各平台常见字体。
    ''' </summary>
    Public Function GetSystemFamily() As String
        If OperatingSystem.IsWindows() Then Return "Microsoft YaHei UI, Segoe UI, Segoe UI Emoji"
        If OperatingSystem.IsMacOS() Then Return "PingFang SC, Helvetica Neue, Apple Color Emoji"
        'Linux / BSD：KDE、GNOME 都把自己的字体写在配置里，fontconfig 的默认值往往不是用户实际设置
        Dim DesktopFont As String = GetDesktopFontFamily()
        If Not String.IsNullOrWhiteSpace(DesktopFont) Then Return DesktopFont & ", Noto Sans CJK SC, Noto Sans, Noto Color Emoji"
        Return "Noto Sans CJK SC, Noto Sans, Noto Color Emoji"
    End Function

    ''' <summary>
    ''' 读取当前桌面环境设置的界面字体（目前支持 KDE 与 GNOME），读不到返回空。
    ''' </summary>
    Private Function GetDesktopFontFamily() As String
        Try
            Dim Desktop As String = If(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"), "")
            Dim IsKde As Boolean = Desktop.IndexOf("KDE", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                   Environment.GetEnvironmentVariable("KDE_FULL_SESSION") = "true"
            If IsKde Then
                Dim Family As String = ReadKdeFont()
                If Not String.IsNullOrWhiteSpace(Family) Then Return Family
            End If
            Dim IsGnome As Boolean = Desktop.IndexOf("GNOME", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                     Desktop.IndexOf("Unity", StringComparison.OrdinalIgnoreCase) >= 0
            If IsGnome Then
                Dim Family As String = ReadGSettingsFont("org.gnome.desktop.interface", "font-name")
                If Not String.IsNullOrWhiteSpace(Family) Then Return Family
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取桌面环境字体失败")
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' 从 KDE 的 kdeglobals 读取 general/font，形如 “Noto Sans,10,-1,0,400,0,0,0,0,0”。
    ''' </summary>
    Private Function ReadKdeFont() As String
        Try
            Dim Candidates As New List(Of String)
            Dim ConfigHome As String = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME")
            If String.IsNullOrWhiteSpace(ConfigHome) Then ConfigHome = Path.Combine(ModPlatform.HomePath, ".config")
            Candidates.Add(Path.Combine(ConfigHome, "kdeglobals"))
            'KDE 5/6 也可能把字体放在 kdeglobals 的 [General] 段，另有 KDE4 的旧位置
            Candidates.Add(Path.Combine(ModPlatform.HomePath, ".kde4", "share", "config", "kdeglobals"))
            For Each FileName In Candidates
                If Not File.Exists(FileName) Then Continue For
                Dim InGeneral As Boolean = False
                For Each Line In File.ReadLines(FileName)
                    Dim Trimmed = Line.Trim()
                    If Trimmed.StartsWith("[") Then
                        InGeneral = Trimmed.Equals("[General]", StringComparison.OrdinalIgnoreCase)
                        Continue For
                    End If
                    If Not InGeneral Then Continue For
                    If Not Trimmed.StartsWith("font=", StringComparison.OrdinalIgnoreCase) Then Continue For
                    Dim Value As String = Trimmed.Substring("font=".Length)
                    Dim Family As String = Value.Split(","c)(0).Trim().Trim(""""c)
                    If Not String.IsNullOrWhiteSpace(Family) Then Return Family
                Next
            Next
        Catch ex As Exception
            Logger.Warn(ex, "读取 KDE 字体设置失败")
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' 通过 gsettings 读取 GNOME 的界面字体，形如 “Ubuntu 11”。
    ''' </summary>
    Private Function ReadGSettingsFont(Schema As String, Key As String) As String
        Try
            Dim Info As New ProcessStartInfo("gsettings") With {.UseShellExecute = False, .CreateNoWindow = True, .RedirectStandardOutput = True}
            Info.ArgumentList.Add("get")
            Info.ArgumentList.Add(Schema)
            Info.ArgumentList.Add(Key)
            Using Proc = Process.Start(Info)
                If Proc Is Nothing Then Return Nothing
                Dim Output As String = Proc.StandardOutput.ReadToEnd()
                Proc.WaitForExit(2000)
                If Proc.ExitCode <> 0 OrElse String.IsNullOrWhiteSpace(Output) Then Return Nothing
                '输出形如 'Ubuntu 11'，取字体名部分
                Dim Value As String = Output.Trim().Trim("'"c)
                Dim Family As String = Value.Substring(0, Math.Max(0, Value.LastIndexOf(" "c)))
                If String.IsNullOrWhiteSpace(Family) Then Return Nothing
                Return Family.Trim()
            End Using
        Catch ex As Exception
            Logger.Warn(ex, "读取 gsettings 字体失败")
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' 当前设置的字体族字符串。
    ''' </summary>
    Public Function ActiveFamily() As String
        Try
            Return If(Settings.Get(Of Boolean)("UiSystemFont"), GetSystemFamily(), EmbeddedFamily)
        Catch ex As Exception
            Return EmbeddedFamily
        End Try
    End Function

    ''' <summary>
    ''' 启动时构建字体管理器配置。需要在 Avalonia 初始化前调用。
    ''' </summary>
    Public Function Create() As FontManagerOptions
        Dim Options As New FontManagerOptions With {.DefaultFamilyName = ActiveFamily()}
        Try
            If Not Settings.Get(Of Boolean)("UiSystemFont") Then
                Dim Fallbacks As New List(Of FontFallback)
                For Each Range In EmojiRanges
                    '优先内嵌 Twemoji，缺失时退回系统 emoji 字体
                    Fallbacks.Add(New FontFallback With {
                        .FontFamily = New FontFamily(EmojiFamily),
                        .UnicodeRange = UnicodeRange.Parse(Range)
                    })
                    Fallbacks.Add(New FontFallback With {
                        .FontFamily = New FontFamily(EmojiSystemFamily),
                        .UnicodeRange = UnicodeRange.Parse(Range)
                    })
                Next
                Options.FontFallbacks = Fallbacks
            End If
        Catch ex As Exception
            Logger.Warn(ex, "构建字体回退配置失败")
        End Try
        Return Options
    End Function

    ''' <summary>
    ''' 运行中切换字体（设置变化或启动完成后调用）。
    ''' 通过更新全局动态资源 PCLFont 生效；emoji 回退表在启动时确定，切换后建议重启。
    ''' </summary>
    Public Sub ApplyRuntime()
        Try
            Dim Family As New FontFamily(ActiveFamily())
            Dim CurrentApp = Application.Current
            If CurrentApp IsNot Nothing Then CurrentApp.Resources("PCLFont") = Family
            Logger.Info($"应用界面字体：{ActiveFamily()}")
            '诊断：列出系统里能找到的字体族数量，便于确认桌面字体是否被 Skia 识别
            Try
                Dim Families = FontManager.Current.SystemFonts.Select(Function(f) f.Name).ToList()
                Dim FirstFamily As String = ActiveFamily().Split(","c)(0).Trim()
                Logger.Info($"系统字体共 {Families.Count} 个，是否包含 {FirstFamily}：{Families.Any(Function(n) n.Equals(FirstFamily, StringComparison.OrdinalIgnoreCase))}")
            Catch ex As Exception
                Logger.Warn(ex, "检查系统字体列表失败")
            End Try
            Dim MainWindow = ModMain.FrmMain
            If MainWindow IsNot Nothing Then
                MainWindow.FontFamily = Family
                MainWindow.InvalidateMeasure()
            End If
        Catch ex As Exception
            Logger.Warn(ex, "应用字体设置失败")
        End Try
    End Sub

End Module
