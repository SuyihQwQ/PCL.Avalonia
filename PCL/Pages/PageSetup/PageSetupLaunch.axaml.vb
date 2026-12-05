Imports System.Collections.ObjectModel
Imports SkiaSharp

Public Class PageSetupLaunch
    Inherits MyPageRight

    Private IsLoadedOnce As Boolean = False
    Private RamTimer As DispatcherTimer

    Public Sub New()
        InitControls()
        '输入验证
        TextArgumentInfo.ValidateRules.Add(New ValidateExcept With {
            .Excepts = New Collection(Of String) From {"""", "“", "”"}})
        TextArgumentWindowWidth.ValidateRules.Add(New ValidateInteger With {.Min = 1, .Max = 99999})
        TextArgumentWindowHeight.ValidateRules.Add(New ValidateInteger With {.Min = 1, .Max = 99999})
        AddHandler ModJava.JavaListChanged, AddressOf JavaListChanged
    End Sub

    Private Sub PageSetupLaunch_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        '重复加载部分
        PanBack.ScrollToHome()
        ModJava.JavaInit()
        RefreshRam(False)
        BtnSwitch.IsVisible = McInstanceSelected IsNot Nothing
        AniControlEnabled += 1
        Refresh()
        AniControlEnabled -= 1

        '非重复加载部分
        If Not IsLoadedOnce Then
            IsLoadedOnce = True
            SliderLoad()
            '内存自动刷新
            RamTimer = New DispatcherTimer With {.Interval = TimeSpan.FromSeconds(1)}
            AddHandler RamTimer.Tick, Sub() RefreshRam(False)
        End If
        RamTimer.Start()
    End Sub

    Private Sub PageSetupLaunch_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If RamTimer IsNot Nothing Then RamTimer.Stop()
    End Sub

    Public Sub Refresh()
        Try
            SettingService.RefreshSettings(Me)
            UpdateSkinTypeUI()
            UpdateRamType()
            WindowTypeUIRefresh()
            RefreshAdvanceRunWait()
            RefreshJvmResetButton()
            UpdateJavaList()
            CheckArgumentRam.IsEnabled = ModPlatform.SupportsRamOptimize
            RefreshJavaLaunchWrapperSetting()
            CheckAdvanceGraphicCard.IsEnabled = ModPlatform.SupportsGpuPreference
            RefreshRam(False)
        Catch ex As NullReferenceException
            Logger.Error(ex, "启动设置项存在异常，已被自动重置", LogBehavior.Alert)
            Reset()
        Catch ex As Exception
            Logger.Error(ex, "重载启动设置时出错")
        End Try
    End Sub

    Private Sub RefreshJavaLaunchWrapperSetting()
        CheckAdvanceDisableJLW.IsEnabled = ModPlatform.SupportsJavaLaunchWrapper
        If ModPlatform.SupportsJavaLaunchWrapper Then Return

        AniControlEnabled += 1
        Try
            CheckAdvanceDisableJLW.SetChecked(True, False)
        Finally
            AniControlEnabled -= 1
        End Try
    End Sub

    Public Sub Reset()
        Try
            SettingService.ResetSettings(Me)
            Settings.Set("LaunchArgumentIndieV2", Settings.GetDefault("LaunchArgumentIndieV2"))
            ModJava.JavaListReset()
            If FrmMain IsNot Nothing Then ModJava.JavaListRefresh()
            Hint("已初始化启动设置！", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "初始化启动设置失败", LogBehavior.Alert)
        End Try
        Refresh()
    End Sub

#Region "离线皮肤"

    Private Sub BtnSkinChange_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSkinChange.Click
        Dim SkinInfo As McSkinInfo = McSkinSelect()
        If Not SkinInfo.IsVaild Then Return
        ChangeSkin(SkinInfo)
    End Sub

    Private Sub RadioSkinType4_Check(sender As Object, e As RouteEventArgs) Handles RadioSkinType4.PreviewCheck
        If Not (AniControlEnabled = 0 AndAlso e.RaiseByMouse) Then Return
        '已有图片则不再选择
        If FileUtils.Exists(Paths.AppDataThenName & "CustomSkin.png") Then Return
        '没有图片则要求选择
        Dim SkinInfo As McSkinInfo = McSkinSelect()
        If Not SkinInfo.IsVaild Then
            e.Handled = True
            Return
        End If
        '正式改变
        If Not ChangeSkin(SkinInfo) Then e.Handled = True
    End Sub

    '返回是否成功改变
    Private Function ChangeSkin(SkinInfo As McSkinInfo) As Boolean
        Try
            '复制文件
            FileUtils.Copy(SkinInfo.LocalFile, Paths.AppDataThenName & "CustomSkin.png")
            '将单层皮肤扩展到双层
            Dim Bitmap As New MyBitmap(Paths.AppDataThenName & "CustomSkin.png")
            If Bitmap.Pic.Width = 64 AndAlso Bitmap.Pic.Height = 32 Then
                Using NewPic As New SKBitmap(64, 64)
                    Using Canvas As New SKCanvas(NewPic)
                        Canvas.DrawBitmap(Bitmap.Pic, 0, 0)
                    End Using
                    FileUtils.Delete(Paths.AppDataThenName & "CustomSkin.png")
                    Dim NewBitmap As New MyBitmap(NewPic)
                    NewBitmap.Save(Paths.AppDataThenName & "CustomSkin.png")
                End Using
            End If
            '更新设置
            Settings.Set("LaunchSkinSlim", SkinInfo.IsSlim)
            Return True
        Catch ex As Exception
            Logger.Error(ex, "改变离线皮肤失败", LogBehavior.Alert)
            Return False
        Finally
            '设置当前显示
            PageLaunchLeft.SkinLegacy.Start(IsForceRestart:=True)
        End Try
    End Function

    Private Sub BtnSkinDelete_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSkinDelete.Click
        Try
            FileUtils.Delete(Paths.AppDataThenName & "CustomSkin.png")
            RadioSkinType0.SetChecked(True, True)
            Hint("离线皮肤已清空！", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "清空离线皮肤失败", LogBehavior.Alert)
        End Try
    End Sub

    Private Sub BtnSkinSave_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSkinSave.Click
        MySkin.Save(PageLaunchLeft.SkinLegacy)
    End Sub

    Private Sub BtnSkinCache_Click(sender As Object, e As PointerReleasedEventArgs) Handles BtnSkinCache.Click
        MySkin.RefreshCache(Nothing)
    End Sub

    Public Shared Sub UpdateSkinType()
        PageLaunchLeft.SkinLegacy.Start()
        FrmMain?.FrmSetupLeft?.FrmSetupLaunch?.UpdateSkinTypeUI()
    End Sub

    ''' <summary>
    ''' 根据当前皮肤类型切换卡片内的附加设置项。
    ''' </summary>
    Private Sub UpdateSkinTypeUI()
        Select Case Settings.Get(Of Integer)("LaunchSkinType")
            Case 0, 1, 2 '默认
                PanSkinID.IsVisible = False
                PanSkinChange.IsVisible = False
            Case 3 '正版
                PanSkinID.IsVisible = True
                PanSkinChange.IsVisible = False
            Case 4 '自定义
                PanSkinID.IsVisible = False
                PanSkinChange.IsVisible = True
        End Select
        CardSkin.TriggerForceResize()
    End Sub

#End Region

#Region "内存分配"

    Private Sub SliderLoad()
        SliderRamCustom.GetHintText = Function(v) FormatRam(GetRamByIndex(CInt(v))) & " GB"
    End Sub

    ''' <summary>
    ''' 按自定义滑条的位置换算分配的内存（GB）。
    ''' </summary>
    Public Shared Function GetRamByIndex(Value As Integer) As Double
        If Value <= 12 Then Return Value * 0.1 + 0.3
        If Value <= 25 Then Return (Value - 12) * 0.5 + 1.5
        If Value <= 33 Then Return (Value - 25) + 8
        Return (Value - 33) * 2 + 16
    End Function

    ''' <summary>
    ''' 获取当前设置下分配给游戏的内存，单位为 GB。
    ''' </summary>
    Public Shared Function GetRam() As Double
        Dim RamGive As Double
        If Settings.Get(Of Integer)("LaunchRamType") = 0 Then
            '自动配置：根据电脑剩余内存分阶段分配
            Dim RamAvailable As Double = Math.Round(SystemInfo.AvailablePhysicalMemory / 1024.0 / 1024.0 / 1024.0, 1)
            Const RamMininum As Double = 0.5
            Const RamTarget1 As Double = 1.5
            Const RamTarget2 As Double = 2.5
            Const RamTarget3 As Double = 4.0
            Dim RamDelta As Double = RamTarget1
            RamGive += Math.Min(RamAvailable, RamDelta)
            RamAvailable -= RamDelta
            If RamAvailable >= 0.1 Then
                RamDelta = RamTarget2 - RamTarget1
                RamGive += Math.Min(RamAvailable * 0.7, RamDelta)
                RamAvailable -= RamDelta / 0.7
            End If
            If RamAvailable >= 0.1 Then
                RamDelta = RamTarget3 - RamTarget2
                RamGive += Math.Min(RamAvailable * 0.4, RamDelta)
                RamAvailable -= RamDelta / 0.4
            End If
            If RamAvailable >= 0.1 Then
                RamGive += Math.Min(RamAvailable * 0.15, RamTarget3)
            End If
            RamGive = Math.Round(Math.Max(RamGive, RamMininum), 1)
        Else
            RamGive = GetRamByIndex(Settings.Get(Of Integer)("LaunchRamCustom"))
        End If
        Return RamGive
    End Function

    ''' <summary>
    ''' 获取指定版本下分配的全局内存，单位为 GB。
    ''' </summary>
    Public Shared Function GetRam(Instance As McInstance, UseVersionJavaSetup As Boolean) As Double
        Dim RamGive As Double
        If Settings.Get(Of Integer)("LaunchRamType") = 0 Then
            '自动配置：根据电脑剩余内存与版本需求分阶段分配
            Dim RamAvailable As Double = Math.Round(SystemInfo.AvailablePhysicalMemory / 1024.0 / 1024.0 / 1024.0 * 10) / 10
            Dim RamMininum As Double
            Dim RamTarget1 As Double
            Dim RamTarget2 As Double
            Dim RamTarget3 As Double
            If Instance IsNot Nothing AndAlso Not Instance.IsLoaded Then Instance.Load()
            If Instance IsNot Nothing AndAlso Instance.Modable Then
                Dim ModDir = DirectoryUtils.GetInfo(Instance.PathIndie & "mods\")
                Dim ModCount As Integer = If(ModDir.Exists, ModDir.GetFiles.Count(Function(f) {".jar", ".zip", ".litemod"}.Contains(f.Extension.Lower)), 0)
                RamMininum = 0.5 + ModCount / 150
                RamTarget1 = 1.5 + ModCount / 90
                RamTarget2 = 2.7 + ModCount / 50
                RamTarget3 = 4.5 + ModCount / 25
            ElseIf Instance IsNot Nothing AndAlso Instance.Version.HasOptiFine Then
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 3
                RamTarget3 = 5
            Else
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 2.5
                RamTarget3 = 4
            End If
            Dim RamDelta As Double
            RamDelta = RamTarget1
            RamGive += Math.Min(RamAvailable, RamDelta)
            RamAvailable -= RamDelta
            If RamAvailable >= 0.1 Then
                RamDelta = RamTarget2 - RamTarget1
                RamGive += Math.Min(RamAvailable * 0.7, RamDelta)
                RamAvailable -= RamDelta / 0.7
            End If
            If RamAvailable >= 0.1 Then
                RamDelta = RamTarget3 - RamTarget2
                RamGive += Math.Min(RamAvailable * 0.4, RamDelta)
                RamAvailable -= RamDelta / 0.4
            End If
            If RamAvailable >= 0.1 Then
                RamGive += Math.Min(RamAvailable * 0.15, RamTarget3)
            End If
            RamGive = Math.Round(Math.Max(RamGive, RamMininum), 1)
        Else
            RamGive = GetRamByIndex(Settings.Get(Of Integer)("LaunchRamCustom"))
        End If
        Return RamGive
    End Function

    Private Shared Function FormatRam(Value As Double) As String
        If Value = Math.Floor(Value) Then Return Value.ToString("0.0")
        Return Value.ToString("0.0#")
    End Function

    ''' <summary>
    ''' 刷新 UI 上的内存占用显示。
    ''' </summary>
    Public Sub RefreshRam(ShowAnim As Boolean)
        If LabRamGame Is Nothing OrElse LabRamUsed Is Nothing Then Return
        If FrmMain IsNot Nothing AndAlso
           (FrmMain.FrmSetupLeft Is Nothing OrElse FrmMain.FrmSetupLeft.PageID <> PageSetupLeft.SetupPageType.Launch OrElse
            FrmMain.PanMainRight.Child IsNot Me) Then Return
        Try
            '获取内存情况
            Dim RamGame As Double = Math.Round(GetRam(), 5)
            Dim RamTotal As Double = Math.Round(SystemInfo.TotalPhysicalMemory / 1024.0 / 1024.0 / 1024.0, 1)
            Dim RamAvailable As Double = Math.Round(SystemInfo.AvailablePhysicalMemory / 1024.0 / 1024.0 / 1024.0, 1)
            Dim RamGameActual As Double = Math.Round(Math.Min(RamGame, RamAvailable), 5)
            Dim RamUsed As Double = Math.Round(RamTotal - RamAvailable, 5)
            Dim RamEmpty As Double = Math.Round(Math.Max(0, Math.Min(1000, RamTotal - RamUsed - RamGame)), 1)
            '设置最大可用内存
            If RamTotal <= 1.5 Then
                SliderRamCustom.MaxValue = Math.Max(CInt(Math.Floor((RamTotal - 0.3) / 0.1)), 1)
            ElseIf RamTotal <= 8 Then
                SliderRamCustom.MaxValue = CInt(Math.Floor((RamTotal - 1.5) / 0.5)) + 12
            ElseIf RamTotal <= 16 Then
                SliderRamCustom.MaxValue = CInt(Math.Floor(RamTotal - 8)) + 25
            Else
                SliderRamCustom.MaxValue = CInt(Math.Floor((RamTotal - 16) / 2)) + 33
            End If
            '设置文本
            LabRamGame.Text = FormatRam(RamGame) & " GB" &
                              If(RamGame <> RamGameActual, "（可用 " & FormatRam(RamGameActual) & " GB）", "")
            LabRamUsed.Text = FormatRam(RamUsed) & " GB"
            LabRamTotal.Text = " / " & FormatRam(RamTotal) & " GB"
            '设置色条宽度
            Dim TargetWidths As Double() = {Math.Max(RamUsed, 0.001), Math.Max(RamGameActual, 0.001), Math.Max(RamEmpty, 0.001)}
            If ShowAnim Then
                Dim AnimList As New List(Of AniData)
                For i = 0 To 2
                    AnimList.Add(AaGridLengthWidth(PanRamDisplay.ColumnDefinitions(i),
                        TargetWidths(i) - PanRamDisplay.ColumnDefinitions(i).Width.Value,
                        800,, New AniEaseOutFluent(AniEasePower.Strong)))
                Next
                AniStart(AnimList, "Ram Display")
            Else
                For i = 0 To 2
                    PanRamDisplay.ColumnDefinitions(i).Width = New GridLength(TargetWidths(i), GridUnitType.Star)
                Next
            End If
        Catch ex As Exception
            Logger.Error(ex, "刷新内存显示失败")
        End Try
    End Sub


    Private RamTextLeft As Integer = 2
    Private RamTextRight As Integer = 1

    ''' <summary>
    ''' 刷新内存占用条上的文本位置，与原版一致：左端按可用宽度淡入淡出，右端跟随已用宽度滑动。
    ''' </summary>
    Private Sub RefreshRamText() Handles RectRamGame.SizeChanged, RectRamEmpty.SizeChanged, LabRamGame.SizeChanged
        Try
            If LabRamUsed Is Nothing OrElse RectRamUsed Is Nothing Then Return
            Dim RectUsedWidth As Double = RectRamUsed.Bounds.Width
            Dim TotalWidth As Double = PanRamDisplay.Bounds.Width
            Dim LabGameWidth As Double = LabRamGame.Bounds.Width
            Dim LabUsedWidth As Double = LabRamUsed.Bounds.Width
            Dim LabTotalWidth As Double = LabRamTotal.Bounds.Width
            Dim LabGameTitleWidth As Double = LabRamGameTitle.Bounds.Width
            Dim LabUsedTitleWidth As Double = LabRamUsedTitle.Bounds.Width
            '左侧
            Dim Left As Integer
            If RectUsedWidth - 30 < LabUsedWidth OrElse RectUsedWidth - 30 < LabUsedTitleWidth Then
                Left = 0
            ElseIf RectUsedWidth - 25 < LabUsedWidth + LabTotalWidth Then
                Left = 1
            Else
                Left = 2
            End If
            If RamTextLeft <> Left Then
                RamTextLeft = Left
                Select Case Left
                    Case 0
                        AniStart({
                            AaOpacity(LabRamUsed, -LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, -LabRamUsedTitle.Opacity, 100)
                        }, "SetupLaunch Ram TextLeft")
                    Case 1
                        AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "SetupLaunch Ram TextLeft")
                    Case 2
                        AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, 1 - LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "SetupLaunch Ram TextLeft")
                End Select
            End If
            '右侧
            Dim Right As Integer
            If TotalWidth < LabGameWidth + 2 + RectUsedWidth OrElse TotalWidth < LabGameTitleWidth + 2 + RectUsedWidth Then
                Right = 0
            Else
                Right = 1
            End If
            If Right = 0 Then
                If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("SetupLaunch Ram TextRight")) Then
                    AniStart({
                        AaX(LabRamGame, TotalWidth - LabGameWidth - LabRamGame.Margin.Left, 100, , New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, TotalWidth - LabGameTitleWidth - LabRamGameTitle.Margin.Left, 100, , New AniEaseOutFluent(AniEasePower.Weak))
                    }, "SetupLaunch Ram TextRight")
                Else
                    AniStop("SetupLaunch Ram TextRight")
                    LabRamGame.Margin = New Thickness(TotalWidth - LabGameWidth, 3, 0, 0)
                    LabRamGameTitle.Margin = New Thickness(TotalWidth - LabGameTitleWidth, 0, 0, 5)
                End If
            Else
                If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("SetupLaunch Ram TextRight")) Then
                    AniStart({
                        AaX(LabRamGame, 2 + RectUsedWidth - LabRamGame.Margin.Left, 100, , New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, 2 + RectUsedWidth - LabRamGameTitle.Margin.Left, 100, , New AniEaseOutFluent(AniEasePower.Weak))
                    }, "SetupLaunch Ram TextRight")
                Else
                    AniStop("SetupLaunch Ram TextRight")
                    LabRamGame.Margin = New Thickness(2 + RectUsedWidth, 3, 0, 0)
                    LabRamGameTitle.Margin = New Thickness(2 + RectUsedWidth, 0, 0, 5)
                End If
            End If
            RamTextRight = Right
        Catch ex As Exception
            Logger.Warn(ex, "刷新内存文本位置失败")
        End Try
    End Sub

    Private Sub UpdateRamType()
        If SliderRamCustom Is Nothing Then Return
        SliderRamCustom.IsEnabled = Settings.Get(Of Integer)("LaunchRamType") = 1
    End Sub

    Private Sub SliderRamCustom_Change(sender As Object, user As Boolean) Handles SliderRamCustom.Change
        RefreshRam(True)
    End Sub

    Private Sub RadioRamType_Changed(sender As Object, e As RouteEventArgs) Handles RadioRamType0.Changed, RadioRamType1.Changed
        UpdateRamType()
        RefreshRam(True)
    End Sub

    '开启自动内存优化的警告
    Private Sub CheckArgumentRam_Change(sender As Object, user As Boolean) Handles CheckArgumentRam.Change
        If AniControlEnabled <> 0 Then Return
        If Not CheckArgumentRam.Checked Then Return
        Dim AdminHint As String = If(WindowsUtils.HasAdminRole(), "",
            $"{vbCrLf}{vbCrLf}每次启动游戏，PCL 都需要申请管理员权限以进行内存优化。{vbCrLf}若想自动授予权限，可以右键 PCL，打开 属性 → 兼容性 → 以管理员身份运行此程序。")
        If MyMsgBox("内存优化会显著延长启动耗时，建议仅在内存不足时开启。" & vbCrLf &
                    "如果你在使用机械硬盘，这还可能导致一小段时间的严重卡顿。" & AdminHint,
                    "提醒", "确定", "取消") = 2 Then
            CheckArgumentRam.Checked = False
            SettingService.SaveSetting(CheckArgumentRam)
        End If
    End Sub

#End Region

#Region "其他选项"

    Private Sub WindowTypeUIRefresh()
        If TextArgumentWindowWidth Is Nothing Then Return
        Dim IsCustom As Boolean = ComboArgumentWindowType.SelectedIndex = 3
        TextArgumentWindowWidth.IsVisible = IsCustom
        LabArgumentWindowMiddle.IsVisible = IsCustom
        TextArgumentWindowHeight.IsVisible = IsCustom
    End Sub

    Private Sub ComboArgumentWindowType_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentWindowType.SelectionChanged
        WindowTypeUIRefresh()
    End Sub

    '可见性选择直接关闭的警告
    Private Sub ComboArgumentVisibie_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentVisibie.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        If ComboArgumentVisibie.SelectedIndex <> 0 Then Return
        If MyMsgBox("若在游戏启动后立即关闭启动器，崩溃检测、更改游戏标题等功能将失效。" & vbCrLf &
                    "如果想保留这些功能，可以选择让启动器在游戏启动后隐藏，游戏退出后自动关闭。", "提醒", "继续", "取消") = 2 Then
            If e.RemovedItems IsNot Nothing AndAlso e.RemovedItems.Count > 0 Then
                ComboArgumentVisibie.SelectedItem = e.RemovedItems(0)
            End If
        End If
    End Sub

    '版本隔离提示
    Private Sub ComboArgumentIndieV2_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentIndieV2.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        MyMsgBox("本设置仅会对之后新安装的版本生效。" & vbCrLf &
                 "如果要修改已安装的版本的隔离方式，请在它的版本独立设置中调整。")
    End Sub

#End Region

#Region "高级设置"

    Private Sub RefreshAdvanceRunWait()
        If CheckAdvanceRunWait Is Nothing Then Return
        CheckAdvanceRunWait.IsVisible = Not String.IsNullOrEmpty(TextAdvanceRun.Text)
    End Sub

    Private Sub TextAdvanceRun_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TextAdvanceRun.TextChanged
        RefreshAdvanceRunWait()
    End Sub

    'JVM 参数重设
    Private Sub RefreshJvmResetButton()
        If BtnAdvanceJvmReset Is Nothing Then Return
        BtnAdvanceJvmReset.IsVisible = TextAdvanceJvm.Text <> Settings.GetDefault("LaunchAdvanceJvm")
    End Sub

    Private Sub TextAdvanceJvm_ValidatedTextChanged(sender As Object, e As TextChangedEventArgs) Handles TextAdvanceJvm.ValidatedTextChanged
        RefreshJvmResetButton()
    End Sub

    Private Sub BtnAdvanceJvmReset_Click(sender As Object, e As EventArgs) Handles BtnAdvanceJvmReset.Click
        Settings.Reset("LaunchAdvanceJvm")
        Refresh()
    End Sub

    '去除参数中的回车
    Private Sub ReplaceEnter(sender As MyTextBox, e As TextChangedEventArgs) Handles TextAdvanceJvm.TextChanged, TextAdvanceGame.TextChanged
        If sender.Text Is Nothing Then Return
        Dim NewText As String = sender.Text.ReplaceLineEndings(" ", True)
        If NewText = sender.Text Then Return
        Dim CaretIndex As Integer = sender.CaretIndex
        sender.Text = NewText
        sender.CaretIndex = Math.Max(0, CaretIndex - 1)
    End Sub

#End Region

#Region "Java 列表"

    Private Sub JavaListChanged(sender As Object, e As EventArgs)
        RunInUi(Sub() UpdateJavaList())
    End Sub

    ''' <summary>
    ''' 刷新 Java 下拉框的显示。
    ''' </summary>
    Public Sub UpdateJavaList()
        If ComboAdvanceJava Is Nothing OrElse LabAdvanceJava Is Nothing Then Return
        ComboAdvanceJava.Items.Clear()
        '还需要等待搜索结束
        If ModJava.IsRefreshing Then
            BtnAdvanceJavaSearch.IsEnabled = False
            ComboAdvanceJava.IsEnabled = False
            LabAdvanceJava.Text = "搜索中 …"
            Return
        End If
        '========================================== 显示结果 ==========================================
        BtnAdvanceJavaSearch.IsEnabled = True
        ComboAdvanceJava.IsEnabled = True
        '更新下拉框文本
        Dim Entries = ModJava.JavaList
        LabAdvanceJava.Text = If(Entries.Count > 0, $"共有 {Entries.Count} 个 Java …", "未找到 Java，点击以导入已有的 Java")
        '更新列表
        Try
            For Index = 0 To Entries.Count - 1
                Dim Entry = Entries(Index)
                Dim Item As New MyListItem With {
                    .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Type = MyListItem.CheckType.Clickable,
                    .Tag = Entry, .Title = Entry.ToString()}
                AddHandler Item.PointerReleased, Sub(s, e) e.Handled = True
                AddHandler Item.Click, Sub() Hint("点击选项右侧的箭头可以进行排序，以控制 PCL 优先选择哪个 Java！")
                ComboAdvanceJava.Items.Add(Item)
                Dim Buttons As New List(Of MyIconButton)
                '提高优先级
                Dim UpButton As New MyIconButton With {.Logo = Logo.IconButtonArrowUp, .LogoScale = 0.95, .Height = 24, .Width = 24}
                UpButton.IsEnabled = Index > 0
                UpButton.ToolTip = "提高优先级"
                ToolTip.SetShowOnDisabled(UpButton, True)
                AddHandler UpButton.Click, Sub() MoveJavaInList(Entry, -1)
                Buttons.Add(UpButton)
                '降低优先级
                Dim DownButton As New MyIconButton With {.Logo = Logo.IconButtonArrowDown, .LogoScale = 0.95, .Height = 24, .Width = 24}
                DownButton.IsEnabled = Index < Entries.Count - 1
                DownButton.ToolTip = "降低优先级"
                ToolTip.SetShowOnDisabled(DownButton, True)
                AddHandler DownButton.Click, Sub() MoveJavaInList(Entry, 1)
                Buttons.Add(DownButton)
                '从列表中移除按钮
                Dim IsOfficial As Boolean = PathUtils.IsParentOf($"{Paths.AppData}.minecraft\runtime\", Entry.Folder)
                Dim DeleteButton As New MyIconButton With {.Logo = Logo.IconButtonStop, .Height = 24, .Width = 24}
                DeleteButton.IsEnabled = Not IsOfficial
                DeleteButton.ToolTip = If(DeleteButton.IsEnabled, "从列表中移除", "无法移除官方 Java")
                AddHandler DeleteButton.Click, Sub() ModJava.JavaRemove(Entry)
                ToolTip.SetShowOnDisabled(DeleteButton, True)
                Buttons.Add(DeleteButton)
                '打开文件夹按钮
                Dim OpenButton As New MyIconButton With {.Logo = Logo.IconButtonOpen, .LogoScale = 1.1, .Height = 24, .Width = 24}
                OpenButton.ToolTip = "打开文件夹"
                AddHandler OpenButton.Click, Sub() OpenExplorer(Entry.JavaExePath)
                Buttons.Add(OpenButton)
                Item.Buttons = Buttons
            Next
            Dim ImportItem As New MyListItem With {
                .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Title = "导入电脑中已有的 Java…", .Type = MyListItem.CheckType.Clickable}
            AddHandler ImportItem.PointerReleased,
            Sub(s, e)
                e.Handled = True
                ModJava.JavaManuallyImport()
            End Sub
            ComboAdvanceJava.Items.Add(ImportItem)
        Catch ex As Exception
            Logger.Error(ex, "更新 Java 列表下拉框失败")
        End Try
    End Sub

    Private Sub MoveJavaInList(JavaEntry As Java, Offset As Integer)
        Configs.JavaList.Edit(
        Sub(ByRef List As ConcurrentList(Of Java))
            JavaUtils.MoveInList(List, JavaEntry, Offset)
        End Sub)
        ModJava.UpdateJavaLists()
    End Sub

    Private Sub BtnAdvanceJavaSearch_Click(sender As Object, e As EventArgs) Handles BtnAdvanceJavaSearch.Click
        ModJava.JavaListRefresh()
    End Sub

#End Region

    '切换到版本独立设置
    Private Sub BtnSwitch_Click(sender As Object, e As EventArgs) Handles BtnSwitch.Click
        McInstanceSelected.Load()
        PageInstanceLeft.Instance = McInstanceSelected
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, FormMain.PageSubType.InstanceSetup)
    End Sub

End Class
