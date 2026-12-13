Public Class PageSetupSystem
    Inherits MyPageRight

    Private IsLoadedOnce As Boolean = False

    Public Sub New()
        InitControls()
    End Sub

    Private _SuppressModeCheck As Boolean

    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        '输入框做成只读按钮样式：在隧道阶段接管点击，避免被 MyTextBox 内部处理吞掉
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
    End Sub

    Private Sub SliderDownloadThread_PreviewChange(sender As Object, e As RouteEventArgs) Handles SliderDownloadThread.PreviewChange
        If SliderDownloadThread.Value < 100 Then Return
        If Not Settings.Get(Of Boolean)("HintDownloadThread") Then
            Settings.Set("HintDownloadThread", True)
            MyMsgBox("如果设置过多的下载线程，可能会导致下载时出现非常严重的卡顿。" & vbCrLf &
                     "一般设置 64 线程即可满足大多数下载需求，除非你知道你在干什么，否则不建议设置更多的线程数！", "警告", "我知道了", IsWarn:=True)
        End If
    End Sub


    ''' <summary>
    ''' 启动器是否已经是最新版？
    ''' 若返回 Nothing，则代表无更新缓存文件或出错。
    ''' </summary>
    ''' <summary>
    ''' 启动器是否已经是最新版？返回 Nothing 表示没有可用的版本信息。
    ''' 版本号来自公告源，与公告一起下发。
    ''' </summary>
    Public Shared Function IsLauncherNewest() As Boolean?
        Return ModNotice.IsLauncherNewest()
    End Function

#Region "导出 / 导入设置"

    ''' <summary>调试模式改动后提示需要刷新或重启才完全生效。</summary>
    Private Sub CheckDebugMode_Change(sender As Object, user As Boolean) Handles CheckDebugMode.Change
        If AniControlEnabled <> 0 Then Return
        Hint("部分调试信息将在刷新或启动器重启后切换显示！", Log:=False)
    End Sub

#End Region


    '代理类型变化时只在“SOCKS5/HTTP”下显示地址与认证输入框
    Private Sub RefreshProxyPanel()
        If PanNetProxyCustom Is Nothing Then Return
        Dim Type As Integer = Settings.Get(Of Integer)("NetProxyType")
        PanNetProxyCustom.IsVisible = Type >= 2
    End Sub


    '数据目录设置（不走 Settings，因为它是决定数据目录位置本身的前置配置）

    ''' <summary>切换前的模式，取消时用于回退界面显示。</summary>
    ''' <summary>进入页面时记录的模式，取消时用它恢复界面。</summary>
    Private _DataModeBeforeEdit As DataMode = DataMode.Undecided
    Private _LastMode As DataMode = DataMode.Undecided
    Private _LastCustomPath As String = Nothing
    Private _DataPathBeforeEdit As String = Nothing

    Private Sub RefreshDataFolderPanel()
        Try
            '启动器所在目录不可写时只能选手动更新或不更新：自动更新项置灰
            Dim UpdateWritable As Boolean = ModLauncherUpdate.CanSelfUpdate
            Dim AutoItem As MyComboBoxItem = Nothing
            For Each Candidate In ComboUpdateMode.Items.OfType(Of MyComboBoxItem)()
                Dim Content As String = If(Candidate.Content Is Nothing, "", Candidate.Content.ToString())
                If Content = Lang("LangPageSetupSystemUpdateModeAuto") Then AutoItem = Candidate
            Next
            If AutoItem IsNot Nothing Then
                AutoItem.IsEnabled = UpdateWritable
                AutoItem.Opacity = If(UpdateWritable, 1, 0.45)
            End If
            If Not UpdateWritable AndAlso Settings.Get(Of Integer)("LauncherUpdateMode") = ModLauncherUpdate.UpdateModes.Auto Then
                Settings.Set("LauncherUpdateMode", ModLauncherUpdate.UpdateModes.Manual)
                ComboUpdateMode.SelectedIndex = ModLauncherUpdate.UpdateModes.Manual
            End If
            '未在构建时注入公告地址时，把公告相关设置置灰（保留位置，不隐藏）
            Dim NoticeAvailable As Boolean = ModNotice.IsNoticeEnabled
            LabNoticeLevel.IsEnabled = NoticeAvailable
            LabNoticeLevel.Opacity = If(NoticeAvailable, 1, 0.45)
            PanNoticeRow.IsEnabled = NoticeAvailable
            PanNoticeRow.Opacity = If(NoticeAvailable, 1, 0.45)
            Dim Entry = ModDataPath.ReadEntry()
            _DataModeBeforeEdit = Entry.Mode
            _DataPathBeforeEdit = Entry.CustomPath
            _LastMode = Entry.Mode
            _LastCustomPath = Entry.CustomPath
            '程序所在目录不可写时（例如安装在 /usr/bin）不能使用单实例模式，直接禁用该选项
            Dim SingleAvailable As Boolean = ModDataPath.IsWritable(ModDataPath.ExeBasePath)
            RadioDataModePortable.IsEnabled = SingleAvailable
            RadioDataModePortable.Opacity = If(SingleAvailable, 1, 0.45)
            _SuppressModeCheck = True
            AniControlEnabled += 1
            Select Case Entry.Mode
                Case DataMode.SingleInstance
                    If SingleAvailable Then
                        RadioDataModePortable.SetChecked(True, False)
                    Else
                        RadioDataModeSystem.SetChecked(True, False)
                    End If
                Case DataMode.Custom
                    RadioDataModeCustom.SetChecked(True, False)
                Case Else
                    RadioDataModeSystem.SetChecked(True, False)
            End Select
            TextDataFolderCustom.Text = If(Entry.Mode = DataMode.Custom, If(Entry.CustomPath, ""), ModDataPath.PortableDataPath)
            PanDataFolderCustom.IsVisible = Entry.Mode = DataMode.Custom
            AniControlEnabled -= 1
            _SuppressModeCheck = False
        Catch ex As Exception
            Logger.Warn(ex, "刷新数据目录设置失败")
        End Try
    End Sub

    Private Sub RadioDataMode_Check(sender As Object, e As RouteEventArgs) Handles RadioDataModeSystem.Check, RadioDataModePortable.Check, RadioDataModeCustom.Check
        If _SuppressModeCheck OrElse AniControlEnabled <> 0 Then Return
        PanDataFolderCustom.IsVisible = RadioDataModeCustom.Checked
        If RadioDataModeCustom.Checked Then
            '切到自定义时立刻弹一次选择器
            If String.IsNullOrWhiteSpace(TextDataFolderCustom.Text) Then TextDataFolderCustom.Text = If(_LastCustomPath, PathData)
            If e IsNot Nothing AndAlso Not e.RaiseByMouse Then Return
            PickCustomDataFolder()
            Return
        End If
        CommitDataFolderMode()
    End Sub

    ''' <summary>选择自定义数据目录，用户取消时回退到之前的模式。</summary>
    Friend Sub PickCustomDataFolder()
        '取消时：本来就在自定义模式就回到上一个自定义文件夹，其它模式则回到原来的模式
        Dim WasCustom As Boolean = _LastMode = DataMode.Custom
        Dim PreviousCustom As String = If(WasCustom, If(_LastCustomPath, ""), If(TextDataFolderCustom.Text, ""))
        Try
            Dim StartFolder As String = If(String.IsNullOrWhiteSpace(TextDataFolderCustom.Text), PathData, TextDataFolderCustom.Text.Trim())
            Dim Selected As String = Dialogs.SelectFolder("选择数据目录", False, StartFolder).FirstOrDefault
            If String.IsNullOrWhiteSpace(Selected) Then
                If WasCustom Then
                    TextDataFolderCustom.Text = PreviousCustom
                    Hint("未选择文件夹，已保留上一个自定义目录。", HintType.Blue, False)
                Else
                    RestoreDataModeSelection()
                End If
                Return
            End If
            TextDataFolderCustom.Text = Selected
            '确保当前处于自定义模式后再提交，避免写入成其它模式
            If Not RadioDataModeCustom.Checked Then
                _SuppressModeCheck = True
                AniControlEnabled += 1
                RadioDataModeCustom.SetChecked(True, False)
                AniControlEnabled -= 1
                _SuppressModeCheck = False
            End If
            CommitDataFolderMode(Selected)
        Catch ex As Exception
            Logger.Warn(ex, "选择数据目录失败")
            Hint("打开文件夹选择器失败，请稍后重试。", HintType.Red)
        End Try
    End Sub


    ''' <summary>
    ''' 提交数据目录切换。目标目录已有配置时直接写入；没有时询问迁移 / 新建 / 取消。
    ''' </summary>
    Private Sub CommitDataFolderMode(Optional SelectedPath As String = Nothing)
        Try
            Dim TargetMode As DataMode
            Dim TargetBase As String
            If RadioDataModePortable.Checked Then
                If Not ModDataPath.IsWritable(ModDataPath.ExeBasePath) Then
                    Hint("启动器所在目录不可写，无法使用单实例模式。", HintType.Red)
                    RefreshDataFolderPanel()
                    Return
                End If
                TargetMode = DataMode.SingleInstance
                TargetBase = ModDataPath.ExeBasePath
            ElseIf RadioDataModeCustom.Checked Then
                Dim Custom As String = If(TextDataFolderCustom.Text, "").Trim()
                If Custom = "" Then Return
                If Not IO.Path.IsPathRooted(Custom) Then
                    Hint("自定义目录需要填写完整路径。", HintType.Red)
                    Return
                End If
                TargetMode = DataMode.Custom
                TargetBase = Custom
            Else
                TargetMode = DataMode.GlobalMode
                TargetBase = ModPlatform.HomePath
            End If
            '自定义模式直接用选中的文件夹作为数据目录，其余模式在根目录下建 PCL.Avalonia
            Dim TargetData As String = If(TargetMode = DataMode.Custom,
                PathUtils.AddSlashSuffix(TargetBase), PathUtils.AddSlashSuffix(IO.Path.Combine(TargetBase, "PCL.Avalonia")))
            Dim HasConfig As Boolean = IO.Directory.Exists(TargetData) AndAlso
                (IO.File.Exists(IO.Path.Combine(TargetData, "Setup.ini")) OrElse IO.File.Exists(IO.Path.Combine(TargetData, "Registry.ini")))
            If HasConfig Then
                ModDataPath.WriteEntry(TargetMode, If(TargetMode = DataMode.Custom, TargetBase, Nothing))
                _LastMode = TargetMode
                If TargetMode = DataMode.Custom Then _LastCustomPath = TargetBase
                Hint($"已切换数据目录：{TargetData}，重启启动器后生效。", HintType.Green)
                Return
            End If
            '目标没有配置：询问
            Dim Choice As Integer = MyMsgBox(
                $"目标目录还没有 PCL.Avalonia 配置：{vbCrLf}{TargetData}{vbCrLf}{vbCrLf}" &
                "是否把当前的数据目录迁移过去？" & vbCrLf &
                "· 迁移：移动现有配置与存档数据到新位置，并立即重启启动器" & vbCrLf &
                "· 新建：保持现有数据不动，在新位置重新开始，重启后生效",
                "切换数据目录", "迁移", "新建", "取消")
            Select Case Choice
                Case 1
                    MigrateDataFolder(TargetMode, TargetBase, TargetData)
                Case 2
                    ModDataPath.WriteEntry(TargetMode, If(TargetMode = DataMode.Custom, TargetBase, Nothing))
                    _LastMode = TargetMode
                    If TargetMode = DataMode.Custom Then _LastCustomPath = TargetBase
                    Hint($"已切换数据目录：{TargetData}，重启启动器后生效。", HintType.Green)
                Case Else
                    RestoreDataModeSelection()
            End Select
        Catch ex As Exception
            Logger.Warn(ex, "保存数据目录设置失败")
            Hint("保存数据目录设置失败：" & ex.Message, HintType.Red)
            RefreshDataFolderPanel()
        End Try
    End Sub

    ''' <summary>取消时恢复成进入页面前的选择，保证用户总能改回去。</summary>
    Private Sub RestoreDataModeSelection()
        _SuppressModeCheck = True
        AniControlEnabled += 1
        Try
            Select Case _DataModeBeforeEdit
                Case DataMode.SingleInstance
                    RadioDataModePortable.SetChecked(True, False)
                Case DataMode.Custom
                    RadioDataModeCustom.SetChecked(True, False)
                Case Else
                    RadioDataModeSystem.SetChecked(True, False)
            End Select
            TextDataFolderCustom.Text = If(_DataModeBeforeEdit = DataMode.Custom, If(_DataPathBeforeEdit, ""), ModDataPath.PortableDataPath)
            PanDataFolderCustom.IsVisible = _DataModeBeforeEdit = DataMode.Custom
        Finally
            AniControlEnabled -= 1
            _SuppressModeCheck = False
        End Try
    End Sub

    ''' <summary>把当前数据目录整体移动到目标位置，写入配置后立即重启。</summary>
    Private Sub MigrateDataFolder(TargetMode As DataMode, TargetBase As String, TargetData As String)
        Try
            Hint("正在迁移数据目录……")
            IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(TargetData.TrimEnd("\"c, "/"c)))
            DirectoryUtils.Create(TargetData)
            For Each Entry In IO.Directory.EnumerateFileSystemEntries(PathData)
                Dim Name As String = IO.Path.GetFileName(Entry)
                Dim Dest As String = IO.Path.Combine(TargetData, Name)
                If IO.Directory.Exists(Entry) Then
                    DirectoryUtils.Move(Entry, Dest)
                Else
                    IO.File.Move(Entry, Dest, True)
                End If
            Next
            ModDataPath.WriteEntry(TargetMode, If(TargetMode = DataMode.Custom, TargetBase, Nothing))
            Logger.Info($"数据目录已迁移：{PathData} → {TargetData}")
            Hint("迁移完成，正在重启启动器……", HintType.Green)
            RestartLauncher()
        Catch ex As Exception
            Logger.Error(ex, "迁移数据目录失败")
            Hint("迁移失败：" & ex.Message, HintType.Red)
            RefreshDataFolderPanel()
        End Try
    End Sub

    ''' <summary>重启启动器（AppImage 需要重启 AppImage 文件本身）。</summary>
    Private Sub RestartLauncher()
        Try
            Dim ExePath As String = ModDataPath.AppImagePath
            If String.IsNullOrWhiteSpace(ExePath) Then ExePath = Environment.ProcessPath
            If String.IsNullOrWhiteSpace(ExePath) Then Return
            Process.Start(New ProcessStartInfo(ExePath) With {.UseShellExecute = True})
            ModMain.FrmMain?.EndProgram(False)
        Catch ex As Exception
            Logger.Warn(ex, "重启启动器失败")
            Hint("请手动重启启动器以应用设置。", HintType.Red)
        End Try
    End Sub


    ''' <summary>选择“不更新”时需要二次确认，取消则回到手动更新。</summary>
    Private UpdatingUpdateMode As Boolean
    Private Sub ComboUpdateMode_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If UpdatingUpdateMode OrElse AniControlEnabled <> 0 Then Return
        If Settings.Get(Of Integer)("LauncherUpdateMode") = ModLauncherUpdate.UpdateModes.Auto AndAlso Not ModLauncherUpdate.CanSelfUpdate Then
            Hint("启动器所在目录不可写，无法自动更新，请选择手动更新。", HintType.Red)
            UpdatingUpdateMode = True
            Try
                Settings.Set("LauncherUpdateMode", ModLauncherUpdate.UpdateModes.Manual)
                ComboUpdateMode.SelectedIndex = ModLauncherUpdate.UpdateModes.Manual
            Finally
                UpdatingUpdateMode = False
            End Try
            Return
        End If
        If Settings.Get(Of Integer)("LauncherUpdateMode") <> ModLauncherUpdate.UpdateModes.None Then Return
        '先立刻收起下拉弹层，等它真正关掉再弹确认框
        ComboUpdateMode.CloseDropDownNow()
        Dim Confirmed As Boolean = False
        Dispatcher.UIThread.Post(Sub()
                                     Try
                                         Confirmed = ModLauncherUpdate.ConfirmDisable()
                                     Catch ex As Exception
                                         Logger.Warn(ex, "确认关闭更新失败")
                                     End Try
                                     If Confirmed Then Return
                                     UpdatingUpdateMode = True
                                     Try
                                         Settings.Set("LauncherUpdateMode", ModLauncherUpdate.UpdateModes.Manual)
                                         ComboUpdateMode.SelectedIndex = ModLauncherUpdate.UpdateModes.Manual
                                     Finally
                                         UpdatingUpdateMode = False
                                     End Try
                                 End Sub)
        Return
        UpdatingUpdateMode = True
        Try
            Settings.Set("LauncherUpdateMode", ModLauncherUpdate.UpdateModes.Manual)
            ComboUpdateMode.SelectedIndex = ModLauncherUpdate.UpdateModes.Manual
        Finally
            UpdatingUpdateMode = False
        End Try
    End Sub

    Private Function Lang(Key As String) As String
        Try
            Dim Res As Object = Nothing
            If Application.Current.TryGetResource(Key, Nothing, Res) AndAlso Res IsNot Nothing Then Return Res.ToString()
            Return Key
        Catch
            Return Key
        End Try
    End Function

    Private Sub BtnNoticeShow_Click(sender As Object, e As EventArgs) Handles BtnNoticeShow.Click
        Try
            ModNotice.ShowNoticeDialog(Force:=True)
        Catch ex As Exception
            Logger.Warn(ex, "显示公告失败")
        End Try
    End Sub

    ''' <summary>点击缓存路径条：打开文件夹选择器。</summary>
    Private Sub TextSystemCache_Click(sender As Object, e As EventArgs) Handles TextSystemCache.Click
        PickCacheFolder()
    End Sub

    ''' <summary>点击自定义数据目录路径条：打开文件夹选择器。</summary>
    Private Sub TextDataFolderCustom_Click(sender As Object, e As EventArgs) Handles TextDataFolderCustom.Click
        PickCustomDataFolder()
    End Sub

    ''' <summary>点击缓存文件夹输入框：打开文件夹选择器。</summary>
    ''' <summary>选择缓存文件夹并把结果写入输入框。</summary>
    Friend Sub PickCacheFolder()
        Try
            Dim StartFolder As String = If(String.IsNullOrWhiteSpace(TextSystemCache.Text), PathTemp, TextSystemCache.Text.Trim())
            Dim Selected As String = Dialogs.SelectFolder("选择缓存文件夹", False, StartFolder).FirstOrDefault
            If String.IsNullOrWhiteSpace(Selected) Then Return
            TextSystemCache.Text = Selected
        Catch ex As Exception
            Logger.Warn(ex, "选择缓存文件夹失败")
        End Try
    End Sub

    ''' <summary>重置缓存文件夹为默认位置。</summary>
    Private Sub BtnSystemCacheReset_Click(sender As Object, e As EventArgs) Handles BtnSystemCacheReset.Click
        ResetCacheFolder()
    End Sub

    Friend Sub ResetCacheFolder()
        Try
            TextSystemCache.Text = ""
            Hint("缓存文件夹已恢复为默认位置。", HintType.Blue)
        Catch ex As Exception
            Logger.Warn(ex, "重置缓存文件夹失败")
        End Try
    End Sub

    ''' <summary>点击自定义数据目录输入框：打开文件夹选择器。</summary>
    ''' <summary>手动检查启动器更新。</summary>
    Private Sub BtnUpdateCheck_Click(sender As Object, e As EventArgs) Handles BtnUpdateCheck.Click
        CheckForUpdate()
    End Sub

    Friend Sub CheckForUpdate()
        Try
            Hint("正在检查启动器更新……", HintType.Blue)
            RunInThread(
                Sub()
                    Dim Info = ModLauncherUpdate.Check()
                    RunInUi(
                        Sub()
                            If Info Is Nothing Then
                                Hint("当前已是最新版本。", HintType.Green)
                            Else
                                ModLauncherUpdate.ShowUpdateDialog(Info)
                            End If
                        End Sub)
                End Sub)
        Catch ex As Exception
            Logger.Warn(ex, "手动检查更新失败")
            Hint($"检查更新失败：{ex.Message}", HintType.Red)
        End Try
    End Sub



End Class
