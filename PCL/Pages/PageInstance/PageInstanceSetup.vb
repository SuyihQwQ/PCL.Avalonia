Imports System.Collections.ObjectModel

''' <summary>
''' 版本独立设置页面。
''' </summary>
Public Class PageInstanceSetup
    Inherits MyPageRight

    Public Sub New()
        InitControls()
        ModMain.FrmInstanceSetup = Me
        '校验规则（XAML 中无法使用 System:String 提供字符串项）
        TextArgumentInfo.ValidateRules.Add(New ValidateExcept With {
            .Excepts = New Collection(Of String) From {"""", "“", "”"}})
        TextServerEnter.ValidateRules.Add(New ValidateExcept With {
            .Excepts = New Collection(Of String) From {"""", "“", "”", "http://", "https://"}})
    End Sub

    Private LoadedFirst As Boolean = False
    Private RamTimer As DispatcherTimer
    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重复加载部分
        PanBack.ScrollToHome()
        RefreshRam(False)

        '由于各个版本不同，每次都需要重新加载
        AniControlEnabled += 1
        Reload()
        AniControlEnabled -= 1

        '非重复加载部分
        If LoadedFirst Then Return
        LoadedFirst = True

        'Java 加载器同步
        AddHandler PageInstanceLeft.CurrentJavaWorker.Started, AddressOf UpdateJavaRelatedUi
        AddHandler PageInstanceLeft.CurrentJavaWorker.Stopped, AddressOf UpdateJavaRelatedUi

        '版本范围校验
        TextArgumentJavaRange.ValidateRules.Add(New ValidateFunc(
        Function(Str As String)
            Try
                If String.IsNullOrWhiteSpace(Str) Then Return "不能为空"
                Dim Range = ValueRange(Of Version).FromString(Str, Function(s) StringUtils.ParseVersionWithDefaults(s))
                If Range.IsEmpty Then Return "范围下限的版本号比上限更高，导致该范围无法匹配到任何版本"
                If Range.HasLower AndAlso Range.Lower.Major <= 1 AndAlso (Range.Lower.Minor > 0 OrElse Range.Lower.Build > 0 OrElse Range.Lower.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 1 AndAlso (Range.Upper.Minor > 0 OrElse Range.Upper.Build > 0 OrElse Range.Upper.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 4 Then Return "该范围所要求的 Java 版本过低"
                If Range.HasUpper AndAlso Range.IsUpperInclusive AndAlso Range.Upper.Minor <= 0 AndAlso Range.Upper.Build <= 0 Then Return $"右侧闭区间的意图并不明确。如果不想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major}){vbRQ}。如果想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major + 1}){vbRQ}。"
                If Range.Intersect(ValueRange(Of Version).OpenClosed(New Version(5, 0), New Version(99, 0))).IsEmpty() Then Return "该范围无法匹配到任何常见的 Java"
                Return ""
            Catch ex As Exception
                Return ex.Message
            End Try
        End Function))

        '内存自动刷新
        RamTimer = New DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 1)}
        AddHandler RamTimer.Tick, Sub() RefreshRam()
        RamTimer.Start()

    End Sub
    ''' <summary>记录用户点过登录方式下拉框，只有这种改动才被认为是用户选择。</summary>
    ''' <summary>离开页面时兜底保存登录方式，确保“设置完退出就生效”。</summary>
    Private Sub PageInstanceSetup_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        SaveLoginTypeOnLeave()
        '离开页面时停掉补写计时器，避免测试/切换页面后仍在后台触发
        Try
            PendingServerLoginTimer?.Stop()
            LoginTypeReloadTimer?.Stop()
        Catch
        End Try
        PendingServerLoginType = -1
    End Sub

    Private Sub SaveLoginTypeOnLeave()
        Try
            '没有用户操作就不回写：页面刚打开时可能还没读到真实值，贸然保存会把配置覆盖成默认值
            If Not LoginTypeUserChanged Then Return
            If ComboServerLogin.SelectedIndex = LoadedLoginType Then Return
            Dim TargetInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
            If TargetInstance Is Nothing Then Return
            If ComboServerLogin.SelectedIndex < 0 Then Return
            Dim NewType As Integer = ComboServerLogin.SelectedIndex
            '与选择时的校验保持一致
            If NewType = 3 AndAlso Not TextServerNide.IsValidated Then Return
            If NewType = 4 AndAlso Not TextServerAuthServer.IsValidated Then Return
            If NewType = 5 AndAlso Not TextServerYggdrasilConnect.IsValidated Then Return
            If Settings.Get(Of Integer)("VersionServerLogin", Instance:=TargetInstance) = NewType Then Return
            Logger.Info($"离开页面时保存登录方式：{NewType}（版本 {TargetInstance.Name}）")
            PersistLoginType(NewType, TargetInstance)
            LoadedLoginType = NewType
        Catch ex As Exception
            Logger.Warn(ex, "离开页面时保存登录方式失败")
        End Try
    End Sub

    Public Sub Reload()
        Try

            '启动参数
            Dim _unused = PageInstanceLeft.Instance.PathIndie '触发自动判定
            ComboArgumentIndieV2.SelectedIndex = If(Settings.Get(Of Boolean)("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance), 0, 1)
            UpdateJavaList()

            '服务器（与原版一致：先设索引，再把当前索引记为“上次的值”）
            Dim CurrentInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
            If CurrentInstance IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(CurrentInstance.PathVersion) Then
                '刷新前先把用户还没落盘的改动写掉，否则连续两次修改时后一次会被 Reload 顶回上一次的值
                If LoginTypeUserChanged AndAlso ComboServerLogin.SelectedIndex >= 0 AndAlso
                   ComboServerLogin.SelectedIndex <> LoadedLoginType Then
                    SaveLoginTypeOnLeave()
                End If
                LoginTypeUserChanged = False
                Dim LoginStored As Integer = Settings.Get(Of Integer)("VersionServerLogin", Instance:=CurrentInstance)
                LoadedLoginType = LoginStored
                SuppressLoginTypeTracking = True
                ProgrammaticLoginTypeIndex = LoginStored
                ComboServerLogin.SelectedIndex = LoginStored
                SuppressLoginTypeTracking = False
                ComboServerLoginLast = ComboServerLogin.SelectedIndex
                UpdateServerLoginUI()
            Else
                '版本还没就绪时读不到版本独立设置，先不要用默认值顶掉界面，等就绪后重试一次
                Logger.Info("版本未就绪，稍后重试读取登录方式")
                ScheduleLoginTypeReload()
            End If

            '高级设置
            If Settings.Get(Of Integer)("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance) = 2 Then
                Logger.Info("已迁移老版本的关闭文件校验设置")
                Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
                Settings.Set("VersionAdvanceAssetsV2", True, Instance:=PageInstanceLeft.Instance)
            End If

            SettingService.RefreshSettings(Me)
            FlushPendingServerLoginType()
            ComboRamOptimize.IsEnabled = ModPlatform.SupportsRamOptimize
            RefreshJavaLaunchWrapperSetting()

            '游戏内存
            OnVersionRamTypeChanged(Settings.Get(Of Integer)("VersionRamType", Instance:=PageInstanceLeft.Instance))

        Catch ex As Exception
            Logger.Error(ex, "重载版本独立设置时出错")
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

    '初始化
    Public Sub Reset()
        Try
            '初始化时清掉待补写的登录方式，避免重置后又被旧值写回
            PendingServerLoginType = -1
            LoginTypeUserChanged = False
            Try
                PendingServerLoginTimer?.Stop()
                LoginTypeReloadTimer?.Stop()
            Catch
            End Try

            SettingService.ResetSettings(Me)

            Settings.Reset("VersionServerLogin", Instance:=PageInstanceLeft.Instance)
            Settings.Reset("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance)
            Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
            Configs.JavaForced.Reset(PageInstanceLeft.Instance.Config)
            JavaListRefreshWorker.Start()

            Logger.Info("已初始化版本独立设置")
            Hint("已初始化版本独立设置！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化版本独立设置失败", LogBehavior.Alert)
        End Try

        Reload()
    End Sub

#Region "游戏内存"

    Public Shared Sub OnVersionRamTypeChanged(Type As Integer)
        If FrmInstanceSetup Is Nothing Then Return
        FrmInstanceSetup.RamType(Type)
    End Sub

    Public Sub RamType(Type As Integer)
        If SliderRamCustom Is Nothing Then Return
        SliderRamCustom.IsEnabled = (Type = 1)
    End Sub

    Private Sub RamTypeChanged() Handles RadioRamType0.Check, RadioRamType1.Check, RadioRamType2.Check
        SliderRamCustom.IsEnabled = RadioRamType1.Checked
    End Sub

    Private Shared Function FormatRam(Value As Double) As String
        If Value = Math.Floor(Value) Then Return Value.ToString("0.0")
        Return Value.ToString("0.0#")
    End Function

    ''' <summary>
    ''' 刷新 UI 上的 RAM 显示。
    ''' </summary>
    Public Sub RefreshRam(ShowAnim As Boolean)
        If LabRamGame Is Nothing OrElse LabRamUsed Is Nothing OrElse FrmMain.PageCurrent <> FormMain.PageType.InstanceSetup OrElse FrmInstanceLeft.PageID <> FormMain.PageSubType.InstanceSetup Then Return
        Try
            '获取内存情况
            Dim RamGame As Double = Math.Round(GetRam(PageInstanceLeft.Instance), 5)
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
                              If(RamGame <> RamGameActual, " (可用 " & FormatRam(RamGameActual) & " GB)", "")
            LabRamUsed.Text = FormatRam(RamUsed) & " GB"
            LabRamTotal.Text = " / " & FormatRam(RamTotal) & " GB"
            If ShowAnim Then
                '宽度动画
                AniStart({
                    AaGridLengthWidth(PanRamDisplay.ColumnDefinitions(0), RamUsed - PanRamDisplay.ColumnDefinitions(0).Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                    AaGridLengthWidth(PanRamDisplay.ColumnDefinitions(1), RamGameActual - PanRamDisplay.ColumnDefinitions(1).Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                    AaGridLengthWidth(PanRamDisplay.ColumnDefinitions(2), RamEmpty - PanRamDisplay.ColumnDefinitions(2).Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong))
                }, "VersionSetup Ram Grid")
            Else
                '宽度设置
                PanRamDisplay.ColumnDefinitions(0).Width = New GridLength(Math.Max(RamUsed, 0.001), GridUnitType.Star)
                PanRamDisplay.ColumnDefinitions(1).Width = New GridLength(Math.Max(RamGameActual, 0.001), GridUnitType.Star)
                PanRamDisplay.ColumnDefinitions(2).Width = New GridLength(Math.Max(RamEmpty, 0.001), GridUnitType.Star)
            End If
        Catch ex As Exception
            Logger.Error(ex, "刷新内存显示失败")
        End Try
    End Sub
    Private Sub RefreshRam() Handles SliderRamCustom.Change, RadioRamType0.Check, RadioRamType1.Check, RadioRamType2.Check
        RefreshRam(True)
    End Sub

    Private RamTextLeft As Integer = 2, RamTextRight As Integer = 1
    ''' <summary>
    ''' 刷新 UI 上的文本位置。
    ''' </summary>
    Private Sub RefreshRamText() Handles RectRamGame.SizeChanged, RectRamEmpty.SizeChanged, LabRamGame.SizeChanged
        '获取宽度信息
        Dim RectUsedWidth = RectRamUsed.Bounds.Width
        Dim TotalWidth = PanRamDisplay.Bounds.Width
        Dim LabGameWidth = LabRamGame.Bounds.Width, LabUsedWidth = LabRamUsed.Bounds.Width, LabTotalWidth = LabRamTotal.Bounds.Width
        Dim LabGameTitleWidth = LabRamGameTitle.Bounds.Width, LabUsedTitleWidth = LabRamUsedTitle.Bounds.Width
        '左侧
        Dim Left As Integer
        If RectUsedWidth - 30 < LabUsedWidth OrElse RectUsedWidth - 30 < LabUsedTitleWidth Then
            '全写不下了
            Left = 0
        ElseIf RectUsedWidth - 25 < (LabUsedWidth + LabTotalWidth) Then
            '显示不下完整数据
            Left = 1
        Else
            '正常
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
                        }, "VersionSetup Ram TextLeft")
                Case 1
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
                Case 2
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, 1 - LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
            End Select
        End If
        '右侧
        Dim Right As Integer
        If TotalWidth < LabGameWidth + 2 + RectUsedWidth OrElse TotalWidth < LabGameTitleWidth + 2 + RectUsedWidth Then
            '挤到最右边
            Right = 0
        Else
            '正常情况
            Right = 1
        End If
        If Right = 0 Then
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, TotalWidth - LabGameWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, TotalWidth - LabGameTitleWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(TotalWidth - LabGameWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(TotalWidth - LabGameTitleWidth, 0, 0, 5)
            End If
        Else
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, 2 + RectUsedWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, 2 + RectUsedWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(2 + RectUsedWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(2 + RectUsedWidth, 0, 0, 5)
            End If
        End If
        RamTextRight = Right
    End Sub

    ''' <summary>
    ''' 获取当前版本设置下分配的 RAM 值，单位为 GB。
    ''' </summary>
    Public Shared Function GetRam(Instance As McInstance) As Double
        '跟随全局设置
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 2 Then
            Return PageSetupLaunch.GetRam(Instance, True)
        End If

        Dim RamGive As Double
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 0 Then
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
            RamGive = PageSetupLaunch.GetRamByIndex(Settings.Get(Of Integer)("VersionRamCustom", Instance:=Instance))
        End If
        Return RamGive
    End Function

#End Region

#Region "服务器"

    '当第三方登录更改时，清空版本列表缓存以更新版本分类
    Public Shared Sub OnVersionServerLoginChanged(Type As Integer)
        If FrmInstanceSetup Is Nothing Then Return
        WriteIni(McFolderSelected & "PCL.ini", "InstanceCache", "")
        If PageInstanceLeft.Instance Is Nothing Then Return
        '用完整路径重建实例，避免仅凭名称在 McFolderSelected 下重新解析而指向别的文件夹
        Dim OldInstance As McInstance = PageInstanceLeft.Instance
        PageInstanceLeft.Instance = New McInstance(OldInstance.PathVersion).Load()
        LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.ForceRun, MaxDepth:=1, ExtraPath:="versions\")
    End Sub

    '自动替换标点
    Private Sub TextServerEnter_Change() Handles TextServerEnter.TextChanged
        Dim NewText = TextServerEnter.Text.Replace("：", ":").Replace("。", ".")
        If NewText = TextServerEnter.Text Then Return
        Dim CurrentPosition = TextServerEnter.SelectionStart '重设焦点
        TextServerEnter.Text = NewText
        TextServerEnter.SelectionStart = CurrentPosition
    End Sub

    '清理粘贴地址时携带的空白，避免校验失败导致设置没有被保存
    Private Sub TextServerAuth_Trim(sender As Object, e As TextChangedEventArgs) Handles TextServerAuthServer.TextChanged, TextServerAuthRegister.TextChanged, TextServerAuthName.TextChanged, TextServerYggdrasilConnect.TextChanged, TextServerYggdrasilConnectRegister.TextChanged, TextServerYggdrasilConnectName.TextChanged
        Dim Box = DirectCast(sender, MyTextBox)
        Dim Trimmed As String = Box.Text?.Trim()
        If Trimmed Is Nothing OrElse Trimmed = Box.Text Then Return
        Dim CurrentPosition = Box.SelectionStart
        Box.Text = Trimmed
        Box.SelectionStart = Math.Min(CurrentPosition, Trimmed.Length)
    End Sub

    '未填写协议头时自动补全，避免完整地址因校验失败而无法保存
    Private Sub TextServerAuthServer_LostFocus(sender As Object, e As RoutedEventArgs) Handles TextServerAuthServer.LostFocus, TextServerYggdrasilConnect.LostFocus
        Dim Box = DirectCast(sender, MyTextBox)
        Dim Url As String = Box.Text?.Trim()
        If String.IsNullOrEmpty(Url) OrElse Url.Contains("://") Then Return
        Box.Text = "https://" & Url
    End Sub

    '全局
    Private ComboServerLoginLast As Integer
    ''' <summary>动画期间被跳过的登录方式改动，等动画结束后补写。</summary>
    Private PendingServerLoginType As Integer = -1
    ''' <summary>用户是否真的改过登录方式；没改过就绝不回写，避免把误读的默认值写进配置。</summary>
    Private LoginTypeUserChanged As Boolean
    ''' <summary>刷新界面时抑制登录方式的事件处理，避免程序化改动被当成用户修改。</summary>
    Private SuppressLoginTypeTracking As Boolean
    ''' <summary>Reload 时把下拉框设成的索引；选择事件延后派发时用它识别程序化改动。</summary>
    Private ProgrammaticLoginTypeIndex As Integer = -1
    ''' <summary>本页最后一次从设置里读到的登录方式，用来判断界面上的选择是否真的被用户改过。</summary>
    Private LoadedLoginType As Integer = -1
    Private LoginTypeReloadTimer As Avalonia.Threading.DispatcherTimer
    Private LoginTypeReloadRemaining As Integer
    Private LoginTypeReloadPath As String
    Private PendingServerLoginTimer As Avalonia.Threading.DispatcherTimer
    '与原版一致：选择变化与输入框校验通过时都走这里；Yggdrasil Connect 允许先选类型再填地址
    Private Sub ComboServerLogin_Changed(sender As Object, e As EventArgs) Handles ComboServerLogin.SelectionChanged, TextServerNide.ValidatedTextChanged, TextServerAuthServer.ValidatedTextChanged, TextServerAuthRegister.ValidatedTextChanged, TextServerYggdrasilConnect.ValidatedTextChanged, TextServerYggdrasilConnectRegister.ValidatedTextChanged, TextServerYggdrasilConnectName.ValidatedTextChanged
        If SuppressLoginTypeTracking Then Return
        If ProgrammaticLoginTypeIndex >= 0 Then
            If ComboServerLogin.SelectedIndex = ProgrammaticLoginTypeIndex Then Return
            ProgrammaticLoginTypeIndex = -1
        End If
        '页面切换动画期间会临时禁用设置保存；这里的改动不能直接丢掉，先记下来，等动画结束后补写
        If AniControlEnabled <> 0 Then
            If ComboServerLogin.SelectedIndex >= 0 Then
                PendingServerLoginType = ComboServerLogin.SelectedIndex
                StartPendingServerLoginTimer()
            End If
            Return
        End If
        If ComboServerLogin.SelectedIndex < 0 Then Return
        '输入框的 ValidatedTextChanged 也会在刷新文本时触发：只有获得焦点（真实输入）才算用户修改
        If TypeOf sender IsNot MyComboBox AndAlso Not DirectCast(sender, Control).IsFocused Then Return
        UpdateServerLoginUI()
        '检查输入是否有效，有效才触发设置改变；三种第三方登录的填写逻辑保持一致
        If ComboServerLogin.SelectedIndex = 3 AndAlso Not TextServerNide.IsValidated Then
            Hint(GetLangText("LangPageVersionSetupServerLoginNeedNide"), HintType.Red)
            Return
        End If
        If ComboServerLogin.SelectedIndex = 4 AndAlso Not TextServerAuthServer.IsValidated Then
            Hint(GetLangText("LangPageVersionSetupServerLoginNeedAuth"), HintType.Red)
            Return
        End If
        If ComboServerLogin.SelectedIndex = 5 AndAlso Not TextServerYggdrasilConnect.IsValidated Then
            Hint(GetLangText("LangPageVersionSetupServerLoginNeedAuth"), HintType.Red)
            Return
        End If
        '检查结果是否发生改变：下拉框看“上次选中的值”，输入框则直接和已保存的值比较。
        '否则先选类型（当时地址还没填、被上面的校验挡住）再填地址时，会因为 Last 已等于当前索引而漏存。
        LoginTypeUserChanged = True
        Dim FromCombo As Boolean = TypeOf sender Is MyComboBox
        If FromCombo Then
            If ComboServerLoginLast = ComboServerLogin.SelectedIndex Then Return
        Else
            Dim CurrentInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
            If CurrentInstance IsNot Nothing AndAlso
               Settings.Get(Of Integer)("VersionServerLogin", Instance:=CurrentInstance) = ComboServerLogin.SelectedIndex Then Return
        End If
        ComboServerLoginLast = ComboServerLogin.SelectedIndex
        '已经同步保存，之前暂存的值就过期了，必须丢掉，否则稍后补写会把新值覆盖回旧值
        PendingServerLoginType = -1
        'PageInstanceLeft.Instance 理论上已就绪，这里再兜一层，避免写入被静默丢弃
        Dim TargetInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
        If TargetInstance Is Nothing Then
            Logger.Warn($"保存登录方式失败：没有目标版本（{ComboServerLogin.SelectedIndex}）")
            Return
        End If
        Logger.Info($"保存登录方式：{ComboServerLogin.SelectedIndex}（版本 {TargetInstance.Name}，路径 {TargetInstance.PathVersion}）")
        PersistLoginType(ComboServerLogin.SelectedIndex, TargetInstance)
        LoadedLoginType = ComboServerLogin.SelectedIndex
    End Sub

    ''' <summary>把动画期间暂存的登录方式补写进设置。</summary>
    ''' <summary>动画结束后定时重试补写登录方式。</summary>
    Private Sub StartPendingServerLoginTimer()
        Try
            'DispatcherTimer 必须在 UI 线程创建，否则 Tick 会跑在错误的线程上
            If Not Avalonia.Threading.Dispatcher.UIThread.CheckAccess() Then
                Avalonia.Threading.Dispatcher.UIThread.Post(Sub() StartPendingServerLoginTimer())
                Return
            End If
            If PendingServerLoginTimer Is Nothing Then
                PendingServerLoginTimer = New Avalonia.Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(120)}
                AddHandler PendingServerLoginTimer.Tick,
                    Sub(sender, e)
                        If PendingServerLoginType < 0 OrElse AniControlEnabled <> 0 Then Return
                        PendingServerLoginTimer.Stop()
                        FlushPendingServerLoginType()
                    End Sub
            End If
            PendingServerLoginTimer.Stop()
            PendingServerLoginTimer.Start()
        Catch ex As Exception
            Logger.Warn(ex, "启动补写计时器失败")
        End Try
    End Sub

    Private Sub FlushPendingServerLoginType()
        Try
            If PendingServerLoginType < 0 OrElse AniControlEnabled <> 0 Then Return
            Dim Value As Integer = PendingServerLoginType
            PendingServerLoginType = -1
            '连续修改时以界面上的最后一次选择为准，旧值不再补写
            If ComboServerLogin.SelectedIndex <> Value Then Return
            Dim TargetInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
            If TargetInstance Is Nothing Then Return
            If Settings.Get(Of Integer)("VersionServerLogin", Instance:=TargetInstance) = Value Then Return
            ComboServerLoginLast = Value
            Logger.Info($"补写登录方式：{Value}（版本 {TargetInstance.Name}）")
            PersistLoginType(Value, TargetInstance)
        Catch ex As Exception
            Logger.Warn(ex, "补写登录方式失败")
        End Try
    End Sub

    ''' <summary>下拉关闭后再补一次保存，避免 SelectionChanged 时机不稳定导致首次修改丢失。</summary>
    Private Sub ComboServerLogin_DropDownClosed(sender As Object, e As EventArgs) Handles ComboServerLogin.DropDownClosed
        Avalonia.Threading.Dispatcher.UIThread.Post(
            Sub()
                Try
                    If Not IsLoaded Then Return
                    If ComboServerLogin.SelectedIndex < 0 Then Return
                    Dim NewType As Integer = ComboServerLogin.SelectedIndex
                    Dim TargetInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
                    If TargetInstance Is Nothing Then Return
                    If NewType = 3 AndAlso Not TextServerNide.IsValidated Then Return
                    If NewType = 4 AndAlso Not TextServerAuthServer.IsValidated Then Return
                    If NewType = 5 AndAlso Not TextServerYggdrasilConnect.IsValidated Then Return
                    Dim Stored As Integer = Settings.Get(Of Integer)("VersionServerLogin", Instance:=TargetInstance)
                    If Stored = NewType Then Return
                    LoginTypeUserChanged = True
                    Logger.Info($"下拉关闭后保存登录方式：{NewType}（原 {Stored}，版本 {TargetInstance.Name}）")
                    ComboServerLoginLast = NewType
                    PersistLoginType(NewType, TargetInstance)
                Catch ex As Exception
                    Logger.Warn(ex, "下拉关闭后保存登录方式失败")
                End Try
            End Sub)
    End Sub

    ''' <summary>写入登录方式，并同步全局页面种类缓存，保证回启动页时即使版本还没加载也能显示正确页面。</summary>
    Private Sub PersistLoginType(NewType As Integer, TargetInstance As McInstance)
        If TargetInstance Is Nothing Then Return
        Settings.Set("VersionServerLogin", NewType, Instance:=TargetInstance)
        Settings.Set("LoginPageType", NewType)
    End Sub

    ''' <summary>版本就绪后补读一次登录方式，避免首次进入时因为版本没加载完而显示默认值。</summary>
    Private Sub ScheduleLoginTypeReload()
        Try
            If Not IsLoaded Then Return
            Dim ScheduledInstance As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
            If ScheduledInstance Is Nothing Then Return
            LoginTypeReloadPath = ScheduledInstance.PathVersion
            'DispatcherTimer 必须在 UI 线程创建，否则 Tick 会跑在错误的线程上
            If Not Avalonia.Threading.Dispatcher.UIThread.CheckAccess() Then
                Avalonia.Threading.Dispatcher.UIThread.Post(Sub() ScheduleLoginTypeReload())
                Return
            End If

            LoginTypeReloadRemaining = 12
            If LoginTypeReloadTimer Is Nothing Then
                LoginTypeReloadTimer = New Avalonia.Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(150)}
                AddHandler LoginTypeReloadTimer.Tick,
                    Sub(sender, e)
                        Try
                            LoginTypeReloadRemaining -= 1
                            If LoginTypeReloadRemaining <= 0 Then
                                LoginTypeReloadTimer.Stop()
                                Return
                            End If
                            Dim Current As McInstance = If(PageInstanceLeft.Instance, McInstanceSelected)
                            If Current Is Nothing OrElse String.IsNullOrWhiteSpace(Current.PathVersion) Then Return
                            '页面可能已经切到别的版本：此时不能再把旧版本的设置刷回界面
                            If Not String.Equals(Current.PathVersion, LoginTypeReloadPath, StringComparison.Ordinal) Then
                                LoginTypeReloadTimer.Stop()
                                Return
                            End If
                            LoginTypeReloadTimer.Stop()
                            Dim Stored As Integer = Settings.Get(Of Integer)("VersionServerLogin", Instance:=Current)
                            LoginTypeUserChanged = False
                            SuppressLoginTypeTracking = True
                            ProgrammaticLoginTypeIndex = Stored
                            ComboServerLogin.SelectedIndex = Stored
                            SuppressLoginTypeTracking = False
                            ComboServerLoginLast = ComboServerLogin.SelectedIndex
                            UpdateServerLoginUI()
                            Logger.Info($"版本就绪后补读登录方式：{Stored}")
                        Catch ex As Exception
                            Logger.Warn(ex, "补读登录方式失败")
                        End Try
                    End Sub
            End If
            LoginTypeReloadTimer.Stop()
            LoginTypeReloadTimer.Start()
        Catch ex As Exception
            Logger.Warn(ex, "启动登录方式补读计时器失败")
        End Try
    End Sub

    ''' <summary>从语言资源取文本，取不到时返回键名。</summary>
    Private Function GetLangText(Key As String) As String
        Try
            Dim Res As Object = Nothing
            If Application.Current?.TryGetResource(Key, Nothing, Res) AndAlso Res IsNot Nothing Then Return Res.ToString()
            Return Key
        Catch
            Return Key
        End Try
    End Function

    ''' <summary>用户点开下拉框即视为真实操作，之后的选择不再当作程序化改动。</summary>
    Private Sub ComboServerLogin_PointerPressedForProgrammatic(sender As Object, e As PointerPressedEventArgs) Handles ComboServerLogin.PointerPressed
        ProgrammaticLoginTypeIndex = -1
    End Sub

    Private Sub UpdateServerLoginUI()
        If LabServerNide Is Nothing OrElse ComboServerLogin.SelectedIndex < 0 Then Return
        Dim Type = ComboServerLogin.SelectedIndex
        LabServerNide.IsVisible = Type = 3
        TextServerNide.IsVisible = Type = 3
        PanServerNide.IsVisible = Type = 3
        LabServerAuthName.IsVisible = Type = 4
        TextServerAuthName.IsVisible = Type = 4
        LabServerAuthRegister.IsVisible = Type = 4
        TextServerAuthRegister.IsVisible = Type = 4
        LabServerAuthServer.IsVisible = Type = 4
        TextServerAuthServer.IsVisible = Type = 4
        BtnServerAuthLittle.IsVisible = Type = 4
        LabServerYggdrasilConnect.IsVisible = Type = 5
        TextServerYggdrasilConnect.IsVisible = Type = 5
        LabServerYggdrasilConnectRegister.IsVisible = Type = 5
        TextServerYggdrasilConnectRegister.IsVisible = Type = 5
        LabServerYggdrasilConnectName.IsVisible = Type = 5
        TextServerYggdrasilConnectName.IsVisible = Type = 5
        BtnServerYggdrasilConnectKa4u.IsVisible = Type = 5
        CardServer.TriggerForceResize()
    End Sub

    '卡死你皮肤站
    '卡死你皮肤站
    Private Sub BtnServerYggdrasilConnectKa4u_Click(sender As Object, e As EventArgs) Handles BtnServerYggdrasilConnectKa4u.Click
        If TextServerYggdrasilConnect.Text <> "" AndAlso TextServerYggdrasilConnect.Text <> "https://skin.ka4u.cn/api/yggdrasil" AndAlso
            MyMsgBox("即将把第三方登录设置覆盖为卡死你皮肤站登录。" & vbCrLf & "除非你是服主，或者服主要求你这样做，否则请不要继续。" & vbCrLf & vbCrLf & "是否确实需要覆盖当前设置？",
                     "设置覆盖确认", "继续", "取消") = 2 Then Return
        TextServerYggdrasilConnect.Text = "https://skin.ka4u.cn/api/yggdrasil"
        TextServerYggdrasilConnectRegister.Text = "https://skin.ka4u.cn/auth/register"
        TextServerYggdrasilConnectName.Text = "卡死你皮肤站"
    End Sub

    'LittleSkin
    Private Sub BtnServerAuthLittle_Click(sender As Object, e As EventArgs) Handles BtnServerAuthLittle.Click
        If TextServerAuthServer.Text <> "" AndAlso TextServerAuthServer.Text <> "https://littleskin.cn/api/yggdrasil" AndAlso
            MyMsgBox("即将把第三方登录设置覆盖为 LittleSkin 登录。" & vbCrLf & "除非你是服主，或者服主要求你这样做，否则请不要继续。" & vbCrLf & vbCrLf & "是否确实需要覆盖当前设置？",
                     "设置覆盖确认", "继续", "取消") = 2 Then Return
        TextServerAuthServer.Text = "https://littleskin.cn/api/yggdrasil"
        TextServerAuthRegister.Text = "https://littleskin.cn/auth/register"
        TextServerAuthName.Text = "LittleSkin 登录"
    End Sub

#End Region

#Region "Java 主类别和预览"

    Private Sub ReloadCurrentJava() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.ValidatedTextChanged
        PageInstanceLeft.ReloadCurrentJava()
    End Sub

    Private Sub UpdateJavaRelatedUi() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.TextChanged
        RunInUi(AddressOf _UpdateJavaRelatedUi)
    End Sub
    Private Sub _UpdateJavaRelatedUi()
        Dim JavaWorker = PageInstanceLeft.CurrentJavaWorker
        Select Case ComboArgumentJava.SelectedIndex
            Case 0, 2
                HintArgumentJava.IsVisible = True
                TextArgumentJavaRange.IsVisible = False
                PanArgumentJavaSelect.IsVisible = False
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    If ComboArgumentJava.SelectedIndex = 0 Then
                        HintArgumentJava.Text = $"你的电脑上没有可供该版本使用的 Java，PCL 会在启动游戏时自动下载。"
                        HintArgumentJava.Theme = MyHint.Themes.Yellow
                    Else
                        HintArgumentJava.Text = $"该版本的版本文件夹中没有发现任何 Java！{vbCrLf}请点击此处打开版本文件夹，然后将 Java 文件夹复制进去。"
                        HintArgumentJava.Theme = MyHint.Themes.Red
                    End If
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 1
                HintArgumentJava.IsVisible = True
                TextArgumentJavaRange.IsVisible = True
                PanArgumentJavaSelect.IsVisible = False
                '首次设置
                If Not Settings.HasSaved("VersionArgumentJavaRange", PageInstanceLeft.Instance) Then
                    Dim DefaultRange As String = GetJavaRequirement(PageInstanceLeft.Instance).Range.ToString.Replace("-∞", "").Replace("+∞", "")
                    Settings.Set("VersionArgumentJavaRange", DefaultRange, PageInstanceLeft.Instance)
                    TextArgumentJavaRange.Text = DefaultRange
                End If
                '输入的范围有误
                If Not String.IsNullOrEmpty(TextArgumentJavaRange.ValidateResult) Then
                    HintArgumentJava.Text = $"Java 版本范围错误：{TextArgumentJavaRange.ValidateResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Red
                    Return
                End If
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    HintArgumentJava.Text = $"你的电脑上没有任何 Java 符合该版本范围！{vbCrLf}如果 Mojang 提供了对应版本的 Java，PCL 会在启动游戏时自动下载。"
                    HintArgumentJava.Theme = MyHint.Themes.Yellow
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 3
                HintArgumentJava.IsVisible = False
                TextArgumentJavaRange.IsVisible = False
                PanArgumentJavaSelect.IsVisible = True
        End Select
    End Sub
    Private Sub HintArgumentJava_Click(sender As Object, e As PointerReleasedEventArgs) Handles HintArgumentJava.Click
        If ComboArgumentJava.SelectedIndex = 2 Then PageInstanceOverall.OpenInstanceFolder(PageInstanceLeft.Instance)
    End Sub

#End Region

#Region "选择特定 Java 的下拉框"

    '刷新 Java 下拉框显示
    Public Sub UpdateJavaList()
        If ComboArgumentJavaSelect Is Nothing OrElse LabArgumentJava Is Nothing OrElse Not ComboArgumentJavaSelect.IsLoaded Then Return
        ComboArgumentJavaSelect.Items.Clear()
        '还需要等待搜索结束
        If JavaListRefreshWorker.Running Then
            BtnArgumentJavaSearch.IsEnabled = False
            ComboArgumentJavaSelect.IsEnabled = False
            LabArgumentJava.Text = "搜索中 …"
            Return
        End If
        '========================================== 显示结果 ==========================================
        BtnArgumentJavaSearch.IsEnabled = True
        ComboArgumentJavaSelect.IsEnabled = True
        Dim SelectedJava As Java = Configs.JavaForced.Get(PageInstanceLeft.Instance.Config)
        '更新下拉框文本
        If Not Configs.JavaList.Get().Any() Then
            LabArgumentJava.Text = "未找到 Java，点击以导入已有的 Java"
        ElseIf SelectedJava Is Nothing Then
            LabArgumentJava.Text = "点击选择 Java …"
        Else
            LabArgumentJava.Text = SelectedJava.ToString
        End If
        '更新列表
        Try
            For Each JavaEntry In Configs.JavaList.Get()
                Dim JavaItem As New MyListItem With {
                    .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Type = MyListItem.CheckType.Clickable,
                    .Tag = JavaEntry, .Title = JavaEntry.ToString}
                AddHandler JavaItem.PointerReleased, Sub(s, e) e.Handled = True
                AddHandler JavaItem.Click,
                Sub()
                    Configs.JavaForced.Set(JavaEntry, PageInstanceLeft.Instance.Config)
                    UpdateJavaList()
                    ComboArgumentJavaSelect.IsDropDownOpen = False
                End Sub
                ComboArgumentJavaSelect.Items.Add(JavaItem)
                Dim Buttons As New List(Of MyIconButton)
                '从列表中移除按钮
                Dim IsOfficial As Boolean = PathUtils.IsParentOf($"{Paths.AppData}.minecraft\runtime\", JavaEntry.Folder)
                Dim DeleteButton As New MyIconButton With {.Logo = Logo.IconButtonStop, .Height = 24, .Width = 24}
                DeleteButton.IsEnabled = Not IsOfficial
                DeleteButton.ToolTip = If(DeleteButton.IsEnabled, "从列表中移除", "无法移除官方 Java")
                AddHandler DeleteButton.Click, Sub() ManuallyRemoveJava(JavaEntry)
                ToolTip.SetShowOnDisabled(DeleteButton, True)
                Buttons.Add(DeleteButton)
                '打开文件夹按钮
                Dim OpenButton As New MyIconButton With {.Logo = Logo.IconButtonOpen, .LogoScale = 1.1, .Height = 24, .Width = 24}
                OpenButton.ToolTip = "打开文件夹"
                AddHandler OpenButton.Click, Sub() OpenExplorer(JavaEntry.JavaExePath)
                Buttons.Add(OpenButton)
                JavaItem.Buttons = Buttons
            Next
            Dim ImportItem As New MyListItem With {
                .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Title = " 导入电脑中已有的 Java…", .Type = MyListItem.CheckType.Clickable}
            AddHandler ImportItem.PointerReleased,
            Sub(s, e)
                e.Handled = True
                ManuallyImportJava()
            End Sub
            ComboArgumentJavaSelect.Items.Add(ImportItem)
        Catch ex As Exception
            Logger.Error(ex, "更新 Java 下拉框失败")
        End Try
    End Sub
    Private Sub BtnAdvanceJavaSearch_Click() Handles BtnArgumentJavaSearch.Click
        ManuallySearchJava()
    End Sub

#End Region

    '版本隔离
    Private Sub ComboArgumentIndieV2_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentIndieV2.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        Static IsReverting As Boolean = False
        If IsReverting Then Return
        If MyMsgBox("调整版本隔离设置后，你需要游戏存档、Mod 等文件手动迁移到新的游戏文件夹中。" & vbCrLf &
                    "如果发现存档消失，把这项设置改回来就能恢复。" & vbCrLf &
                    "如果你不会迁移存档，不建议修改这项设置！",
                    "警告", "我知道我在做什么", "取消", IsWarn:=True) = 2 Then
            IsReverting = True
            If e.RemovedItems.Count > 0 Then ComboArgumentIndieV2.SelectedItem = e.RemovedItems(0)
            IsReverting = False
        End If
        '实际应用设置
        Settings.Set("VersionArgumentIndieV2", sender.SelectedIndex = 0, Instance:=PageInstanceLeft.Instance)
    End Sub

    '启动前执行命令
    Private Sub TextAdvanceRun_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TextAdvanceRun.TextChanged
        CheckAdvanceRunWait.IsVisible = TextAdvanceRun.Text <> ""
    End Sub

    '切换到全局设置
    Private Sub BtnSwitch_Click(sender As Object, e As EventArgs) Handles BtnSwitch.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
    End Sub

    '去除参数中的回车
    Private Sub ReplaceEnter(sender As MyTextBox, e As TextChangedEventArgs) Handles TextAdvanceJvm.TextChanged, TextAdvanceGame.TextChanged
        Dim NewText = sender.Text.ReplaceLineEndings(" ", mergeMultiple:=True)
        If NewText = sender.Text Then Return
        Dim CaretIndex = sender.CaretIndex
        sender.Text = NewText
        sender.CaretIndex = Math.Max(0, CaretIndex - 1)
    End Sub

End Class
