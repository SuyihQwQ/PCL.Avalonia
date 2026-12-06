Imports System.Text.Json.Nodes

''' <summary>
''' 启动器公告与更新检查：从可配置的公告源拉取公告列表与最新版本号。
''' 公告源默认留空（不拉取），需要在“设置 → 系统 → 启动器公告源”里填写自己的地址。
''' </summary>
Public Module ModNotice

    ''' <summary>一条公告。</summary>
    Public Class NoticeItem
        Public Property Id As String = ""
        Public Property Title As String = ""
        Public Property Content As String = ""
        ''' <summary>0 普通，1 重要，2 警告。</summary>
        Public Property Level As Integer = 0
        Public Property Time As String = ""
    End Class

    ''' <summary>拉取到的公告数据。</summary>
    Public Class NoticeData
        Public Property ReleaseCode As Integer = -1
        Public Property SnapshotCode As Integer = -1
        Public Property Items As New List(Of NoticeItem)
        Public Property FetchedAt As DateTime = DateTime.MinValue
    End Class

    Private _Current As NoticeData = Nothing
    Private _LoadRunning As Boolean = False
    Private ReadOnly CacheFile As String = Path.Combine(PathTemp, "Cache", "Notice.cfg")

    ''' <summary>当前已加载的公告数据，可能为 Nothing。</summary>
    Public ReadOnly Property CurrentNotice As NoticeData
        Get
            Return _Current
        End Get
    End Property

    ''' <summary>公告源地址；为空表示不启用公告。</summary>
    Public ReadOnly Property NoticeUrl As String
        Get
            Return PCLBuildSecrets.InjectedNoticeUrl.Trim()
        End Get
    End Property

    ''' <summary>公告是否启用。</summary>
    Public ReadOnly Property IsNoticeEnabled As Boolean
        Get
            Return NoticeUrl <> ""
        End Get
    End Property

    ''' <summary>
    ''' 按“启动器公告”设置过滤后的公告列表（0 全部，1 仅重要，2 关闭）。
    ''' </summary>
    Public Function GetVisibleNotices() As List(Of NoticeItem)
        Dim Result As New List(Of NoticeItem)
        If _Current Is Nothing Then Return Result
        Select Case Settings.Get(Of Integer)("HintNotice")
            Case 2
                Return Result
            Case 1
                Return _Current.Items.Where(Function(i) i.Level >= 1).ToList()
            Case Else
                Return _Current.Items.ToList()
        End Select
    End Function

    ''' <summary>
    ''' 启动器是否已是最新版本。返回 Nothing 表示没有可用的版本信息。
    ''' </summary>
    Public Function IsLauncherNewest() As Boolean?
        Try
            Dim Data = EnsureNoticeCache()
            If Data Is Nothing Then Return Nothing
            Dim Target As Integer = If(BuildType = BuildTypes.Release, Data.ReleaseCode, Data.SnapshotCode)
            If Target < 0 Then Return Nothing
            Return Target <= VersionCode
        Catch ex As Exception
            Logger.Warn(ex, "确认启动器更新失败")
            Return Nothing
        End Try
    End Function

    Private _DialogShown As Boolean

    ''' <summary>
    ''' 在启动时用弹窗显示公告（与原版一致），每次运行只弹一次。
    ''' </summary>
    Public Sub ShowNoticeDialog(Optional Force As Boolean = False, Optional Items As List(Of NoticeItem) = Nothing)
        If _DialogShown AndAlso Not Force Then Return
        If Items Is Nothing Then Items = GetVisibleNotices()
        If Items.Count = 0 Then Return
        _DialogShown = True
        RunInUi(
        Sub()
            For Each Entry In Items
                Try
                    '弹窗标题用公告标题；消息框本身已带分隔线，正文不要再画一条
                    MyMsgBox(Entry.Content, Entry.Title, "确定")
                Catch ex As Exception
                    Logger.Warn(ex, "显示启动器公告弹窗失败")
                End Try
            Next
        End Sub)
    End Sub

    ''' <summary>
    ''' 只在首次启动（同意用户协议后）显示一次公告弹窗。
    ''' </summary>
    Public Sub ShowNoticeDialogOnce()
        Try
            '没有注入公告地址时完全禁用公告（也不读缓存）
            If Not IsNoticeEnabled Then Return
            '启动时的刷新是异步的，这里等一下，否则新公告会因为还没拉下来而永远不显示
            WaitForRefresh(15000)
            Dim Shown As String = Settings.Get(Of String)("NoticeShownIds")
            Dim ShownSet As New HashSet(Of String)(Shown.Split("|"c, StringSplitOptions.RemoveEmptyEntries))
            Dim NewItems = GetVisibleNotices().Where(Function(n) n.Id = "" OrElse Not ShownSet.Contains(n.Id)).ToList()
            If NewItems.Count = 0 Then Return
            ShowNoticeDialog(Force:=True, Items:=NewItems)
            For Each Entry In NewItems
                If Entry.Id <> "" Then ShownSet.Add(Entry.Id)
            Next
            Settings.Set("NoticeShownIds", String.Join("|", ShownSet))
        Catch ex As Exception
            Logger.Warn(ex, "显示启动器公告失败")
        End Try
    End Sub

    ''' <summary>等待正在进行的公告刷新结束，调用方应在后台线程。</summary>
    Private Sub WaitForRefresh(TimeoutMs As Integer)
        Try
            Dim Start As Long = Environment.TickCount64
            Do While _LoadRunning
                If Environment.TickCount64 - Start > TimeoutMs Then Exit Do
                Thread.Sleep(50)
            Loop
        Catch ex As Exception
            Logger.Warn(ex, "等待公告刷新失败")
        End Try
    End Sub

    ''' <summary>从缓存读取公告（启动早期使用，不发起网络请求）。</summary>
    Public Function EnsureNoticeCache() As NoticeData
        If _Current IsNot Nothing Then Return _Current
        Try
            If Not FileUtils.Exists(CacheFile) Then Return Nothing
            Dim Raw As String = FileUtils.ReadAsString(CacheFile)
            _Current = Parse(Raw)
            Return _Current
        Catch ex As Exception
            Logger.Warn(ex, "读取公告缓存失败")
            Return Nothing
        End Try
    End Function

    ''' <summary>异步刷新公告，完成后在 UI 线程回调。</summary>
    Public Sub RefreshNotice(Optional OnFinished As Action = Nothing)
        If Not IsNoticeEnabled OrElse _LoadRunning Then Return
        _LoadRunning = True
        RunInNewThread(
        Sub()
            Try
                Dim Raw As String = NetRequestByClientRetry(NoticeUrl, RequireJson:=False, Category:=NetRequestCategory.Other)
                Dim Data = Parse(Raw)
                If Data IsNot Nothing Then
                    DirectoryUtils.Create(Path.GetDirectoryName(CacheFile))
                    FileUtils.Write(CacheFile, Raw)
                    _Current = Data
                End If
            Catch ex As Exception
                Logger.Warn(ex, "拉取启动器公告失败，将使用缓存")
                EnsureNoticeCache()
            Finally
                _LoadRunning = False
                If OnFinished IsNot Nothing Then RunInUi(OnFinished)
            End Try
        End Sub, "Notice Fetch")
    End Sub

    ''' <summary>
    ''' 解析公告源内容。支持两种格式：
    ''' 1. JSON：{"release":120,"snapshot":130,"notices":[{"title":..,"content":..,"level":0}]}
    ''' 2. 兼容原版 Notice.cfg 的 “x|快照版本码|正式版本码”
    ''' </summary>
    Private Function Parse(Raw As String) As NoticeData
        If String.IsNullOrWhiteSpace(Raw) Then Return Nothing
        Dim Text As String = Raw.Trim()
        If Text.StartsWith("{") Then
            Dim Root = JsonNode.Parse(Text)
            Dim Data As New NoticeData With {.FetchedAt = DateTime.Now}
            Data.ReleaseCode = If(Root("release") Is Nothing, -1, CInt(Root("release")))
            Data.SnapshotCode = If(Root("snapshot") Is Nothing, -1, CInt(Root("snapshot")))
            Dim Arr = Root("notices")
            If Arr IsNot Nothing AndAlso TypeOf Arr Is JsonArray Then
                For Each Node In Arr.AsArray()
                    Data.Items.Add(New NoticeItem With {
                        .Id = If(Node("id") Is Nothing, "", Node("id").ToString()),
                        .Title = If(Node("title") Is Nothing, "", Node("title").ToString()),
                        .Content = If(Node("content") Is Nothing, "", Node("content").ToString()),
                        .Level = If(Node("level") Is Nothing, 0, CInt(Node("level"))),
                        .Time = If(Node("time") Is Nothing, "", Node("time").ToString())})
                Next
            End If
            Return Data
        End If
        '兼容旧格式
        Dim Parts As String() = Text.Split("|"c)
        If Parts.Length < 3 Then Return Nothing
        Return New NoticeData With {
            .SnapshotCode = CInt(Val(Parts(1))),
            .ReleaseCode = CInt(Val(Parts(2))),
            .FetchedAt = DateTime.Now}
    End Function

End Module
