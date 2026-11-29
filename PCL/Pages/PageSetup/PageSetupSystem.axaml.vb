Public Class PageSetupSystem
    Inherits MyPageRight

    Private IsLoadedOnce As Boolean = False

    Public Sub New()
        InitControls()
    End Sub

    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        '重复加载部分
        PanBack.ScrollToHome()

        '非重复加载部分
        If IsLoadedOnce Then Return
        IsLoadedOnce = True

        AniControlEnabled += 1
        Reload()
        SliderLoad()
        AniControlEnabled -= 1

        RefreshDataFolderPanel()
        '网络代理卡片可折叠：折叠时只显示标题，展开后显示具体设置
        CardNetProxy.SwapControl = PanNetProxy
        '代理类型变化时只在“SOCKS5/HTTP”下显示地址与认证输入框
        RefreshProxyPanel()
        For Each Radio In {RadioNetProxySystem, RadioNetProxyNone, RadioNetProxySocks5, RadioNetProxyHttp}
            AddHandler Radio.Check, Sub() RefreshProxyPanel()
        Next
    End Sub

    Public Sub Reload()
        SettingService.RefreshSettings(Me)
    End Sub

    Public Sub Reset()
        Try
            SettingService.ResetSettings(Me)
            Logger.Info("已初始化启动器页设置")
            Hint("已初始化启动器页设置！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化启动器页设置失败", LogBehavior.Alert)
        End Try
        Reload()
    End Sub

    '滑动条

    Private Sub SliderLoad()
        SliderDownloadThread.GetHintText = Function(v) CStr(CInt(v) + 1)
        SliderDownloadSpeed.GetHintText =
        Function(v)
            Dim i = CInt(v)
            Select Case i
                Case Is <= 14
                    Return ((i + 1) * 0.1).ToString("0.0") & " M/s"
                Case Is <= 31
                    Return ((i - 11) * 0.5).ToString("0.0") & " M/s"
                Case Is <= 41
                    Return (i - 21).ToString() & " M/s"
                Case Else
                    Return "无限制"
            End Select
        End Function
        SliderDebugAnim.GetHintText = Function(v) If(CInt(v) > 29, "关闭", (CInt(v) / 10.0 + 0.1).ToString("0.0") & "x")
    End Sub

    Private Sub SliderDownloadThread_PreviewChange(sender As Object, e As RouteEventArgs) Handles SliderDownloadThread.PreviewChange
        If SliderDownloadThread.Value < 100 Then Return
        If Not Settings.Get(Of Boolean)("HintDownloadThread") Then
            Settings.Set("HintDownloadThread", True)
            MyMsgBox("如果设置过多的下载线程，可能会导致下载时出现非常严重的卡顿。" & vbCrLf &
                     "一般设置 64 线程即可满足大多数下载需求，除非你知道你在干什么，否则不建议设置更多的线程数！", "警告", "我知道了", IsWarn:=True)
        End If
    End Sub

    '调试模式

    Private Sub CheckDebugMode_Change(sender As Object, user As Boolean) Handles CheckDebugMode.Change
        If AniControlEnabled = 0 Then Hint("部分调试信息将在刷新或启动器重启后切换显示！", HintType.Blue, False)
    End Sub

    ''' <summary>
    ''' 启动器是否已经是最新版？
    ''' 若返回 Nothing，则代表无更新缓存文件或出错。
    ''' </summary>
    Public Shared Function IsLauncherNewest() As Boolean?
        Try
            '确认服务器公告是否正常
            Dim ServerContent As String = If(FileUtils.TryReadAsString(Path.Combine(PathTemp, "Cache", "Notice.cfg")), "")
            If ServerContent.Split("|").Count < 3 Then Return Nothing
            '确认是否为最新
            Return ServerContent.Split("|")(If(BuildType = BuildTypes.Release, 2, 1)) <= VersionCode
        Catch ex As Exception
            Logger.Error(ex, "确认启动器更新失败")
            Return Nothing
        End Try
    End Function

#Region "导出 / 导入设置"

    Private Sub BtnSystemSettingExp_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSystemSettingExp.Click
        Hint("该功能尚在开发中！")
    End Sub

    Private Sub BtnSystemSettingImp_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSystemSettingImp.Click
        Hint("该功能尚在开发中！")
    End Sub

#End Region


    '代理类型变化时只在“SOCKS5/HTTP”下显示地址与认证输入框
    Private Sub RefreshProxyPanel()
        If PanNetProxyCustom Is Nothing Then Return
        Dim Type As Integer = Settings.Get(Of Integer)("NetProxyType")
        PanNetProxyCustom.IsVisible = Type >= 2
    End Sub


    '数据目录设置（不走 Settings，因为它是决定数据目录位置本身的前置配置）

    Private Sub RefreshDataFolderPanel()
        Try
            Dim Entry = ModDataPath.ReadEntry()
            '程序所在目录不可写时（例如安装在 /usr/bin）不能使用便携模式，直接禁用该选项
            Dim PortableAvailable As Boolean = ModDataPath.IsWritable(ModDataPath.ExeBasePath)
            RadioDataModePortable.IsEnabled = PortableAvailable
            RadioDataModePortable.Opacity = If(PortableAvailable, 1, 0.45)
            AniControlEnabled += 1
            Select Case Entry.Mode
                Case DataMode.Portable
                    '记录是便携但目录已不可写（例如从可写位置移动到了 /usr/bin），显示为系统模式
                    If PortableAvailable Then
                        RadioDataModePortable.SetChecked(True, False)
                    Else
                        RadioDataModeSystem.SetChecked(True, False)
                    End If
                Case DataMode.Custom : RadioDataModeCustom.SetChecked(True, False)
                Case Else : RadioDataModeSystem.SetChecked(True, False)
            End Select
            TextDataFolderCustom.Text = If(Entry.Mode = DataMode.Custom, If(Entry.CustomPath, ""), ModDataPath.PortableDataPath)
            PanDataFolderCustom.IsVisible = Entry.Mode = DataMode.Custom
            AniControlEnabled -= 1
        Catch ex As Exception
            Logger.Warn(ex, "刷新数据目录设置失败")
        End Try
    End Sub

    Private Sub RadioDataMode_Check(sender As Object, e As RouteEventArgs) Handles RadioDataModeSystem.Check, RadioDataModePortable.Check, RadioDataModeCustom.Check
        If AniControlEnabled <> 0 Then Return
        PanDataFolderCustom.IsVisible = RadioDataModeCustom.Checked
        If RadioDataModeCustom.Checked Then
            If String.IsNullOrWhiteSpace(TextDataFolderCustom.Text) Then TextDataFolderCustom.Text = PathData
            Return '自定义路径在失焦或点击保存时再写入
        End If
        SaveDataFolderMode()
    End Sub

    Private Sub TextDataFolderCustom_Change(sender As Object, e As RoutedEventArgs)
        If AniControlEnabled <> 0 OrElse Not RadioDataModeCustom.Checked Then Return
        SaveDataFolderMode()
    End Sub

    Private Sub SaveDataFolderMode()
        Try
            If RadioDataModePortable.Checked Then
                If Not ModDataPath.IsWritable(ModDataPath.ExeBasePath) Then
                    Hint("程序所在目录不可写，无法使用便携模式", HintType.Red)
                    AniControlEnabled += 1
                    RadioDataModeSystem.SetChecked(True, True)
                    AniControlEnabled -= 1
                    Return
                End If
                ModDataPath.WriteEntry(DataMode.Portable)
            ElseIf RadioDataModeCustom.Checked Then
                Dim Custom As String = If(TextDataFolderCustom.Text, "").Trim()
                If Custom = "" Then Return
                If Not IO.Path.IsPathRooted(Custom) Then
                    Hint("自定义目录需要填写完整路径", HintType.Red)
                    Return
                End If
                ModDataPath.WriteEntry(DataMode.Custom, Custom)
            Else
                ModDataPath.WriteEntry(DataMode.System)
            End If
            Hint("数据目录设置已保存，重启启动器后生效", HintType.Blue)
        Catch ex As Exception
            Logger.Warn(ex, "保存数据目录设置失败")
            Hint("保存数据目录设置失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnDataFolderOpen_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnDataFolderOpen.Click
        OpenExplorer(PathData)
    End Sub

    Private Sub BtnDataFolderBrowse_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnDataFolderBrowse.Click
        Try
            Dim Selected As String = Dialogs.SelectFolder("选择数据目录", False, PathData).FirstOrDefault
            If String.IsNullOrWhiteSpace(Selected) Then Return
            TextDataFolderCustom.Text = Selected
            RadioDataModeCustom.SetChecked(True, True)
        Catch ex As Exception
            Logger.Warn(ex, "选择数据目录失败")
        End Try
    End Sub

End Class
