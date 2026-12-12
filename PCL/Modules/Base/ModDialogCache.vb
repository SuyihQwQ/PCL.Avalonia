''' <summary>
''' 记住各个文件弹窗上次使用的目录，让弹窗下次打开时回到同一位置。
''' 原版由 WPF 的文件对话框自动完成，移植版改用门户/原生选择器后需要自己维护。
''' </summary>
Public Module ModDialogCache

    Private Const SettingKey As String = "CacheDialogDirectories"
    Private ReadOnly Cache As New Dictionary(Of String, String)
    Private ReadOnly CacheLock As New Object
    Private Loaded As Boolean

    ''' <summary>把记忆目录接到 <see cref="PCL.Compat.Dialogs"/> 上，在程序启动时调用一次。</summary>
    Public Sub Init()
        Try
            Dialogs.GetRememberedDirectory = AddressOf GetDirectory
            Dialogs.SetRememberedDirectory = AddressOf SetDirectory
        Catch ex As Exception
            Logger.Warn(ex, "初始化文件弹窗目录记忆失败")
        End Try
    End Sub

    ''' <summary>取某个弹窗上次使用的目录；没有记录时返回 Nothing。</summary>
    Public Function GetDirectory(Title As String) As String
        If String.IsNullOrWhiteSpace(Title) Then Return Nothing
        EnsureLoaded()
        SyncLock CacheLock
            Dim Folder As String = Nothing
            If Not Cache.TryGetValue(Title, Folder) Then Return Nothing
            '目录可能已经被删掉，这种情况当作没有记录
            Return If(DirectoryUtils.Exists(Folder), Folder, Nothing)
        End SyncLock
    End Function

    ''' <summary>记录某个弹窗这次使用的目录。</summary>
    Public Sub SetDirectory(Title As String, Folder As String)
        If String.IsNullOrWhiteSpace(Title) OrElse String.IsNullOrWhiteSpace(Folder) Then Return
        EnsureLoaded()
        SyncLock CacheLock
            If Cache.TryGetValue(Title, Folder) Then Return
            Cache(Title) = Folder
            '条目数不会很多，直接整体写回即可
            Dim Text As String = Cache.Select(Function(p) p.Key & "=" & p.Value).Join("|")
            Settings.SetSafe(SettingKey, Text)
        End SyncLock
    End Sub

    Private Sub EnsureLoaded()
        If Loaded Then Return
        SyncLock CacheLock
            If Loaded Then Return
            Loaded = True
            Try
                Dim Text As String = Settings.GetSafe(SettingKey)
                If String.IsNullOrWhiteSpace(Text) Then Return
                For Each Segment In Text.Split("|"c)
                    Dim Index As Integer = Segment.IndexOf("="c)
                    If Index <= 0 Then Continue For
                    Dim Key As String = Segment.Substring(0, Index)
                    Dim Value As String = Segment.Substring(Index + 1)
                    If Key <> "" AndAlso Value <> "" Then Cache(Key) = Value
                Next
            Catch ex As Exception
                Logger.Warn(ex, "读取文件弹窗目录记忆失败")
            End Try
        End SyncLock
    End Sub

End Module
