''' <summary>
''' 启动器自身的内存整理：在合适的时机回收图片缓存并触发 GC，降低空闲占用。
''' </summary>
Public Module ModMemory

    Private LastTrimTick As Long
    Private Const TrimIntervalMs As Long = 60 * 1000

    ''' <summary>
    ''' 空闲整理：释放图片缓存并执行一次紧凑 GC。
    ''' 只有启动器不可见（已隐藏、最小化或非活动窗口）时才会清理图片缓存，避免正在显示时闪一下。
    ''' </summary>
    Public Sub TrimIdle(Optional Reason As String = "空闲")
        Try
            Dim Now = GetTimeMs()
            If (Now - LastTrimTick).Clamp(0, 100000) < TrimIntervalMs Then Return
            LastTrimTick = Now
            Dim CanDropImages As Boolean = Not IsLauncherVisible()
            Dim Before As Long = GC.GetTotalMemory(False)
            If CanDropImages Then MyBitmap.ClearResourceCache()
            GC.Collect(2, GCCollectionMode.Optimized, False, False)
            GC.WaitForPendingFinalizers()
            GC.Collect(2, GCCollectionMode.Optimized, False, False)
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
    ''' 游戏启动后整理。按“启动器可见性”设置决定力度：
    ''' 仍保持可见时只做 GC，隐藏/最小化/关闭时才清理图片缓存。
    ''' </summary>
    Public Sub TrimAfterLaunch()
        Try
            LastTrimTick = 0
            Select Case Settings.Get(Of Integer)("LaunchArgumentVisible")
                Case 5
                    TrimIdle("游戏启动后，启动器保持可见")
                Case Else
                    TrimIdle("游戏启动后，启动器不可见")
            End Select
        Catch ex As Exception
            Logger.Warn(ex, "启动后内存整理失败")
        End Try
    End Sub

End Module
