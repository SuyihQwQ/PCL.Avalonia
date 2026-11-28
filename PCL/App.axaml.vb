Imports Avalonia
Imports Avalonia.Controls.ApplicationLifetimes
Imports Avalonia.Markup.Xaml
Imports Avalonia.Threading

Public Class App
    Inherits Application

    Public Overrides Sub Initialize()
        AvaloniaXamlLoader.Load(Me)
    End Sub

    Public Overrides Sub OnFrameworkInitializationCompleted()
        FixDispatcherClock()
        Localization.Initialize(Settings.Get(Of String)("UiLanguage"))
        ThemeRefresh()
        FontConfig.ApplyRuntime()
        ModProxy.MigrateLegacyProxySettings()
        AddHandler ActualThemeVariantChanged, Sub() ThemeVariantChanged()
        If TypeOf ApplicationLifetime Is IClassicDesktopStyleApplicationLifetime Then
            Dim Desktop = DirectCast(ApplicationLifetime, IClassicDesktopStyleApplicationLifetime)
            EnsureLinuxDesktopEntry()
            If Settings.Get(Of Boolean)("UiLauncherLogo") Then
                FrmStart = New FormSplash()
                FrmStart.Show()
            End If
            Desktop.MainWindow = New FormMain()
            SetupMacAppMenu()
            ModJava.JavaInit()
        End If
        MyBase.OnFrameworkInitializationCompleted()
    End Sub

    ''' <summary>
    ''' macOS 菜单栏：把应用菜单替换为 PCL 自己的条目（关于、设置、打开文件夹、最小化、退出）。
    ''' 未设置时 Avalonia 会显示默认菜单，应用名也只是 “Avalonia Application”。
    ''' </summary>
    Private Sub SetupMacAppMenu()
        If Not OperatingSystem.IsMacOS() Then Return
        Try
            Dim Menu As New NativeMenu()
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuAbout", "关于 PCL.Avalonia"),
                Sub() NavigateTo(FormMain.PageType.Other, FormMain.PageSubType.OtherAbout)))
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuSettings", "设置…"),
                Sub() NavigateTo(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch),
                New KeyGesture(Key.OemComma, KeyModifiers.Meta)))
            Menu.Add(New NativeMenuItemSeparator())
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuOpenDataFolder", "打开数据文件夹"),
                Sub() OpenExplorer(PathData)))
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuOpenGameFolder", "打开游戏文件夹"),
                Sub() OpenExplorer(McFolderSelected)))
            Menu.Add(New NativeMenuItemSeparator())
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuMinimize", "最小化"),
                Sub()
                    If FrmMain IsNot Nothing Then FrmMain.WindowState = WindowState.Minimized
                End Sub,
                New KeyGesture(Key.M, KeyModifiers.Meta)))
            Menu.Add(NewMacMenuItem(Localization.GetText("LangMacMenuQuit", "退出 PCL.Avalonia"),
                Sub()
                    If FrmMain IsNot Nothing Then
                        FrmMain.EndProgram(True)
                    Else
                        Environment.Exit(0)
                    End If
                End Sub,
                New KeyGesture(Key.Q, KeyModifiers.Meta)))
            NativeMenu.SetMenu(Me, Menu)
            Logger.Info("已创建 macOS 菜单")
        Catch ex As Exception
            Logger.Warn(ex, "创建 macOS 菜单失败")
        End Try
    End Sub

    Private Function NewMacMenuItem(Header As String, Action As Action, Optional Gesture As KeyGesture = Nothing) As NativeMenuItem
        Dim Item As New NativeMenuItem(Header)
        If Gesture IsNot Nothing Then Item.Gesture = Gesture
        AddHandler Item.Click, Sub()
                                   RunInUi(Sub()
                                               Try
                                                   Action()
                                               Catch ex As Exception
                                                   Logger.Warn(ex, $"macOS 菜单项执行失败：{Header}")
                                               End Try
                                           End Sub)
                               End Sub
        Return Item
    End Function

    Private Sub NavigateTo(Page As FormMain.PageType, SubPage As FormMain.PageSubType)
        If FrmMain Is Nothing Then Return
        FrmMain.PageChange(New FormMain.PageStackData With {.Page = Page}, SubPage)
    End Sub

    ''' <summary>
    ''' Avalonia 12 在 Wayland 平台初始化前就会创建 UI Dispatcher，其 Now 使用 Dispatcher 自带的 Stopwatch；
    ''' 之后接入的 ManagedDispatcherImpl 用另一个时钟等待定时器，两者固定偏差（平台初始化耗时）会让所有
    ''' DispatcherTimer 推迟同样时长，表现为动画只有几帧。这里把计时源改为与等待时钟一致的平台时钟。
    ''' </summary>
    Private Sub FixDispatcherClock()
        Try
            Dim DispatcherType = GetType(Dispatcher)
            Dim ImplField = DispatcherType.GetField("_impl", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance)
            Dim TimeProviderField = DispatcherType.GetField("_timeProvider", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance)
            If ImplField Is Nothing OrElse TimeProviderField Is Nothing Then Return
            Dim Impl = ImplField.GetValue(Dispatcher.UIThread)
            If Impl Is Nothing Then Return
            Dim NowProperty = Impl.GetType().GetProperty("Now", Reflection.BindingFlags.Public Or Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance)
            If NowProperty Is Nothing Then Return
            Dim ImplNow = CLng(NowProperty.GetValue(Impl))
            Dim OldProvider = TryCast(TimeProviderField.GetValue(Dispatcher.UIThread), Func(Of Long))
            Dim Skew = If(OldProvider Is Nothing, 0L, OldProvider() - ImplNow)
            If Math.Abs(Skew) <= 2 Then Return
            Dim PlatformNow As Func(Of Long) = Function() CLng(NowProperty.GetValue(Impl))
            TimeProviderField.SetValue(Dispatcher.UIThread, PlatformNow)
            Logger.Info($"已校正 Dispatcher 计时时钟，偏差 {Skew} ms")
        Catch ex As Exception
            Logger.Warn(ex, "校正 Dispatcher 计时时钟失败")
        End Try
    End Sub

End Class
