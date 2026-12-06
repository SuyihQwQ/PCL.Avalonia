''' <summary>
''' Yggdrasil Connect OAuth 登录页：独立的登录方式，界面与正版登录页保持一致。
''' </summary>
Public Class PageLoginYggdrasilConnect
    Inherits StackPanel
    Implements ILoginPage

    Public Sub New()
        InitControls()
    End Sub

    ''' <summary>服务器地址设置键，按版本保存。</summary>
    Private Shared ReadOnly Property ServerSettingKey As String = "VersionServerYggdrasilConnect"

    ''' <summary>当前版本的服务器地址。</summary>
    Public Shared Function GetServer() As String
        Dim Value As String = ""
        Try
            Value = If(IsNothing(McInstanceSelected),
                Settings.Get(Of String)("CacheYggdrasilConnectServer"),
                Settings.Get(Of String)(ServerSettingKey, Instance:=McInstanceSelected))
            If String.IsNullOrWhiteSpace(Value) Then Value = Settings.Get(Of String)("CacheYggdrasilConnectServer")
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 服务器地址失败")
        End Try
        Return If(Value, "").Trim().TrimEnd("/"c)
    End Function

    ''' <summary>当前版本的注册链接。</summary>
    Private Shared Function GetRegisterUrl() As String
        Try
            Dim Value As String = If(IsNothing(McInstanceSelected), "",
                Settings.Get(Of String)("VersionServerYggdrasilConnectRegister", Instance:=McInstanceSelected))
            Return If(Value, "").Trim()
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 注册链接失败")
            Return ""
        End Try
    End Function

    ''' <summary>当前版本的服务器显示名称。</summary>
    Private Shared Function GetServerName() As String
        Try
            Dim Value As String = If(IsNothing(McInstanceSelected), "",
                Settings.Get(Of String)("VersionServerYggdrasilConnectName", Instance:=McInstanceSelected))
            Return If(Value, "").Trim()
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 服务器名称失败")
            Return ""
        End Try
    End Function

    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        Try
            TextServer.Text = GetServer()
            BtnRegister.IsVisible = GetRegisterUrl() <> ""
            RefreshLoggedInState()
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Yggdrasil Connect 页面失败")
        End Try
    End Sub

    ''' <summary>按缓存里的令牌切换"未登录 / 已登录"两种界面。</summary>
    Private Sub RefreshLoggedInState()
        Dim HasSession As Boolean = Settings.Get(Of String)("CacheYggdrasilConnectAccess") <> ""
        PanEmpty.IsVisible = Not HasSession
        PanLoggedIn.IsVisible = HasSession
        If HasSession Then
            LabName.Text = Settings.Get(Of String)("CacheYggdrasilConnectName")
            Dim Name As String = GetServerName()
            Dim Server As String = Settings.Get(Of String)("CacheYggdrasilConnectServer")
            LabServer.Text = If(Name <> "", Name, If(Server, ""))
        End If
    End Sub

    Private Sub SaveServer()
        Try
            Dim Value As String = If(TextServer.Text, "").Trim().TrimEnd("/"c)
            If Value <> "" AndAlso Not Value.Contains("://") Then Value = "https://" & Value
            If McInstanceSelected IsNot Nothing Then Settings.Set(ServerSettingKey, Value, Instance:=McInstanceSelected)
            Settings.Set("CacheYggdrasilConnectServer", Value)
        Catch ex As Exception
            Logger.Warn(ex, "保存 Yggdrasil Connect 服务器地址失败")
        End Try
    End Sub

    Private Sub TextServer_LostFocus(sender As Object, e As RoutedEventArgs) Handles TextServer.LostFocus
        SaveServer()
    End Sub

    Private Sub BtnRegister_Click(sender As Object, e As EventArgs) Handles BtnRegister.Click
        Dim Url As String = GetRegisterUrl()
        If String.IsNullOrWhiteSpace(Url) Then
            Hint("还没有配置注册链接，请在 版本设置 → 设置 → 服务器 中填写。", HintType.Red)
            Return
        End If
        OpenWebsite(Url)
    End Sub

    Private Sub BtnSwitchAccount_Click(sender As Object, e As EventArgs) Handles BtnSwitchAccount.Click
        Try
            Settings.Set("CacheYggdrasilConnectAccess", "")
            Settings.Set("CacheYggdrasilConnectClient", "")
            Settings.Set("CacheYggdrasilConnectUuid", "")
            Settings.Set("CacheYggdrasilConnectName", "")
            Settings.Set("CacheYggdrasilConnectPass", "")
            RefreshLoggedInState()
            Hint("已退出 Yggdrasil Connect 账号。", HintType.Blue)
        Catch ex As Exception
            Logger.Warn(ex, "退出 Yggdrasil Connect 账号失败")
        End Try
    End Sub

    Private Sub BtnLogin_Click(sender As Object, e As EventArgs) Handles BtnLogin.Click
        SaveServer()
        Dim ApiRoot As String = If(TextServer.Text, "").Trim().TrimEnd("/"c)
        If String.IsNullOrWhiteSpace(ApiRoot) Then
            Hint("请先填写 Yggdrasil Connect 认证服务器地址。", HintType.Red)
            Return
        End If
        If Not ApiRoot.Contains("://") Then ApiRoot = "https://" & ApiRoot
        Hint("正在发起 Yggdrasil Connect 登录……", HintType.Blue)
        RunInThread(
            Sub()
                Try
                    Dim Session = ModYggdrasilConnect.Login(ApiRoot, AddressOf ModYggdrasilConnect.SelectProfileDialog)
                    RunInUi(
                        Sub()
                            Try
                                Hint($"Yggdrasil Connect 登录成功：{Session.Name}", HintType.Green)
                                RefreshLoggedInState()
                                ModMain.FrmLaunchLeft?.RefreshPage(True, False)
                            Catch ex As Exception
                                Logger.Warn(ex, "刷新 Yggdrasil Connect 登录界面失败")
                            End Try
                        End Sub)
                Catch ex As Exception
                    Logger.Warn(ex, "Yggdrasil Connect 登录失败")
                    RunInUi(Sub() Hint($"Yggdrasil Connect 登录失败：{ex.Message}", HintType.Red))
                End Try
            End Sub)
    End Sub

End Class
