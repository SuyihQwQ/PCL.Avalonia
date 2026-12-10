''' <summary>
''' 启动器自身的更新：查询 GitHub Release、按平台/架构选择产物、下载并替换文件后重启。
''' </summary>
Public Module ModLauncherUpdate

    ''' <summary>更新来源仓库。</summary>
    Private Const Repo As String = "SuyihQwQ/PCL.Avalonia"

    ''' <summary>更新方式。</summary>
    Public Enum UpdateModes
        Auto = 0
        Manual = 1
        None = 2
    End Enum

    ''' <summary>更新通道。</summary>
    Public Enum UpdateChannels
        Stable = 0
        Snapshot = 1
    End Enum

    Public Class UpdateInfo
        Public Property Version As String
        Public Property Tag As String
        Public Property Notes As String
        Public Property AssetName As String
        Public Property AssetUrl As String
    End Class

    ''' <summary>测试用替身：设置后不再访问网络。</summary>
    Public Property CheckOverride As Func(Of UpdateInfo) = Nothing

    Private ReadOnly Property Mode As Integer
        Get
            Try
                Return Settings.Get(Of Integer)("LauncherUpdateMode")
            Catch
                Return UpdateModes.Manual
            End Try
        End Get
    End Property

    Private ReadOnly Property Channel As Integer
        Get
            Try
                Return Settings.Get(Of Integer)("LauncherUpdateChannel")
            Catch
                Return UpdateChannels.Stable
            End Try
        End Get
    End Property

    ''' <summary>查询 GitHub 上是否有比当前更新的版本；没有则返回 Nothing。</summary>
    Public Function Check() As UpdateInfo
        If CheckOverride IsNot Nothing Then Return CheckOverride.Invoke()
        Try
            Dim Raw As String = NetRequestByLoader(
                $"https://api.github.com/repos/{Repo}/releases?per_page=20", 20000, IsJson:=True, SimulateBrowserHeaders:=True)
            If String.IsNullOrWhiteSpace(Raw) Then Return Nothing
            Dim Json As Newtonsoft.Json.Linq.JArray = Newtonsoft.Json.Linq.JArray.Parse(Raw)
            For Each Release As Newtonsoft.Json.Linq.JObject In Json
                Dim IsPre As Boolean = Release("prerelease")?.ToObject(Of Boolean)()
                '通道匹配：Stable 只看正式版，Snapshot 两者都接受
                If Channel = UpdateChannels.Stable AndAlso IsPre Then Continue For
                Dim Tag As String = Release("tag_name")?.ToString()
                If String.IsNullOrWhiteSpace(Tag) Then Continue For
                Dim Version As String = ParseTagVersion(Tag)
                If String.IsNullOrWhiteSpace(Version) OrElse Not IsNewer(Version) Then Continue For
                '跳过指定版本
                If Settings.Get(Of String)("LauncherUpdateSkipVersion") = Version Then Continue For
                Dim Asset = PickAsset(Release("assets"), Version)
                If Asset Is Nothing Then Continue For
                Dim Info As New UpdateInfo With {
                    .Version = Version,
                    .Tag = Tag,
                    .Notes = Release("body")?.ToString(),
                    .AssetName = Asset.Item1,
                    .AssetUrl = Asset.Item2}
                Return Info
            Next
            Return Nothing
        Catch ex As Exception
            Logger.Warn(ex, "检查启动器更新失败")
            Return Nothing
        End Try
    End Function

    Private Function ParseTagVersion(Tag As String) As String
        Dim Text As String = Tag.TrimStart("v"c, "V"c)
        Dim Dash As Integer = Text.IndexOf("-"c)
        Return If(Dash > 0, Text.Substring(0, Dash), Text)
    End Function

    ''' <summary>版本号形如 14.3.1，逐段比较。</summary>
    Private Function IsNewer(Version As String) As Boolean
        Try
            Dim Remote = Version.Split("."c).Select(Function(v) CInt(If(Integer.TryParse(v, Nothing), v, "0"))).ToArray()
            Dim Local = ModBase.VersionBaseName.Split("."c).Select(Function(v) CInt(If(Integer.TryParse(v, Nothing), v, "0"))).ToArray()
            For i = 0 To Math.Max(Remote.Length, Local.Length) - 1
                Dim R As Integer = If(i < Remote.Length, Remote(i), 0)
                Dim L As Integer = If(i < Local.Length, Local(i), 0)
                If R > L Then Return True
                If R < L Then Return False
            Next
            Return False
        Catch
            Return False
        End Try
    End Function

    ''' <summary>按当前平台与架构挑选产物，返回（文件名, 下载地址）。</summary>
    Private Function PickAsset(Assets As Newtonsoft.Json.Linq.JArray, Version As String) As Tuple(Of String, String)
        If Assets Is Nothing Then Return Nothing
        Dim OsName As String = If(ModPlatform.IsWindows, "win", If(ModPlatform.IsMacOS, "macos", "linux"))
        Dim Arch As String = If(Runtime.InteropServices.RuntimeInformation.ProcessArchitecture =
                                Runtime.InteropServices.Architecture.Arm64, "arm64", "amd64")
        Dim Preferred As String() =
            If(ModPlatform.IsWindows, {".zip"},
               If(ModPlatform.IsMacOS, {".app.zip"}, {".AppImage", ".zip"}))
        For Each Ext In Preferred
            For Each Asset As Newtonsoft.Json.Linq.JObject In Assets
                Dim Name As String = Asset("name")?.ToString()
                If String.IsNullOrWhiteSpace(Name) Then Continue For
                '新命名不带版本号（PCL.Avalonia-linux-amd64.AppImage），旧命名带版本号，两者都要兼容
                Dim Matched As Boolean = Name.Contains($"-{OsName}-{Arch}-") OrElse
                    Name.Contains($"-{OsName}-{Arch}.")
                If Not Matched Then Continue For
                If Not Name.EndsWith(Ext, StringComparison.OrdinalIgnoreCase) Then Continue For
                Return Tuple.Create(Name, Asset("browser_download_url")?.ToString())
            Next
        Next
        Return Nothing
    End Function

    ''' <summary>启动器所在目录是否可写，决定能否自动更新。</summary>
    Public ReadOnly Property CanSelfUpdate As Boolean
        Get
            Try
                'AppContext.BaseDirectory 在 AppImage 下指向只读的临时挂载目录，要用真实安装位置
                Return ModDataPath.IsWritable(ModDataPath.ExeBasePath)
            Catch
                Return False
            End Try
        End Get
    End Property

    ''' <summary>
    ''' 每次启动检查目录权限变化。变为只读时把自动更新降级为手动更新，恢复可写时提示可以重新开启。
    ''' </summary>
    Public Sub SyncWritableState()
        Try
            Dim Now As String = If(CanSelfUpdate, "1", "0")
            Dim Last As String = Settings.Get(Of String)("LauncherUpdateWritableState")
            If Last = Now Then Return
            Settings.Set("LauncherUpdateWritableState", Now)
            If Now = "0" Then
                If Mode = UpdateModes.Auto Then
                    Settings.Set("LauncherUpdateMode", UpdateModes.Manual)
                    Hint("启动器所在目录变为不可写，自动更新已切换为手动更新。", HintType.Blue)
                Else
                    Hint("启动器所在目录不可写，无法自动更新，请通过包管理器或自行编译更新。", HintType.Blue)
                End If
            ElseIf Last = "0" Then
                Hint("启动器所在目录已可写，可以在 设置 → 其他 → 启动器更新 中重新开启自动更新。", HintType.Green)
            End If
            Logger.Info($"启动器目录可写状态变化：{Last} → {Now}")
        Catch ex As Exception
            Logger.Warn(ex, "同步启动器目录可写状态失败")
        End Try
    End Sub

    Public Sub CheckOnStartup()
        Try
            SyncWritableState()
            If Mode = UpdateModes.None Then Return
            Dim Info As UpdateInfo = Nothing
            RunInThread(
                Sub()
                    Info = Check()
                    If Info Is Nothing Then Return
                    RunInUi(Sub() OnUpdateFound(Info))
                End Sub)
        Catch ex As Exception
            Logger.Warn(ex, "启动时检查更新失败")
        End Try
    End Sub

    ''' <summary>显示更新弹窗，手动检查与启动检查共用。</summary>
    Public Sub ShowUpdateDialog(Info As UpdateInfo)
        OnUpdateFound(Info)
    End Sub

    Private Sub OnUpdateFound(Info As UpdateInfo)
        Try
            If Mode = UpdateModes.Auto Then
                Hint($"{Lang("LangUpdateAutoStart")}：{Info.Version}", HintType.Blue)
                StartDownload(Info)
                Return
            End If
            '手动模式：弹窗
            Dim Content As String =
                $"{Lang("LangUpdateVersionLabel")}{Info.Tag}" & vbCrLf & vbCrLf &
                Lang("LangUpdateContentLabel") & vbCrLf &
                If(String.IsNullOrWhiteSpace(Info.Notes), "—", Info.Notes.Trim()) & vbCrLf & vbCrLf &
                Lang("LangUpdateHintDisable")
            Dim CanApply As Boolean = ModDataPath.IsWritable(ModDataPath.ExeBasePath)
            If Not CanApply Then
                MyMsgBox(Content & vbCrLf & vbCrLf & Lang("LangUpdateReadOnlyHint"), Lang("LangUpdateFoundTitle"),
                    Lang("LangUpdateBtnAck"))
                Return
            End If
            Dim Choice As Integer = MyMsgBox(Content, Lang("LangUpdateFoundTitle"),
                Lang("LangUpdateBtnUpdate"), Lang("LangUpdateBtnIgnore"), Lang("LangUpdateBtnSkipVersion"))
            Select Case Choice
                Case 1
                    StartDownload(Info)
                Case 3
                    Settings.Set("LauncherUpdateSkipVersion", Info.Version)
            End Select
        Catch ex As Exception
            Logger.Warn(ex, "处理启动器更新提示失败")
        End Try
    End Sub

    ''' <summary>下载更新包，完成后触发替换与重启。</summary>
    Public Sub StartDownload(Info As UpdateInfo)
        Try
            If Not CanSelfUpdate Then
                Hint("启动器所在目录不可写，无法自动更新，请通过包管理器或自行编译更新。", HintType.Red)
                Return
            End If
            Dim Folder As String = PathUtils.AddSlashSuffix(IO.Path.Combine(PathTemp, "Update"))
            DirectoryUtils.Create(Folder)
            Dim Target As String = IO.Path.Combine(Folder, Info.AssetName)
            Dim Loader As New LoaderDownload($"下载 {Info.AssetName}", {New NetFile(ModGhProxy.Apply(Info.AssetUrl), Target)}) With {
                .OnStateChanged = Sub(L As LoaderBase)
                                       If L.State = LoadState.Finished Then RunInUi(Sub() ApplyUpdate(Target, Info))
                                   End Sub}
            Loader.Start()
            LoaderTaskbar.Add(Loader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            FrmMain.BtnExtraDownload.Ribble()
        Catch ex As Exception
            Logger.Error(ex, "启动器更新下载失败")
            Hint($"启动器更新下载失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    ''' <summary>替换文件并重启。Windows/macOS 交给外部脚本，Linux 直接替换。</summary>
    Private Sub ApplyUpdate(File As String, Info As UpdateInfo)
        Try
            Hint("更新已下载完成，正在重启以完成更新……", HintType.Green)
            If ModPlatform.IsLinux Then
                Dim AppImage As String = ModDataPath.AppImagePath
                If String.IsNullOrWhiteSpace(AppImage) Then
                    Hint("当前不是 AppImage 运行方式，请手动替换更新包。", HintType.Red)
                    Return
                End If
                '先复制到同目录临时文件，再改名替换，避免直接覆盖正在运行的 AppImage
                Dim TempTarget As String = AppImage & ".new"
                IO.File.Copy(File, TempTarget, True)
                IO.File.Move(TempTarget, AppImage, True)
                RunInThread(
                    Sub()
                        Try
                            IO.File.SetUnixFileMode(AppImage, IO.UnixFileMode.UserRead Or IO.UnixFileMode.UserWrite Or
                                                              IO.UnixFileMode.UserExecute Or IO.UnixFileMode.GroupRead Or
                                                              IO.UnixFileMode.GroupExecute Or IO.UnixFileMode.OtherRead Or
                                                              IO.UnixFileMode.OtherExecute)
                        Catch ex As Exception
                            Logger.Warn(ex, "设置 AppImage 执行权限失败")
                        End Try
                    End Sub)
                Process.Start(New ProcessStartInfo(AppImage) With {.UseShellExecute = True})
                FrmMain.EndProgram(False)
                Return
            End If
            'Windows / macOS：发布产物是 zip，先解压，再把可执行文件改回当前文件名
            Dim ExtractFolder As String = PathUtils.AddSlashSuffix(IO.Path.Combine(PathTemp, "Update", "Extract"))
            If IO.Directory.Exists(ExtractFolder) Then IO.Directory.Delete(ExtractFolder, True)
            IO.Directory.CreateDirectory(ExtractFolder)
            IO.Compression.ZipFile.ExtractToDirectory(File, ExtractFolder)
            RenameToCurrentExe(ExtractFolder)
            Dim Script As String
            If ModPlatform.IsWindows Then
                Script = IO.Path.Combine(PathTemp, "Update", "update.bat")
                IO.File.WriteAllText(Script,
                    "@echo off" & vbCrLf &
                    "timeout /t 2 /nobreak >nul" & vbCrLf &
                    $"xcopy /y /e /q ""{ExtractFolder}*"" ""{AppContext.BaseDirectory}""" & vbCrLf &
                    $"start """" ""{Environment.ProcessPath}""" & vbCrLf &
                    "del ""%~f0""" & vbCrLf)
                Process.Start(New ProcessStartInfo("cmd.exe", $"/c ""{Script}""") With {.UseShellExecute = True, .CreateNoWindow = True})
            Else
                Script = IO.Path.Combine(PathTemp, "Update", "update.sh")
                IO.File.WriteAllText(Script,
                    "#!/bin/sh" & vbCrLf &
                    "sleep 2" & vbCrLf &
                    $"cp -R ""{ExtractFolder}""* ""{AppContext.BaseDirectory}""" & vbCrLf &
                    $"open ""{MacAppBundlePath()}"" || true" & vbCrLf)
                IO.File.SetUnixFileMode(Script, IO.UnixFileMode.UserRead Or IO.UnixFileMode.UserWrite Or IO.UnixFileMode.UserExecute)
                Process.Start(New ProcessStartInfo("/bin/sh", Script) With {.UseShellExecute = True})
            End If
            FrmMain.EndProgram(False)
        Catch ex As Exception
            Logger.Error(ex, "应用启动器更新失败")
            Hint($"应用更新失败：{ex.Message}", HintType.Red)
        End Try
    End Sub

    ''' <summary>用户选择“不更新”时的红色确认弹窗。</summary>
    ''' <summary>把解压出来的可执行文件改回当前正在运行的名字，便于直接覆盖。</summary>
    Private Sub RenameToCurrentExe(Folder As String)
        Try
            Dim Current As String = Environment.ProcessPath
            If String.IsNullOrWhiteSpace(Current) Then Return
            Dim CurrentName As String = IO.Path.GetFileName(Current)
            For Each Candidate In IO.Directory.GetFiles(Folder, "*", IO.SearchOption.AllDirectories)
                Dim Name As String = IO.Path.GetFileName(Candidate)
                If Not Name.StartsWith("PCL.Avalonia", StringComparison.OrdinalIgnoreCase) Then Continue For
                If Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) OrElse Name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) Then Continue For
                If Name.Equals(CurrentName, StringComparison.OrdinalIgnoreCase) Then Return
                IO.File.Move(Candidate, IO.Path.Combine(IO.Path.GetDirectoryName(Candidate), CurrentName), True)
                Logger.Info($"更新包内的 {Name} 已重命名为 {CurrentName}")
                Return
            Next
        Catch ex As Exception
            Logger.Warn(ex, "重命名更新包内的可执行文件失败")
        End Try
    End Sub

    ''' <summary>当前进程所在的 .app 包路径，macOS 下用于重启。</summary>
    Private Function MacAppBundlePath() As String
        Try
            Dim Current As IO.DirectoryInfo = New IO.DirectoryInfo(AppContext.BaseDirectory)
            For i = 0 To 3
                If Current Is Nothing Then Exit For
                If String.Equals(Current.Extension, ".app", StringComparison.OrdinalIgnoreCase) Then Return Current.FullName
                Current = Current.Parent
            Next
            Return AppContext.BaseDirectory
        Catch ex As Exception
            Logger.Warn(ex, "获取 .app 包路径失败")
            Return AppContext.BaseDirectory
        End Try
    End Function

    Public Function ConfirmDisable() As Boolean
        Try
            Return MyMsgBox(Lang("LangUpdateDisableContent"), Lang("LangUpdateDisableTitle"),
                Lang("LangUpdateConfirm"), Lang("LangUpdateCancel"), IsWarn:=True) = 1
        Catch ex As Exception
            Logger.Warn(ex, "显示关闭更新确认失败")
            Return False
        End Try
    End Function

    Private Function Lang(Key As String) As String
        Try
            Dim Res As Object = Nothing
            If Application.Current.TryGetResource(Key, Nothing, Res) AndAlso Res IsNot Nothing Then Return Res.ToString()
            Return Key
        Catch
            Return Key
        End Try
    End Function

End Module
