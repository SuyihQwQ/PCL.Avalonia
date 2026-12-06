''' <summary>
''' 已登录的 Authlib-Injector 账号页面。
''' </summary>
Public Class PageLoginYggdrasilConnectSkin
    Inherits Grid
    Implements ILoginPage

    Public Sub New()
        InitControls()
        Skin.Loader = PageLaunchLeft.SkinYggdrasilConnect
    End Sub

    Private Sub PageLoginYggdrasilConnectSkin_Loaded() Handles Me.Loaded
        Skin.RefreshFromLoader()
        'XAML 里的默认文本是“加载中”，进入页面时必须同步一次名称
        TextName.Text = Settings.Get(Of String)("CacheYggdrasilConnectName")
        TextEmail.Text = Settings.Get(Of String)("CacheYggdrasilConnectUsername")
        TextEmail.IsVisible = Not Settings.Get(Of Boolean)("UiLauncherEmail")
    End Sub

    ''' <summary>
    ''' 刷新页面显示的所有信息。
    ''' </summary>
    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        Skin.RefreshFromLoader()
        TextName.Text = Settings.Get(Of String)("CacheYggdrasilConnectName")
        TextEmail.Text = Settings.Get(Of String)("CacheYggdrasilConnectUsername")
        TextEmail.IsVisible = Not Settings.Get(Of Boolean)("UiLauncherEmail")
        PageLoginYggdrasilConnectSkin_Loaded()
    End Sub

    ''' <summary>
    ''' 获取当前页面的登录信息。
    ''' </summary>
    Public Shared Function GetLoginData() As McLoginServer
        Dim ServerSetting As String = If(IsNothing(McInstanceSelected), Settings.Get(Of String)("CacheYggdrasilConnectServer"), Settings.Get(Of String)("VersionServerYggdrasilConnect", Instance:=McInstanceSelected))
        If String.IsNullOrEmpty(ServerSetting) Then ServerSetting = Settings.Get(Of String)("CacheYggdrasilConnectServer")
        Dim Server As String = If(String.IsNullOrEmpty(ServerSetting), "", ServerSetting.TrimEnd("/"c) & "/authserver")
        Return New McLoginServer(McLoginType.YggdrasilConnect) With {.Token = "Auth", .BaseUrl = Server, .UserName = Settings.Get(Of String)("CacheYggdrasilConnectUsername"), .Password = Settings.Get(Of String)("CacheYggdrasilConnectPass"), .Description = "Yggdrasil Connect", .Type = McLoginType.YggdrasilConnect}
    End Function

    Private Sub PageLoginYggdrasilConnectSkin_MouseEnter(sender As Object, e As PointerEventArgs) Handles PanData.PointerEntered
        AniStart({
                 AaOpacity(BtnEdit, 1 - BtnEdit.Opacity, 80),
                 AaHeight(BtnEdit, 25.5 - BtnEdit.Height, 140,, New AniEaseOutFluent),
                 AaHeight(BtnEdit, -1.5, 50, 140, New AniEaseInFluent),
                 AaOpacity(BtnExit, 1 - BtnExit.Opacity, 80),
                 AaHeight(BtnExit, 25.5 - BtnExit.Height, 140,, New AniEaseOutFluent),
                 AaHeight(BtnExit, -1.5, 50, 140, New AniEaseInFluent)
        }, "PageLoginYggdrasilConnectSkin Button")
    End Sub
    Private Sub PageLoginYggdrasilConnectSkin_MouseLeave(sender As Object, e As PointerEventArgs) Handles PanData.PointerExited
        AniStart({
                 AaOpacity(BtnEdit, -BtnEdit.Opacity, 120,, New AniEaseOutFluent),
                 AaHeight(BtnEdit, 14 - BtnEdit.Height, 120,, New AniEaseInFluent),
                 AaOpacity(BtnExit, -BtnExit.Opacity, 120,, New AniEaseOutFluent),
                 AaHeight(BtnExit, 14 - BtnExit.Height, 120,, New AniEaseInFluent)
        }, "PageLoginYggdrasilConnectSkin Button")
    End Sub

    Private Sub BtnEdit_Click() Handles BtnEdit.Click
        'Yggdrasil Connect 的角色选择绑定在 OAuth 授权结果上，换角色需要重新授权
        Settings.Set("CacheYggdrasilConnectAccess", "")
        Settings.Set("CacheYggdrasilConnectClient", "")
        Settings.Set("CacheYggdrasilConnectUuid", "")
        Settings.Set("CacheYggdrasilConnectName", "")
        FrmLaunchLeft.RefreshPage(False, True)
        Hint("请重新登录以选择角色。", HintType.Blue)
    End Sub

    Public Shared Sub ExitLogin()
        Settings.Set("CacheYggdrasilConnectAccess", "")
        Settings.Set("CacheYggdrasilConnectUuid", "")
        Settings.Set("CacheYggdrasilConnectName", "")
        McLoginAuthLoader.Input = Nothing '防止因为输入的用户名密码相同，直接使用了上次登录的加载器结果
        FrmLaunchLeft.RefreshPage(False, True)
    End Sub
    Private Sub BtnExit_Click() Handles BtnExit.Click
        ExitLogin()
    End Sub

    Private Sub Skin_Click(sender As Object, e As PointerReleasedEventArgs) Handles Skin.Click
        Dim Address As String = If(McInstanceSelected IsNot Nothing, Settings.Get(Of String)("VersionServerYggdrasilConnectRegister", Instance:=McInstanceSelected), Settings.Get(Of String)("CacheYggdrasilConnectServerRegister"))
        If String.IsNullOrEmpty(New ValidateHttp().Validate(Address)) Then OpenWebsite(Address.Replace("/auth/register", "/user/closet"))
    End Sub

End Class
