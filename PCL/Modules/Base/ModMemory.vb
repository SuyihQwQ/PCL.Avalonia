''' <summary>
''' 启动器自身的内存与后台开销整理：
''' 窗口不可见（隐藏 / 最小化 / 失焦）时挂起动画引擎并回收图片缓存与堆内存，
''' 让启动器在游戏运行时几乎不占用 CPU 与内存。
''' </summary>
Public Module ModMemory

    Private LastTrimTick As Long
    ''' <summary>常规整理的最小间隔，避免频繁 GC 反而拖慢界面。</summary>
    Private Const TrimIntervalMs As Long = 60 * 1000
    ''' <summary>启动器不可见时的定期整理间隔。</summary>
    Private Const HiddenTrimIntervalMs As Long = 5 * 60 * 1000

    Private HiddenTrimTimer As Avalonia.Threading.DispatcherTimer
    ''' <summary>启动器当前是否处于“后台”状态（已按可见性设置隐藏或最小化）。</summary>
    Private IsBackground As Boolean

    ''' <summary>
    ''' 整理内存：释放图片缓存并执行紧凑 GC。
    ''' <paramref name="Force"/> 为 True 时忽略最小间隔限制。
    ''' </summary>
    Public Sub TrimIdle(Optional Reason As String = "空闲", Optional Force As Boolean = False)
        Try
            Dim Now = GetTimeMs()
            If Not Force AndAlso (Now - LastTrimTick).Clamp(0, 100000) < TrimIntervalMs Then Return
            LastTrimTick = Now
            Dim CanDropImages As Boolean = Not IsLauncherVisible()
            Dim Before As Long = GC.GetTotalMemory(False)
            If CanDropImages Then
                MyBitmap.ClearResourceCache()
                MyBitmap.ClearConvertedCache()
                RemoteImage.ClearCache()
            End If
            '隐藏时顺带压缩大对象堆，单文件启动器里图片与缓冲常在 LOH 上
            If CanDropImages Then
                Try
                    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce
                Catch
                End Try
            End If
            '不能在 UI 线程上做阻塞式回收：WaitForPendingFinalizers 要等终结器队列清空，
            '图片缓存改用 GC 回收后队列里常有大量位图，在 UI 线程上等会直接卡住界面。
            '这里只发起后台回收，不等结果，内存数字也就取回收前的值。
            GC.Collect(2, GCCollectionMode.Forced, False, False)
            Dim After As Long = GC.GetTotalMemory(False)
            Logger.Info($"[内存整理] {Reason}（{(If(CanDropImages, "含图片缓存", "仅 GC"))}）：{Before \ 1024} KB → {After \ 1024} KB")
        Catch ex As Exception
            Logger.Warn(ex, "内存整理失败")
        End Try
    End Sub

    ''' <summary>启动器窗口当前是否对用户可见（隐藏 / 最小化都算不可见）。</summary>
    Private Function IsLauncherVisible() As Boolean
        Try
            Dim Frm = ModMain.FrmMain
            If Frm Is Nothing Then Return False
            If Frm.Hidden Then Return False
            If Frm.WindowState = Avalonia.Controls.WindowState.Minimized Then Return False
            Return Frm.IsVisible
        Catch
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 启动器可见性变化时调用：进入后台就挂起动画引擎并做一次彻底整理，
    ''' 回到前台就恢复动画引擎并停止后台整理。由窗口隐藏、最小化、恢复以及启动后的可见性设置共同触发。
    ''' </summary>
    Public Sub NotifyVisibilityChanged(Visible As Boolean)
        Try
            If Visible Then
                StopHiddenTrim()
                ModAnimation.AniResume()
            Else
                ModAnimation.AniSuspend()
                '进入后台时立刻整理一次，别等 60 秒的节流
                TrimIdle("启动器进入后台", Force:=True)
                StartHiddenTrim()
            End If
        Catch ex As Exception
            Logger.Warn(ex, "处理启动器可见性变化失败")
        End Try
    End Sub

    ''' <summary>后台期间定期整理，长时间挂机也不会慢慢涨上去。</summary>
    Private Sub StartHiddenTrim()
        Try
            If Not Avalonia.Threading.Dispatcher.UIThread.CheckAccess() Then
                Avalonia.Threading.Dispatcher.UIThread.Post(AddressOf StartHiddenTrim)
                Return
            End If
            '测试环境不要留常驻定时器：headless 清理阶段会被这类定时器拖住，导致用例收尾卡死
            If Environment.GetEnvironmentVariable("PCL_DISABLE_ANIM_ENGINE") = "1" Then Return
            IsBackground = True
            If HiddenTrimTimer Is Nothing Then
                HiddenTrimTimer = New Avalonia.Threading.DispatcherTimer With {
                    .Interval = TimeSpan.FromMilliseconds(HiddenTrimIntervalMs)}
                AddHandler HiddenTrimTimer.Tick,
                    Sub(sender, e)
                        If Not IsBackground Then
                            StopHiddenTrim()
                            Return
                        End If
                        TrimIdle("启动器处于后台", Force:=True)
                    End Sub
            End If
            HiddenTrimTimer.Start()
        Catch ex As Exception
            Logger.Warn(ex, "启动后台内存整理失败")
        End Try
    End Sub

    Private Sub StopHiddenTrim()
        Try
            IsBackground = False
            HiddenTrimTimer?.Stop()
        Catch ex As Exception
            Logger.Warn(ex, "停止后台内存整理失败")
        End Try
    End Sub

    ''' <summary>
    ''' 游戏启动后整理。按“启动器可见性”设置决定力度：
    ''' 仍保持可见时只做 GC，隐藏/最小化时才清理图片缓存并进入后台模式。
    ''' </summary>
    Public Sub TrimAfterLaunch()
        Try
            LastTrimTick = 0
            Select Case Settings.Get(Of Integer)("LaunchArgumentVisible")
                Case 5
                    TrimIdle("游戏启动后，启动器保持可见")
                Case Else
                    '窗口可能已经隐藏或最小化（隐藏/最小化的钩子已处理过挂起），这里只补一次整理
                    If ModAnimation.AniIsSuspended Then
                        TrimIdle("游戏启动后，启动器已在后台", Force:=True)
                    Else
                        NotifyVisibilityChanged(False)
                    End If
            End Select
        Catch ex As Exception
            Logger.Warn(ex, "启动后内存整理失败")
        End Try
    End Sub

End Module
