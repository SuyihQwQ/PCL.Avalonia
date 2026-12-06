''' <summary>
''' Authlib-Injector 登录页面。
''' </summary>
Public Class PageLoginAuth
    Inherits Grid
    Implements ILoginPage

    Public Sub New()
        InitControls()
    End Sub

    Private IsFirstLoad As Boolean = True

    ''' <summary>
    ''' 刷新页面显示的所有信息。
    ''' </summary>
    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        '记住密码
        CheckRemember.Checked = Settings.Get(Of Boolean)("LoginRemember")
        If KeepInput AndAlso Not IsFirstLoad Then '避免第一次就以 KeepInput 的方式加载，导致文本框里没东西
            '保留输入，只刷新下拉框列表
            Dim Input As String = ComboName.Text
            ComboName.ItemsSource = If(Settings.Get(Of String)("LoginAuthEmail") = "", Nothing, Settings.Get(Of String)("LoginAuthEmail").Split("¨"))
            ComboName.Text = Input
        Else
            '不保留输入，刷新列表后自动选择第一项
            If Settings.Get(Of String)("LoginAuthEmail") = "" Then
                ComboName.ItemsSource = Nothing
            Else
                ComboName.ItemsSource = Settings.Get(Of String)("LoginAuthEmail").Split("¨")
                ComboName.Text = Settings.Get(Of String)("LoginAuthEmail").BeforeFirst("¨")
                If Settings.Get(Of Boolean)("LoginRemember") Then TextPass.Text = Settings.Get(Of String)("LoginAuthPass").BeforeFirst("¨").Trim
            End If
        End If
        IsFirstLoad = False
    End Sub

    ''' <summary>
    ''' 获取当前页面的登录信息。
    ''' </summary>
    Public Shared Function GetLoginData() As McLoginServer
        Dim ServerSetting As String = If(IsNothing(McInstanceSelected), Settings.Get(Of String)("CacheAuthServerServer"), Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected))
        If String.IsNullOrEmpty(ServerSetting) Then ServerSetting = Settings.Get(Of String)("CacheAuthServerServer")
        Dim Server As String = If(String.IsNullOrEmpty(ServerSetting), "", ServerSetting.TrimEnd("/"c) & "/authserver")
        If FrmLoginAuth Is Nothing Then
            Return New McLoginServer(McLoginType.Auth) With {.Token = "Auth", .BaseUrl = Server, .UserName = "", .Password = "", .Description = "Authlib-Injector", .Type = McLoginType.Auth}
        Else
            Return New McLoginServer(McLoginType.Auth) With {.Token = "Auth", .BaseUrl = Server, .UserName = If(FrmLoginAuth.ComboName.Text, "").Replace("¨", "").Trim, .Password = If(FrmLoginAuth.TextPass.Text, "").Replace("¨", "").Trim, .Description = "Authlib-Injector", .Type = McLoginType.Auth}
        End If
    End Function

    ''' <summary>
    ''' 当前页面的登录信息是否有效。
    ''' </summary>
    Public Shared Function IsVaild(LoginData As McLoginServer) As String
        If LoginData.UserName = "" Then Return "账号不能为空！"
        If LoginData.Password = "" Then
            'Yggdrasil Connect 等 OAuth 登录没有密码，只要缓存里有该账号的令牌就允许启动
            If Settings.Get(Of String)("CacheAuthAccess") <> "" AndAlso
               Settings.Get(Of String)("CacheAuthName") = LoginData.UserName Then Return ""
            Return "密码不能为空！"
        End If
        Return ""
    End Function

    Public Function IsVaild() As String
        Return IsVaild(GetLoginData())
    End Function


    ''' <summary>使用 Yggdrasil Connect OAuth 登录：设备码 → 角色 → Minecraft token。</summary>
    Private Sub BtnYggdrasilConnect_Click(sender As Object, e As EventArgs) Handles BtnYggdrasilConnect.Click
        Dim ApiRoot As String = GetAuthServerRoot()
        If String.IsNullOrWhiteSpace(ApiRoot) Then
            Hint("请先在 版本设置 → 设置 → 服务器 中填写 Yggdrasil Connect 认证服务器地址。", HintType.Red)
            Return
        End If
        Hint("正在发起 Yggdrasil Connect 登录……", HintType.Blue)
        RunInThread(
            Sub()
                Try
                    Dim Session = ModYggdrasilConnect.Login(ApiRoot,
                        Function(Profiles)
                            Return RunInUiWait(Of String)(
                                Function()
                                    If Profiles.Count = 2 Then
                                        Return If(MyMsgBox($"请选择要登录的角色：{vbCrLf}{Profiles(0).Item2} 或 {Profiles(1).Item2}",
                                            "选择角色", Profiles(0).Item2, Profiles(1).Item2) = 1, Profiles(0).Item1, Profiles(1).Item1)
                                    End If
                                    '角色过多时只取前两个，避免按钮放不下
                                    Return If(MyMsgBox($"该账号有 {Profiles.Count} 个角色，本次登录使用 {Profiles(0).Item2}。{vbCrLf}如需切换角色，请重新登录。",
                                        "选择角色", "继续") = 1, Profiles(0).Item1, Profiles(0).Item1)
                                End Function)
                        End Function)
                    RunInUi(
                        Sub()
                            Try
                                FrmLoginAuth.ComboName.Text = Session.Name
                                FrmLoginAuth.TextPass.Text = ""
                                Settings.Set("CacheAuthServerServer", Session.ApiRoot)
                                Settings.Set("CacheAuthName", Session.Name)
                                Settings.Set("LoginType", McLoginType.Auth)
                                Hint($"Yggdrasil Connect 登录成功：{Session.Name}", HintType.Green)
                                FrmLaunchLeft.RefreshPage(True, False)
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

    ''' <summary>取当前认证服务器的 API Root。</summary>
    Private Shared Function GetAuthServerRoot() As String
        Dim ServerSetting As String = If(IsNothing(McInstanceSelected), Settings.Get(Of String)("CacheAuthServerServer"), Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected))
        If String.IsNullOrEmpty(ServerSetting) Then ServerSetting = Settings.Get(Of String)("CacheAuthServerServer")
        Return If(String.IsNullOrWhiteSpace(ServerSetting), "", ServerSetting.TrimEnd("/"c))
    End Function

    '保存输入信息
    Private Sub ComboName_TextChanged(sender As Object, e As EventArgs) Handles ComboName.TextChanged
        If ComboName.Text = "" Then TextPass.Text = ""
        If AniControlEnabled = 0 Then Settings.Set("CacheAuthAccess", "") '迫使其不进行 Validate
        BtnLink.Text = If(ComboName.Text = "", "注册账号", "找回密码")
    End Sub

    Private Sub TextPass_PasswordChanged(sender As Object, e As RoutedEventArgs) Handles TextPass.TextChanged
        If AniControlEnabled = 0 Then Settings.Set("CacheAuthAccess", "")
    End Sub

    Private Sub ComboName_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboName.SelectionChanged
        If ComboName.SelectedIndex = -1 OrElse Not Settings.Get(Of Boolean)("LoginRemember") Then
            TextPass.Text = ""
        Else
            Dim SavedPass As String() = Settings.Get(Of String)("LoginAuthPass").ToString.Split("¨")
            If ComboName.SelectedIndex < SavedPass.Length Then TextPass.Text = SavedPass(ComboName.SelectedIndex).Trim
        End If
    End Sub

    Private Sub CheckBoxChange(sender As Object, user As Boolean) Handles CheckRemember.Change
        If AniControlEnabled = 0 Then Settings.Set("LoginRemember", CheckRemember.Checked)
    End Sub

    '链接处理
    Private Sub Btn_Click(sender As Object, e As EventArgs) Handles BtnLink.Click
        If BtnLink.Text = "注册账号" Then
            OpenWebsite(If(McInstanceSelected IsNot Nothing, Settings.Get(Of String)("VersionServerAuthRegister", Instance:=McInstanceSelected), Settings.Get(Of String)("CacheAuthServerRegister")))
        Else
            Dim Website As String = If(McInstanceSelected IsNot Nothing, Settings.Get(Of String)("VersionServerAuthRegister", Instance:=McInstanceSelected), Settings.Get(Of String)("CacheAuthServerRegister"))
            OpenWebsite(Website.Replace("/auth/register", "/auth/forgot"))
        End If
    End Sub

    '切换注册按钮可见性
    Private Sub ReloadRegisterButton() Handles Me.Loaded
        Dim Address As String = If(McInstanceSelected IsNot Nothing, Settings.Get(Of String)("VersionServerAuthRegister", Instance:=McInstanceSelected), Settings.Get(Of String)("CacheAuthServerRegister"))
        BtnLink.IsVisible = String.IsNullOrEmpty(New ValidateHttp().Validate(Address))
    End Sub

End Class
