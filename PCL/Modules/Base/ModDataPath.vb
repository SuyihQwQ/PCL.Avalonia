Imports System.IO

''' <summary>
''' 数据目录模式。
''' </summary>
Public Enum DataMode
    ''' <summary>尚未决定（首次启动且没有便携目录时）。</summary>
    Undecided = 0
    ''' <summary>系统模式：数据存放在用户家目录。</summary>
    System = 1
    ''' <summary>便携模式：数据存放在可执行文件（或 AppImage / .app）旁边。</summary>
    Portable = 2
    ''' <summary>自定义模式：数据存放在用户指定的目录。</summary>
    Custom = 3
End Enum

''' <summary>
''' 决定“这一次运行的启动器把数据放在哪里”。
''' <para/>所有实例共用一份 <c>PathConfig.ini</c>（位于用户配置目录的 PCL.Avalonia 下），
''' 以可执行文件的完整路径为键，记录该实例使用系统模式、便携模式还是自定义目录。
''' </summary>
Public Module ModDataPath

    ''' <summary>
    ''' 所有实例共用的配置根目录（Windows 为 %APPDATA%，其他平台为 XDG 配置目录）。
    ''' </summary>
    Public ReadOnly Property SharedRoot As String
        Get
            Dim Root As String = ModPlatform.UserConfigHome
            If String.IsNullOrWhiteSpace(Root) Then Return PathUtils.AddSlashSuffix(Path.Combine(ModPlatform.HomePath, ".config"))
            Return PathUtils.AddSlashSuffix(Path.Combine(Root, "PCL.Avalonia"))
        End Get
    End Property

    ''' <summary>
    ''' 记录各实例数据目录模式的配置文件。
    ''' </summary>
    Public ReadOnly Property PathConfigFile As String
        Get
            Return Path.Combine(SharedRoot, "PathConfig.ini")
        End Get
    End Property

    ''' <summary>
    ''' 本次运行的可执行文件标识：优先 AppImage 文件，macOS 取 .app 包路径，其余取进程路径。
    ''' </summary>
    Public ReadOnly Property ExeIdentity As String
        Get
            Try
                Dim AppImage As String = Environment.GetEnvironmentVariable("APPIMAGE")
                If Not String.IsNullOrEmpty(AppImage) Then Return IO.Path.GetFullPath(AppImage)
                Dim ProcessPath As String = Environment.ProcessPath
                If String.IsNullOrWhiteSpace(ProcessPath) Then Return Paths.Base
                Dim Full As String = IO.Path.GetFullPath(ProcessPath)
                If OperatingSystem.IsMacOS() Then
                    'Contents/MacOS/xxx → 上退到 .app 包本身
                    Dim Current As String = Full
                    For i = 1 To 3
                        If Current.EndsWith(".app", StringComparison.OrdinalIgnoreCase) Then Return Current
                        Dim Parent As String = IO.Path.GetDirectoryName(Current)
                        If String.IsNullOrWhiteSpace(Parent) Then Exit For
                        Current = Parent
                    Next
                End If
                Return Full
            Catch ex As Exception
                Logger.Warn(ex, "获取可执行文件标识失败")
                Return Paths.Base
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 可执行文件旁边的基础目录（AppImage 为文件所在目录，macOS 为 .app 的父目录）。
    ''' </summary>
    Public ReadOnly Property ExeBasePath As String
        Get
            Try
                Dim AppImage As String = Environment.GetEnvironmentVariable("APPIMAGE")
                If Not String.IsNullOrEmpty(AppImage) Then
                    Dim Folder As String = IO.Path.GetDirectoryName(IO.Path.GetFullPath(AppImage))
                    If Not String.IsNullOrWhiteSpace(Folder) Then Return PathUtils.AddSlashSuffix(Folder)
                End If
                Dim Identity As String = ExeIdentity
                If OperatingSystem.IsMacOS() AndAlso Identity.EndsWith(".app", StringComparison.OrdinalIgnoreCase) Then
                    Dim Parent As String = IO.Path.GetDirectoryName(Identity)
                    If Not String.IsNullOrWhiteSpace(Parent) Then Return PathUtils.AddSlashSuffix(Parent)
                End If
                Dim FolderPath As String = IO.Path.GetDirectoryName(Identity)
                If String.IsNullOrWhiteSpace(FolderPath) Then Return Paths.Base
                Return PathUtils.AddSlashSuffix(FolderPath)
            Catch ex As Exception
                Logger.Warn(ex, "获取程序所在目录失败")
                Return Paths.Base
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 可执行文件旁边的数据文件夹（便携模式的目标）。
    ''' </summary>
    Public ReadOnly Property PortableDataPath As String
        Get
            Return PathUtils.AddSlashSuffix(Path.Combine(ExeBasePath, "PCL.Avalonia"))
        End Get
    End Property

    ''' <summary>
    ''' 系统模式的数据文件夹（用户家目录下）。
    ''' </summary>
    Public ReadOnly Property SystemDataPath As String
        Get
            Return PathUtils.AddSlashSuffix(Path.Combine(ModPlatform.HomePath, "PCL.Avalonia"))
        End Get
    End Property

#Region "PathConfig.ini"

    ''' <summary>
    ''' INI 键不能包含冒号，这里把可执行文件路径中的 % 与 : 做转义。
    ''' </summary>
    Private Function EncodeKey(PathName As String) As String
        Return PathName.Replace("%", "%25").Replace(":", "%3A")
    End Function

    Private Function DecodeKey(Key As String) As String
        Return Key.Replace("%3A", ":").Replace("%25", "%")
    End Function

    ''' <summary>
    ''' 读取本实例记录的模式与自定义目录。
    ''' </summary>
    Public Function ReadEntry() As (Mode As DataMode, CustomPath As String)
        Try
            Dim FileName As String = PathConfigFile
            If Not File.Exists(FileName) Then Return (DataMode.Undecided, Nothing)
            Dim Key As String = EncodeKey(ExeIdentity)
            For Each Line In File.ReadLines(FileName)
                Dim Trimmed = Line.Trim()
                If Trimmed = "" OrElse Trimmed.StartsWith("#") Then Continue For
                Dim Index As Integer = Trimmed.IndexOf(":"c)
                If Index <= 0 Then Continue For
                If Trimmed.Substring(0, Index) <> Key Then Continue For
                Dim Value As String = Trimmed.Substring(Index + 1)
                If Value.Equals("Portable", StringComparison.OrdinalIgnoreCase) Then Return (DataMode.Portable, Nothing)
                If Value.Equals("System", StringComparison.OrdinalIgnoreCase) Then Return (DataMode.System, Nothing)
                If Value.StartsWith("Custom:", StringComparison.OrdinalIgnoreCase) Then
                    Return (DataMode.Custom, Value.Substring("Custom:".Length))
                End If
                Return (DataMode.Undecided, Nothing)
            Next
            Return (DataMode.Undecided, Nothing)
        Catch ex As Exception
            Logger.Warn(ex, "读取数据目录配置失败")
            Return (DataMode.Undecided, Nothing)
        End Try
    End Function

    ''' <summary>
    ''' 读取 PathConfig.ini 中的全部记录（键为解码后的可执行文件路径）。
    ''' </summary>
    Public Function ReadAllEntries() As List(Of (ExePath As String, Mode As DataMode, CustomPath As String))
        Dim Result As New List(Of (ExePath As String, Mode As DataMode, CustomPath As String))
        Try
            Dim FileName As String = PathConfigFile
            If Not File.Exists(FileName) Then Return Result
            For Each Line In File.ReadLines(FileName)
                Dim Trimmed = Line.Trim()
                If Trimmed = "" OrElse Trimmed.StartsWith("#") Then Continue For
                Dim Index As Integer = Trimmed.IndexOf(":"c)
                If Index <= 0 Then Continue For
                Dim Key As String = Trimmed.Substring(0, Index)
                Dim Value As String = Trimmed.Substring(Index + 1)
                Dim Mode As DataMode = DataMode.Undecided
                Dim CustomPath As String = Nothing
                If Value.Equals("Portable", StringComparison.OrdinalIgnoreCase) Then
                    Mode = DataMode.Portable
                ElseIf Value.Equals("System", StringComparison.OrdinalIgnoreCase) Then
                    Mode = DataMode.System
                ElseIf Value.StartsWith("Custom:", StringComparison.OrdinalIgnoreCase) Then
                    Mode = DataMode.Custom
                    CustomPath = Value.Substring("Custom:".Length)
                End If
                If Mode = DataMode.Undecided Then Continue For
                Result.Add((If(Key = "*", "*", DecodeKey(Key)), Mode, CustomPath))
            Next
        Catch ex As Exception
            Logger.Warn(ex, "读取数据目录配置列表失败")
        End Try
        Return Result
    End Function

    ''' <summary>
    ''' 写入一条默认记录（键为 *），供找不到本实例记录时兜底。
    ''' </summary>
    Public Sub WriteDefaultEntry(Mode As DataMode, Optional CustomPath As String = Nothing)
        Try
            Dim FileName As String = PathConfigFile
            DirectoryUtils.Create(SharedRoot)
            Dim Lines As New List(Of String)
            If File.Exists(FileName) Then
                For Each Line In File.ReadLines(FileName)
                    Dim Trimmed = Line.Trim()
                    If Trimmed = "" OrElse Trimmed.StartsWith("#") Then Continue For
                    If Trimmed.StartsWith("*:", StringComparison.Ordinal) Then Continue For
                    Lines.Add(Line)
                Next
            End If
            Dim Value As String
            Select Case Mode
                Case DataMode.System : Value = "System"
                Case DataMode.Portable : Value = "Portable"
                Case DataMode.Custom : Value = "Custom:" & If(CustomPath, "")
                Case Else : Return
            End Select
            Lines.Add("*:" & Value)
            FileUtils.Write(FileName, String.Join(vbLf, Lines) & vbLf)
        Catch ex As Exception
            Logger.Warn(ex, "写入默认数据目录记录失败")
        End Try
    End Sub

    ''' <summary>
    ''' 写入本实例的数据目录模式（覆盖同一可执行文件的旧记录）。
    ''' </summary>
    Public Sub WriteEntry(Mode As DataMode, Optional CustomPath As String = Nothing)
        Try
            Dim FileName As String = PathConfigFile
            DirectoryUtils.Create(SharedRoot)
            Dim Lines As New List(Of String)
            Dim Key As String = EncodeKey(ExeIdentity)
            If File.Exists(FileName) Then
                For Each Line In File.ReadLines(FileName)
                    Dim Trimmed = Line.Trim()
                    If Trimmed = "" OrElse Trimmed.StartsWith("#") Then Continue For
                    Dim Index As Integer = Trimmed.IndexOf(":"c)
                    If Index > 0 AndAlso Trimmed.Substring(0, Index) = Key Then Continue For
                    Lines.Add(Line)
                Next
            End If
            Dim Value As String
            Select Case Mode
                Case DataMode.System : Value = "System"
                Case DataMode.Portable : Value = "Portable"
                Case DataMode.Custom : Value = "Custom:" & If(CustomPath, "")
                Case Else : Return
            End Select
            Lines.Add(Key & ":" & Value)
            FileUtils.Write(FileName, String.Join(vbLf, Lines) & vbLf)
            Logger.Info($"已记录数据目录模式：{Mode}{If(Mode = DataMode.Custom, "（" & CustomPath & "）", "")}")
        Catch ex As Exception
            Logger.Warn(ex, "写入数据目录配置失败")
        End Try
    End Sub

#End Region

#Region "解析"

    ''' <summary>
    ''' 目标目录是否可写（不存在时会尝试创建）。
    ''' </summary>
    Public Function IsWritable(Folder As String) As Boolean
        If String.IsNullOrWhiteSpace(Folder) Then Return False
        Try
            DirectoryUtils.Create(Folder)
            Dim TestFile As String = Path.Combine(Folder, $"PCLWriteTest{GetUuid()}.tmp")
            File.WriteAllText(TestFile, "test")
            File.Delete(TestFile)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, $"目录不可写：{Folder}")
            Return False
        End Try
    End Function

    ''' <summary>
    ''' 解析本次运行的数据基础目录。返回 Nothing 表示需要询问用户（首次启动且没有便携目录）。
    ''' </summary>
    Public Function ResolveBasePath() As String
        Dim Entry = ReadEntry()
        Select Case Entry.Mode
            Case DataMode.System
                Return ModPlatform.HomePath
            Case DataMode.Portable
                If IsWritable(ExeBasePath) Then Return ExeBasePath
                Logger.Warn($"便携模式的目标目录不可写，回退到系统模式：{ExeBasePath}")
                Return ModPlatform.HomePath
            Case DataMode.Custom
                If IsWritable(Entry.CustomPath) Then Return PathUtils.AddSlashSuffix(Entry.CustomPath)
                Logger.Warn($"自定义目录不可写，回退到系统模式：{Entry.CustomPath}")
                Return ModPlatform.HomePath
            Case Else
                '没有本实例的记录：程序旁边已有数据文件夹就视为便携模式
                If DirectoryUtils.Exists(PortableDataPath) Then
                    WriteEntry(DataMode.Portable)
                    Logger.Info("检测到程序旁已存在数据文件夹，使用便携模式")
                    Return ExeBasePath
                End If
                '同一目录下的其它实例已有记录时直接沿用（应对符号链接/版本化路径导致的路径变化）
                Dim Inherited = TryInheritFromSameDirectory()
                If Inherited IsNot Nothing Then Return Inherited
                '全局默认记录
                Dim DefaultEntry = ReadAllEntries().FirstOrDefault(Function(e) e.ExePath = "*")
                If DefaultEntry.Mode <> DataMode.Undecided Then
                    Dim DefaultPath = ApplyMode(DefaultEntry.Mode, DefaultEntry.CustomPath, WriteBack:=True)
                    If DefaultPath IsNot Nothing Then
                        Logger.Info($"沿用默认数据目录记录：{DefaultEntry.Mode}")
                        Return DefaultPath
                    End If
                End If
                '程序所在目录不可写时不可能便携，直接系统模式，不再询问用户
                If Not IsWritable(ExeBasePath) Then
                    WriteEntry(DataMode.System)
                    Logger.Info($"程序所在目录不可写（{ExeBasePath}），直接使用系统模式")
                    Return ModPlatform.HomePath
                End If
                Return Nothing
        End Select
    End Function

#End Region


    ''' <summary>
    ''' 按给定模式得到实际目录；不可写时返回 Nothing。WriteBack 为 True 时把该模式写成本实例记录。
    ''' </summary>
    Private Function ApplyMode(Mode As DataMode, CustomPath As String, Optional WriteBack As Boolean = False) As String
        Select Case Mode
            Case DataMode.System
                If WriteBack Then WriteEntry(DataMode.System)
                Return ModPlatform.HomePath
            Case DataMode.Portable
                If Not IsWritable(ExeBasePath) Then Return Nothing
                If WriteBack Then WriteEntry(DataMode.Portable)
                Return ExeBasePath
            Case DataMode.Custom
                If String.IsNullOrWhiteSpace(CustomPath) OrElse Not IsWritable(CustomPath) Then Return Nothing
                If WriteBack Then WriteEntry(DataMode.Custom, CustomPath)
                Return PathUtils.AddSlashSuffix(CustomPath)
            Case Else
                Return Nothing
        End Select
    End Function

    ''' <summary>
    ''' 找不到本实例记录时，尝试沿用同一目录下其它实例的记录（升级换文件名/符号链接场景）。
    ''' </summary>
    Private Function TryInheritFromSameDirectory() As String
        Try
            Dim Folder As String = ExeBasePath
            For Each Entry In ReadAllEntries()
                If Entry.ExePath = "*" Then Continue For
                Dim EntryFolder As String
                Try
                    EntryFolder = PathUtils.AddSlashSuffix(IO.Path.GetDirectoryName(Entry.ExePath))
                Catch
                    Continue For
                End Try
                If Not String.Equals(EntryFolder, Folder, StringComparison.Ordinal) Then Continue For
                Dim Resolved = ApplyMode(Entry.Mode, Entry.CustomPath, WriteBack:=True)
                If Resolved IsNot Nothing Then
                    Logger.Info($"沿用同目录下其它实例的数据目录记录：{Entry.ExePath} → {Entry.Mode}")
                    Return Resolved
                End If
            Next
        Catch ex As Exception
            Logger.Warn(ex, "沿用同目录数据目录记录失败")
        End Try
        Return Nothing
    End Function

End Module
