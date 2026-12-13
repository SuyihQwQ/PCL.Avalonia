Imports SoundFlow.Abstracts.Devices
Imports SoundFlow.Backends.MiniAudio
Imports SoundFlow.Components
Imports SoundFlow.Enums
Imports SoundFlow.Providers
Imports SoundFlow.Structs

''' <summary>
''' 背景音乐管理。
''' 播放后端为 SoundFlow（跨平台，内置 miniaudio）。
''' </summary>
Public Module ModMusic

#Region "播放列表"

    ''' <summary>
    ''' 背景音乐文件夹路径。
    ''' </summary>
    Private ReadOnly Property MusicsPath As String
        Get
            Return Path.Combine(PathData, "Musics")
        End Get
    End Property

    ''' <summary>
    ''' 接下来要播放的音乐文件路径。未初始化时为 Nothing。
    ''' </summary>
    Public MusicWaitingList As List(Of String) = Nothing
    ''' <summary>
    ''' 全部音乐文件路径。未初始化时为 Nothing。
    ''' </summary>
    Public MusicAllList As List(Of String) = Nothing

    ''' <summary>
    ''' 初始化音乐播放列表。
    ''' </summary>
    ''' <param name="ForceReload">强制全部重新载入列表。</param>
    ''' <param name="PreventFirst">在重载列表时避免让某项成为第一项。</param>
    Private Sub MusicListInit(ForceReload As Boolean, Optional PreventFirst As String = Nothing)
        If ForceReload Then MusicAllList = Nothing
        Try
            '初始化全部可用音乐列表
            If MusicAllList Is Nothing Then
                MusicAllList = New List(Of String)
                DirectoryUtils.Create(MusicsPath)
                For Each File In DirectoryUtils.EnumerateFiles(MusicsPath, True)
                    '文件夹可能会被加入 .ini 文件夹配置文件、一些乱七八糟的 .jpg 文件啥的
                    If {"ini", "jpg", "txt", "cfg", "lrc", "db", "png"}.Contains(PathUtils.GetExtension(File)) Then Continue For
                    MusicAllList.Add(File)
                Next
            End If
            '打乱顺序播放
            MusicWaitingList = If(Settings.Get(Of Boolean)("UiMusicRandom"), New List(Of String)(MusicAllList).Shuffle().ToList, New List(Of String)(MusicAllList))
            If PreventFirst IsNot Nothing AndAlso MusicWaitingList.FirstOrDefault = PreventFirst Then
                '若需要避免成为第一项的为第一项，则将它放在最后
                MusicWaitingList.RemoveAt(0)
                MusicWaitingList.Add(PreventFirst)
            End If
        Catch ex As Exception
            Logger.Error(ex, "初始化音乐列表失败")
        End Try
    End Sub
    ''' <summary>
    ''' 获取下一首播放的音乐路径并将其从列表中移除。
    ''' 如果没有，可能会返回 Nothing。
    ''' </summary>
    Private Function DequeueNextMusicAddress() As String
        Dim Result As String
        '初始化，确保存在音乐
        If MusicAllList Is Nothing OrElse Not MusicAllList.Any() OrElse Not MusicWaitingList.Any() Then MusicListInit(False)
        '出列下一个音乐，如果出列结束则生成新列表
        If MusicWaitingList.Any() Then
            Result = MusicWaitingList(0)
            MusicWaitingList.RemoveAt(0)
        Else
            Result = Nothing
        End If
        If Not MusicWaitingList.Any() Then MusicListInit(False, Result)
        Return Result
    End Function

#End Region

#Region "UI 控制"

    ''' <summary>
    ''' 刷新背景音乐按钮 UI 与设置页 UI。
    ''' </summary>
    Private Sub MusicRefreshUI()
        RunInUi(
        Sub()
            Try
                If FrmMain Is Nothing OrElse FrmMain.BtnExtraMusic Is Nothing Then Return
                If MusicAllList Is Nothing OrElse Not MusicAllList.Any() Then
                    '无背景音乐
                    FrmMain.BtnExtraMusic.Show = False
                Else
                    '有背景音乐
                    FrmMain.BtnExtraMusic.Show = True
                    Dim ToolTipText As String
                    If MusicState = MusicStates.Pause Then
                        FrmMain.BtnExtraMusic.Logo = Logo.IconPlay
                        FrmMain.BtnExtraMusic.LogoScale = 0.8
                        ToolTipText = "已暂停：" & PathUtils.GetFileNameWithoutExtension(MusicCurrent)
                        If MusicAllList.Count > 1 Then
                            ToolTipText += vbCrLf & "左键恢复播放，右键播放下一曲。"
                        Else
                            ToolTipText += vbCrLf & "左键恢复播放，右键重新从头播放。"
                        End If
                    Else
                        FrmMain.BtnExtraMusic.Logo = Logo.IconMusic
                        FrmMain.BtnExtraMusic.LogoScale = 1
                        ToolTipText = "正在播放：" & PathUtils.GetFileNameWithoutExtension(MusicCurrent)
                        If MusicAllList.Count > 1 Then
                            ToolTipText += vbCrLf & "左键暂停，右键播放下一曲。"
                        Else
                            ToolTipText += vbCrLf & "左键暂停，右键重新从头播放。"
                        End If
                    End If
                    If FrmMain?.BtnExtraMusic IsNot Nothing Then ToolTip.SetTip(FrmMain.BtnExtraMusic, ToolTipText)
                End If
                If PageSetupUI.Instance IsNot Nothing Then PageSetupUI.Instance.MusicRefreshUI()

            Catch ex As Exception
                Logger.Error(ex, "刷新背景音乐 UI 失败")
            End Try
        End Sub)
    End Sub

    ''' <summary>
    ''' 让音乐在暂停、播放间切换，并显示提示文本。
    ''' </summary>
    Public Sub MusicControlPause()
        If MusicNAudio Is Nothing Then
            Hint("音乐播放尚未开始！", HintType.Red)
        Else
            Select Case MusicState
                Case MusicStates.Pause
                    MusicResume()
                Case MusicStates.Play
                    MusicPause()
                Case Else
                    Logger.Warn("音乐目前为停止状态，已强制尝试开始播放")
                    MusicRefreshPlay(False)
            End Select
        End If
    End Sub

    ''' <summary>
    ''' 播放下一曲，并显示提示文本。
    ''' </summary>
    Public Sub MusicControlNext()
        If MusicAllList.IsSingle Then
            MusicStartPlay(MusicCurrent)
            Hint("重新播放：" & PathUtils.GetLastPart(MusicCurrent), HintType.Green)
        Else
            Dim Address As String = DequeueNextMusicAddress()
            If Address Is Nothing Then
                Hint("没有可以播放的音乐！", HintType.Red)
            Else
                MusicStartPlay(Address)
                Hint("正在播放：" & PathUtils.GetLastPart(Address), HintType.Green)
            End If
        End If
        MusicRefreshUI()
    End Sub

#End Region

#Region "主状态控制"

    ''' <summary>
    ''' 获取当前的音乐播放状态。
    ''' </summary>
    Public ReadOnly Property MusicState As MusicStates
        Get
            If MusicNAudio Is Nothing Then Return MusicStates.Stop
            Select Case MusicNAudio.State
                Case PlaybackState.Stopped
                    Return MusicStates.Stop
                Case PlaybackState.Paused
                    Return MusicStates.Pause
                Case Else
                    Return MusicStates.Play
            End Select
        End Get
    End Property
    Public Enum MusicStates
        [Stop]
        Play
        Pause
    End Enum

    ''' <summary>
    ''' 重载播放列表并尝试开始播放背景音乐。
    ''' </summary>
    ''' <param name="ShowHint">是否显示刷新提示。</param>
    Public Sub MusicRefreshPlay(ShowHint As Boolean, Optional IsFirstLoad As Boolean = False)
        Try

            MusicListInit(True)
            If Not MusicAllList.Any() Then
                If MusicNAudio Is Nothing Then
                    If ShowHint Then Hint("未检测到可用的背景音乐！", HintType.Red)
                Else
                    MusicNAudio = Nothing
                    If ShowHint Then Hint("背景音乐已清除！", HintType.Green)
                End If
            Else
                Dim Address As String = DequeueNextMusicAddress()
                If Address Is Nothing Then
                    If ShowHint Then Hint("没有可以播放的音乐！", HintType.Red)
                Else
                    Try
                        MusicStartPlay(Address, IsFirstLoad)
                        If ShowHint Then Hint("背景音乐已刷新：" & PathUtils.GetLastPart(Address), HintType.Green, False)
                    Catch
                    End Try
                End If
            End If
            MusicRefreshUI()

        Catch ex As Exception
            Logger.Error(ex, "刷新背景音乐播放失败")
        End Try
    End Sub

    ''' <summary>
    ''' 开始播放音乐。
    ''' </summary>
    Private Sub MusicStartPlay(Address As String, Optional IsFirstLoad As Boolean = False)
        If Address Is Nothing Then Return
        Logger.Info($"播放开始：{Address}")
        MusicCurrent = Address
        RunInNewThread(Sub() MusicLoop(IsFirstLoad), "Music", ThreadPriority.BelowNormal)
    End Sub

    '播放与暂停

    ''' <summary>
    ''' 暂停音乐播放，返回是否成功切换了状态。
    ''' </summary>
    Public Function MusicPause() As Boolean
        If MusicState = MusicStates.Play Then
            RunInThread(
            Sub()
                Logger.Info("已暂停播放")
                MusicNAudio?.Pause()
                MusicRefreshUI()
            End Sub)
            Return True
        Else
            Logger.Info($"无需暂停播放，当前状态为 {MusicState}")
            Return False
        End If
    End Function

    ''' <summary>
    ''' 继续音乐播放，返回是否成功切换了状态。
    ''' </summary>
    Public Function MusicResume() As Boolean
        If MusicState = MusicStates.Play OrElse MusicAllList Is Nothing OrElse Not MusicAllList.Any() Then
            Logger.Info($"无需继续播放，当前状态为 {MusicState}")
            Return False
        Else
            RunInThread(
            Sub()
                Logger.Info("已恢复播放")
                MusicNAudio?.[Resume]()
                MusicRefreshUI()
            End Sub)
            Return True
        End If
    End Function

#End Region

    ''' <summary>
    ''' 当前正在播放的音乐播放器。
    ''' </summary>
    Public MusicNAudio As MusicPlayer = Nothing
    ''' <summary>
    ''' 当前播放的音乐地址。
    ''' </summary>
    Private MusicCurrent As String = ""

    ''' <summary>
    ''' 在 MusicNAudio 不变的前提下，持续播放某地址的音乐，且在播放结束后随机播放下一曲。
    ''' </summary>
    Private MusicDebugTick As Long

    Private Sub MusicLoop(Optional IsFirstLoad As Boolean = False)
        Dim CurrentWave As MusicPlayer = Nothing
        Try
            '开始播放
            CurrentWave = New MusicPlayer(MusicCurrent)
            MusicNAudio = CurrentWave
            CurrentWave.Play()
            '第一次打开的暂停
            If IsFirstLoad AndAlso Not Settings.Get(Of Boolean)("UiMusicAuto") Then CurrentWave.Pause()
            MusicRefreshUI()
            '停止条件：播放完毕或变化
            Dim PreviousVolume = -1
            Dim LastPosition As Double = -1
            Dim StuckCount As Integer = 0
            While CurrentWave Is MusicNAudio
                '部分格式 miniaudio 不会把 State 置为 Playing，因此改用“进度是否推进”判断是否仍在播放
                Dim PositionNow As Double = CurrentWave.CurrentTime.TotalMilliseconds
                If CurrentWave.State = PlaybackState.Stopped Then Exit While
                If Math.Abs(PositionNow - LastPosition) < 1 Then
                    '暂停期间进度本就不会推进，不能据此判定播放结束
                    If MusicState = MusicStates.Play Then
                        StuckCount += 1
                        '连续 30 次（约 3 秒）进度都没动，认为播放已结束
                        If StuckCount >= 30 Then Exit While
                    End If
                Else
                    StuckCount = 0
                    LastPosition = PositionNow
                End If
                If Settings.Get(Of Integer)("UiMusicVolume") <> PreviousVolume Then
                    '更新音量
                    PreviousVolume = Settings.Get(Of Integer)("UiMusicVolume")
                    CurrentWave.Volume = PreviousVolume / 1000
                End If
                '更新进度条
                Dim Total = CurrentWave.TotalTime.TotalMilliseconds
                Dim Percent = If(Total <= 0, 0, PositionNow / Total)
                '调试模式每秒打印一次播放状态，便于定位进度不动的格式
                If ModeDebug AndAlso StuckCount = 0 AndAlso (GetTimeMs() - MusicDebugTick).Clamp(0, 100000) >= 1000 Then
                    MusicDebugTick = GetTimeMs()
                    Logger.Info($"[音乐进度] State={CurrentWave.State}, Time={PositionNow:0}ms, Duration={Total:0}ms, Percent={Percent:0.000}")
                End If
                RunInUi(Sub()
                            If FrmMain IsNot Nothing AndAlso FrmMain.BtnExtraMusic IsNot Nothing Then FrmMain.BtnExtraMusic.Progress = Percent
                        End Sub)
                Thread.Sleep(100)
            End While
            '当前音乐已播放结束，继续下一曲
            If CurrentWave.State = PlaybackState.Stopped AndAlso MusicAllList.Any Then MusicStartPlay(DequeueNextMusicAddress())
        Catch ex As Exception
            Logger.Warn(ex, $"播放音乐出现内部错误（{MusicCurrent}）")
            If TypeOf ex Is MiniaudioException Then
                Hint("你的音频设备正被其他程序占用或不可用。请在关闭占用的程序后重启 PCL，才能恢复音乐播放功能！", HintType.Red)
                Thread.Sleep(1000000000)
            End If
            If Not ({"wav", "mp3", "flac"}.Contains(PathUtils.GetExtension(MusicCurrent))) Then
                Hint("播放音乐失败（" & PathUtils.GetLastPart(MusicCurrent) & "）：PCL 可能不支持此音乐格式，请将格式转换为 .wav、.mp3 或 .flac 后再试", HintType.Red)
            Else
                Logger.Error(ex, $"播放音乐失败（{PathUtils.GetLastPart(MusicCurrent)}）", LogBehavior.Toast)
            End If
            '将播放错误的音乐从列表中移除
            MusicAllList.Remove(MusicCurrent)
            MusicWaitingList.Remove(MusicCurrent)
            MusicRefreshUI()
            '等待 2 秒后继续播放
            Thread.Sleep(2000)
            If TypeOf ex Is FileNotFoundException Then
                MusicRefreshPlay(True, IsFirstLoad)
            Else
                MusicStartPlay(DequeueNextMusicAddress(), IsFirstLoad)
            End If
        Finally
            CurrentWave?.Dispose()
            MusicRefreshUI()
        End Try
    End Sub

    ''' <summary>
    ''' 基于 SoundFlow 的音乐播放器，封装暂停、音量与进度读取。
    ''' </summary>
    Public Class MusicPlayer
        Implements IDisposable

        Private ReadOnly AudioEngineInstance As MiniAudioEngine
        Private ReadOnly PlaybackDevice As AudioPlaybackDevice
        Private ReadOnly DataProvider As AssetDataProvider
        Private ReadOnly Player As SoundPlayer

        Public Sub New(FilePath As String)
            AudioEngineInstance = New MiniAudioEngine()
            Dim Format = AudioFormat.DvdHq
            '必须按播放格式解码：SoundPlayer 与设备都使用 DvdHq，若按源文件采样率/声道解码，
            '非 48kHz 或单声道音频会以错误速度播放（采样率不匹配、单声道被当成双声道）
            Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                DataProvider = New AssetDataProvider(AudioEngineInstance, Format, Stream)
            End Using
            Player = New SoundPlayer(AudioEngineInstance, Format, DataProvider)
            PlaybackDevice = AudioEngineInstance.InitializePlaybackDevice(Nothing, Format, Nothing)
            PlaybackDevice.MasterMixer.AddComponent(Player)
            PlaybackDevice.Start()
        End Sub

        ''' <summary>
        ''' 当前播放状态。
        ''' </summary>
        Public ReadOnly Property State As PlaybackState
            Get
                Return Player.State
            End Get
        End Property

        ''' <summary>
        ''' 播放音量，范围为 0 到 1。
        ''' </summary>
        Public Property Volume As Double
            Get
                Return Player.Volume
            End Get
            Set(value As Double)
                Player.Volume = Math.Clamp(value, 0, 1)
            End Set
        End Property

        ''' <summary>
        ''' 当前播放进度。
        ''' </summary>
        Public ReadOnly Property CurrentTime As TimeSpan
            Get
                Return TimeSpan.FromSeconds(Player.Time)
            End Get
        End Property

        ''' <summary>
        ''' 音乐总时长。
        ''' </summary>
        Public ReadOnly Property TotalTime As TimeSpan
            Get
                Return TimeSpan.FromSeconds(Player.Duration)
            End Get
        End Property

        Public Sub Play()
            Player.Play()
        End Sub

        ''' <summary>
        ''' 从暂停恢复播放。长时间暂停后音频设备可能已被引擎停止，需要先重启设备再播放。
        ''' </summary>
        Public Sub [Resume]()
            Try
                PlaybackDevice?.Start()
            Catch ex As Exception
                Logger.Warn(ex, "重启音频设备失败")
            End Try
            Player.Play()
        End Sub

        Public Sub Pause()
            Player.Pause()
        End Sub

        Public Sub [Stop]()
            Player.Stop()
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            Try
                Player.Dispose()
            Catch
            End Try
            Try
                PlaybackDevice.Dispose()
            Catch
            End Try
            Try
                AudioEngineInstance.Dispose()
            Catch
            End Try
        End Sub

    End Class

End Module
