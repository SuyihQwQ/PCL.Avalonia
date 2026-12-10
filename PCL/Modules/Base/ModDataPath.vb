Imports System.IO

''' <summary>
''' 数据目录模式。
''' </summary>
Public Enum DataMode
    ''' <summary>尚未记录。</summary>
    Undecided = 0
    ''' <summary>全局：数据放在用户家目录，所有实例共用。</summary>
    GlobalMode = 1
    ''' <summary>单实例：数据放在启动器所在文件夹旁，随程序一起携带。</summary>
    SingleInstance = 2
    ''' <summary>自定义：数据放在指定目录。</summary>
    Custom = 3
End Enum

''' <summary>
''' 决定这一次运行的启动器把数据放在哪里。
''' <para/>所有实例共用一份 <c>ConfigPath.ini</c>（位于用户配置目录的 PCL.Avalonia 下），
''' 以启动器所在文件夹为键，记录该实例使用全局、单实例还是自定义目录。
''' 启动时不会询问用户：能写程序目录就用单实例，否则用全局并记录，全部失败则报错。
''' </summary>
Public Module ModDataPath

    ''' <summary>
    ''' 所有实例共用的配置根目录（Windows 为 %APPDATA%，其他平台为 XDG 配置目录）。
    ''' </summary>
    Public ReadOnly Property SharedRoot As String
        Get
            '测试会设置 WorkingDirectoryOverride，此时共享配置也要落到临时目录，
            '否则用例会读写真实的用户配置（账号、ConfigPath 等）
            If Not String.IsNullOrWhiteSpace(ModBase.WorkingDirectoryOverride) Then
                Return PathUtils.AddSlashSuffix(Path.Combine(ModBase.WorkingDirectoryOverride, "Config", "PCL.Avalonia"))
            End If
            Dim Root As String = ModPlatform.UserConfigHome
            If String.IsNullOrWhiteSpace(Root) Then Return PathUtils.AddSlashSuffix(Path.Combine(ModPlatform.HomePath, ".config"))
            Return PathUtils.AddSlashSuffix(Path.Combine(Root, "PCL.Avalonia"))
        End Get
    End Property

    ''' <summary>
    ''' 记录各实例数据目录模式的配置文件。
    ''' </summary>
    Public ReadOnly Property ConfigPathFile As String
        Get
            Return Path.Combine(SharedRoot, "ConfigPath.ini")
        End Get
    End Property

    ''' <summary>
    ''' 旧文件名，仅用于读取并迁移。
    ''' </summary>
    Private ReadOnly Property LegacyConfigPathFile As String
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
                Dim AppImage As String = ResolveAppImagePath()
                If Not String.IsNullOrEmpty(AppImage) Then Return AppImage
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
    ''' 当前运行的可执行文件是否来自 AppImage 的临时挂载，若是则返回 AppImage 文件本身。
    ''' 少数启动方式（如桌面环境的文件管理器）不会设置 APPIMAGE 环境变量，
    ''' 此时 ProcessPath 指向只读挂载目录，需要从 /proc/self/mountinfo 反查。
    ''' </summary>
    Private Function ResolveAppImagePath() As String
        Try
            Dim FromEnv As String = Environment.GetEnvironmentVariable("APPIMAGE")
            If Not String.IsNullOrWhiteSpace(FromEnv) AndAlso IO.File.Exists(FromEnv) Then Return IO.Path.GetFullPath(FromEnv)
            Dim ProcessPath As String = Environment.ProcessPath
            If String.IsNullOrWhiteSpace(ProcessPath) OrElse Not IO.File.Exists("/proc/self/mountinfo") Then Return ""
            For Each Line In IO.File.ReadLines("/proc/self/mountinfo")
                Dim Separator As Integer = Line.IndexOf(" - ", StringComparison.Ordinal)
                If Separator < 0 Then Continue For
                Dim Before As String() = Line.Substring(0, Separator).Split(" "c)
                If Before.Length < 5 Then Continue For
                Dim MountPoint As String = Before(4).Replace("\040", " ")
                If Not ProcessPath.StartsWith(MountPoint.TrimEnd(New Char() {"/"c}) & "/", StringComparison.Ordinal) Then Continue For
                Dim After As String() = Line.Substring(Separator + 3).Split(" "c)
                If After.Length < 3 Then Continue For
                If Not After(0).StartsWith("fuse", StringComparison.OrdinalIgnoreCase) Then Continue For
                Dim Source As String = After(1).Replace("\040", " ")
                If Source.EndsWith(".AppImage", StringComparison.OrdinalIgnoreCase) AndAlso IO.File.Exists(Source) Then
                    Logger.Info($"从挂载信息推断 AppImage 路径：{Source}")
                    Return IO.Path.GetFullPath(Source)
                End If
            Next
            Return ""
        Catch ex As Exception
            Logger.Warn(ex, "推断 AppImage 路径失败")
            Return ""
        End Try
    End Function

    ''' <summary>
    ''' 当前 AppImage 文件的完整路径；不是 AppImage 运行时为空。
    ''' </summary>
    Public ReadOnly Property AppImagePath As String
        Get
            Return ResolveAppImagePath()
        End Get
    End Property

    ''' <summary>
    ''' 记录用的键：启动器所在的文件夹（不含末尾分隔符）。
    ''' 用文件夹而不是可执行文件路径，升级替换可执行文件后仍然沿用同一条记录。
    ''' </summary>
    Public ReadOnly Property EntryKey As String
        Get
            Try
                Return ExeBasePath.TrimEnd(IO.Path.DirectorySeparatorChar, IO.Path.AltDirectorySeparatorChar)
            Catch
                Return ExeBasePath
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 可执行文件旁边的基础目录（AppImage 为文件所在目录，macOS 为 .app 的父目录）。
    ''' </summary>
    Public ReadOnly Property ExeBasePath As String
        Get
            Try
                'dotnet run 调试时进程是 dotnet，数据目录改为构建输出目录，避免写进全局配置
                Dim ProcessName As String = IO.Path.GetFileNameWithoutExtension(Environment.ProcessPath)
                If String.Equals(ProcessName, "dotnet", StringComparison.OrdinalIgnoreCase) Then
                    Return PathUtils.AddSlashSuffix(AppContext.BaseDirectory)
                End If
                Dim AppImage As String = ResolveAppImagePath()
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
    ''' 启动器所在文件夹旁的数据文件夹（单实例模式的目标）。
    ''' </summary>
    Public ReadOnly Property PortableDataPath As String
        Get
            Return PathUtils.AddSlashSuffix(Path.Combine(ExeBasePath, "PCL.Avalonia"))
        End Get
    End Property

    ''' <summary>
    ''' 全局模式的数据文件夹（用户家目录下）。
    ''' </summary>
    Public ReadOnly Property SystemDataPath As String
        Get
            Return PathUtils.AddSlashSuffix(Path.Combine(ModPlatform.HomePath, "PCL.Avalonia"))
        End Get
    End Property

    ''' <summary>
    ''' 单实例模式是否可用（启动器所在目录可写）。
    ''' </summary>
    Public ReadOnly Property SingleInstanceAvailable As Boolean
        Get
            Return IsWritable(ExeBasePath)
        End Get
    End Property

#Region "ConfigPath.ini"

    ''' <summary>
    ''' INI 键不能包含冒号，这里把路径中的 % 与 : 做转义。
    ''' </summary>
    Private Function EncodeKey(PathName As String) As String
        Return PathName.Replace("%", "%25").Replace(":", "%3A")
    End Function

    Private Function DecodeKey(Key As String) As String
        Return Key.Replace("%3A", ":").Replace("%25", "%")
    End Function

    Private Function ParseValue(Value As String) As (Mode As DataMode, CustomPath As String)
        '兼容旧记录名（System / Portable）
        If Value.Equals("Global", StringComparison.OrdinalIgnoreCase) OrElse Value.Equals("System", StringComparison.OrdinalIgnoreCase) Then
            Return (DataMode.GlobalMode, Nothing)
        End If
        If Value.Equals("SingleInstance", StringComparison.OrdinalIgnoreCase) OrElse Value.Equals("Portable", StringComparison.OrdinalIgnoreCase) Then
            Return (DataMode.SingleInstance, Nothing)
        End If
        If Value.StartsWith("Custom:", StringComparison.OrdinalIgnoreCase) Then
            Return (DataMode.Custom, Value.Substring("Custom:".Length))
        End If
        Return (DataMode.Undecided, Nothing)
    End Function

    ''' <summary>
    ''' 读取本实例记录的模式与自定义目录。
    ''' </summary>
    Public Function ReadEntry() As (Mode As DataMode, CustomPath As String)
        Try
            Dim FileName As String = ConfigPathFile
            If Not File.Exists(FileName) Then
                '旧文件名存在时读旧的，下次写入会自动生成新文件
                If Not File.Exists(LegacyConfigPathFile) Then Return (DataMode.Undecided, Nothing)
                FileName = LegacyConfigPathFile
            End If
            Dim Key As String = EncodeKey(EntryKey)
            For Each Line In File.ReadLines(FileName)
                Dim Trimmed = Line.Trim()
                If Trimmed = "" OrElse Trimmed.StartsWith("#") Then Continue For
                Dim Index As Integer = Trimmed.IndexOf(":"c)
                If Index <= 0 Then Continue For
                If Trimmed.Substring(0, Index) <> Key Then Continue For
                Return ParseValue(Trimmed.Substring(Index + 1))
            Next
            Return (DataMode.Undecided, Nothing)
        Catch ex As Exception
            Logger.Warn(ex, "读取数据目录配置失败")
            Return (DataMode.Undecided, Nothing)
        End Try
    End Function

    ''' <summary>
    ''' 写入本实例的数据目录模式（覆盖同一文件夹的旧记录）。
    ''' </summary>
    Public Sub WriteEntry(Mode As DataMode, Optional CustomPath As String = Nothing)
        Try
            'AppImage 的临时挂载目录每次启动都不同：不要按它记录，避免配置文件里堆积无效条目
            If IsEphemeralPath(EntryKey) Then
                Logger.Info($"跳过临时挂载路径的数据目录记录：{EntryKey}（{Mode}）")
                Return
            End If
            Dim FileName As String = ConfigPathFile
            DirectoryUtils.Create(SharedRoot)
            Dim Lines As New List(Of String)
            Dim Key As String = EncodeKey(EntryKey)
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
                Case DataMode.GlobalMode : Value = "Global"
                Case DataMode.SingleInstance : Value = "SingleInstance"
                Case DataMode.Custom : Value = "Custom:" & If(CustomPath, "")
                Case Else : Return
            End Select
            Lines.Add(Key & ":" & Value)
            FileUtils.Write(FileName, String.Join(vbLf, Lines) & vbLf)
            Logger.Info($"已记录数据目录模式：{Mode}{If(Mode = DataMode.Custom, " -> " & CustomPath, "")}（键：{EntryKey}）")
        Catch ex As Exception
            Logger.Warn(ex, "写入数据目录配置失败")
        End Try
    End Sub

#End Region

    ''' <summary>路径是否是 AppImage 之类的临时挂载目录。</summary>
    Friend Function IsEphemeralPath(Value As String) As Boolean
        If String.IsNullOrWhiteSpace(Value) Then Return False
        Return Value.Contains("/.mount_", StringComparison.Ordinal) OrElse
               Value.Contains("\.mount_", StringComparison.Ordinal)
    End Function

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
    ''' 解析本次运行的数据基础目录，返回 Nothing 表示全局与单实例都不可用（调用方应提示用户）。
    ''' <para/>顺序：ConfigPath 记录 → 全局/自定义直接使用；单实例检查可写；
    ''' 没有记录时先试程序目录，可写就用单实例，不可写就用全局并记录。
    ''' </summary>
    Public Function ResolveBasePath() As String
        Dim Entry = ReadEntry()
        Select Case Entry.Mode
            Case DataMode.GlobalMode
                If IsWritable(ModPlatform.HomePath) Then Return ModPlatform.HomePath
                Return Nothing
            Case DataMode.Custom
                If IsWritable(Entry.CustomPath) Then Return PathUtils.AddSlashSuffix(Entry.CustomPath)
                '只对本次运行生效，保留用户的记录，避免临时不可用被永久改写成全局模式
                Logger.Warn($"自定义目录不可写，本次回退到全局模式：{Entry.CustomPath}")
                If IsWritable(ModPlatform.HomePath) Then Return ModPlatform.HomePath
                Return Nothing
            Case DataMode.SingleInstance
                If IsWritable(ExeBasePath) Then Return ExeBasePath
                '同上：回退不改写记录
                Logger.Warn($"启动器所在目录不可写，本次回退到全局模式：{ExeBasePath}")
                If IsWritable(ModPlatform.HomePath) Then Return ModPlatform.HomePath
                Return Nothing
            Case Else
                '没有记录：先试程序目录（单实例），不可写则用全局并记录
                If IsWritable(ExeBasePath) Then
                    WriteEntry(DataMode.SingleInstance)
                    Logger.Info($"启动器所在目录可写，使用单实例模式：{ExeBasePath}")
                    Return ExeBasePath
                End If
                If IsWritable(ModPlatform.HomePath) Then
                    WriteEntry(DataMode.GlobalMode)
                    Logger.Info("启动器所在目录不可写，使用全局模式")
                    Return ModPlatform.HomePath
                End If
                Return Nothing
        End Select
    End Function

#End Region

End Module
