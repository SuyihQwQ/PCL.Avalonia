Imports System.IO
Imports System.IO.Compression
Imports System.Runtime.InteropServices

''' <summary>
''' 导出整合包时打包启动器：从 GitHub Release 下载对应平台的 PCL.Avalonia，
''' 支持通过 ghproxy 加速。目标平台与架构由导出页选择，默认当前平台。
''' </summary>
Public Module ModLauncherBundle

    Public Const RepoOwner As String = "SuyihQwQ"
    Public Const RepoName As String = "PCL.Avalonia"

    ''' <summary>可打包的目标平台。</summary>
    Public Enum BundlePlatform
        Windows = 0
        Linux = 1
        MacOS = 2
    End Enum

    ''' <summary>可打包的目标架构。</summary>
    Public Enum BundleArch
        Amd64 = 0
        Arm64 = 1
    End Enum

    ''' <summary>当前运行平台，作为导出页的默认值。</summary>
    Public ReadOnly Property CurrentPlatform As BundlePlatform
        Get
            If OperatingSystem.IsWindows() Then Return BundlePlatform.Windows
            If OperatingSystem.IsMacOS() Then Return BundlePlatform.MacOS
            Return BundlePlatform.Linux
        End Get
    End Property

    Public ReadOnly Property CurrentArch As BundleArch
        Get
            If RuntimeInformation.OSArchitecture = Architecture.Arm64 Then Return BundleArch.Arm64
            Return BundleArch.Amd64
        End Get
    End Property

    ''' <summary>Release 资源名。</summary>
    Public Function GetAssetName(Platform As BundlePlatform, Arch As BundleArch) As String
        Dim PlatformName As String = If(Platform = BundlePlatform.Windows, "win", If(Platform = BundlePlatform.MacOS, "macos", "linux"))
        Dim ArchName As String = If(Arch = BundleArch.Arm64, "arm64", "amd64")
        Dim Ext As String = If(Platform = BundlePlatform.Linux, ".AppImage", If(Platform = BundlePlatform.MacOS, ".app.zip", ".zip"))
        Return $"PCL.Avalonia-{PlatformName}-{ArchName}-{VersionBaseName}-Snapshot{Ext}"
    End Function

    ''' <summary>拼接下载地址，应用 ghproxy 前缀（若已设置）。</summary>
    Public Function GetDownloadUrl(AssetName As String) As String
        Dim Raw As String = $"https://github.com/{RepoOwner}/{RepoName}/releases/download/v{VersionBaseName}-Snapshot/{AssetName}"
        Dim Proxy As String = Settings.Get(Of String)("SystemGhProxy").Trim()
        '留空表示直连 GitHub；"off" 或 "-" 也视为直连，方便临时关闭
        If Proxy = "" OrElse Proxy = "off" OrElse Proxy = "-" Then Return Raw
        If Not Proxy.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then Proxy = "https://" & Proxy
        If Not Proxy.EndsWith("/"c) Then Proxy &= "/"
        Return Proxy & Raw
    End Function

    ''' <summary>
    ''' 下载并解包目标平台的启动器到指定文件夹，返回打包进整合包的文件名列表。
    ''' </summary>
    Public Function Download(Loader As LoaderBase, Platform As BundlePlatform, Arch As BundleArch, DestFolder As String) As List(Of String)
        Dim Asset As String = GetAssetName(Platform, Arch)
        Dim Url As String = GetDownloadUrl(Asset)
        Dim TempFile As String = Path.Combine(PathTemp, "Bundle", Asset)
        DirectoryUtils.Create(Path.GetDirectoryName(TempFile))
        Logger.Info($"下载启动器：{Url}")
        NetDownloadByClient(Url, TempFile)
        DirectoryUtils.Create(DestFolder)
        Dim Result As New List(Of String)
        Select Case Platform
            Case BundlePlatform.Linux
                Dim Target As String = Path.Combine(DestFolder, "PCL.Avalonia.AppImage")
                FileUtils.Copy(TempFile, Target)
                Result.Add("PCL.Avalonia.AppImage")
            Case BundlePlatform.Windows, BundlePlatform.MacOS
                Using Archive As ZipArchive = ZipFile.OpenRead(TempFile)
                    For Each Entry In Archive.Entries
                        If Entry.FullName.EndsWith("/") Then Continue For
                        Dim Relative As String = Entry.FullName
                        'Windows 包根目录就是文件；macOS 包根目录是 PCL.Avalonia.app
                        If Platform = BundlePlatform.Windows AndAlso Not Relative.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) AndAlso
                           Not Relative.Contains("/") AndAlso
                           Not {".md", ".txt"}.Any(Function(e) Relative.EndsWith(e, StringComparison.OrdinalIgnoreCase)) Then Continue For
                        Dim Target As String = Path.Combine(DestFolder, Relative)
                        DirectoryUtils.Create(Path.GetDirectoryName(Target))
                        Entry.ExtractToFile(Target, True)
                        Result.Add(Relative)
                    Next
                End Using
        End Select
        Loader.Progress += 0.4
        Return Result
    End Function

End Module
