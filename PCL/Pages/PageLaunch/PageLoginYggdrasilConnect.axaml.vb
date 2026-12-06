''' <summary>
''' Yggdrasil Connect OAuth 登录页：独立的登录方式，使用自己的服务器与令牌缓存。
''' </summary>
Public Class PageLoginYggdrasilConnect
    Inherits Grid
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

    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        Try
            TextServer.Text = GetServer()
            TextAccount.Text = Settings.Get(Of String)("CacheYggdrasilConnectName")
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Yggdrasil Connect 页面失败")
        End Try
    End Sub

    ''' <summary>保存服务器地址到版本设置。</summary>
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
                                TextAccount.Text = Session.Name
                                Hint($"Yggdrasil Connect 登录成功：{Session.Name}", HintType.Green)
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
