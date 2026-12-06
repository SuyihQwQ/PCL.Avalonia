''' <summary>
''' 已登录的微软正版账号页面，包含皮肤预览、账号操作与皮肤/披风管理。
''' </summary>
Public Class PageLoginMsSkin
    Inherits Grid
    Implements ILoginPage

    Public Sub New()
        InitControls()
        Skin.Loader = PageLaunchLeft.SkinMs
        If BtnSkin.ContextMenu IsNot Nothing Then
            AddHandler BtnSkin.ContextMenu.Closed, Sub(sender As Object, e As RoutedEventArgs) HidePanel()
        End If
        If BtnEdit.ContextMenu IsNot Nothing Then
            AddHandler BtnEdit.ContextMenu.Closed, Sub(sender As Object, e As RoutedEventArgs) HidePanel()
        End If
    End Sub

    Private Sub PageLoginMsSkin_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        Skin.RefreshFromLoader()
        'XAML 里的默认文本是“加载中”，进入页面时必须同步一次名称
        TextName.Text = Settings.Get(Of String)("CacheMsV2Name")
    End Sub

    ''' <summary>
    ''' 刷新页面显示的所有信息。
    ''' </summary>
    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        Skin.RefreshFromLoader()
        TextName.Text = Settings.Get(Of String)("CacheMsV2Name")
        '皮肤在 Loaded 加载
    End Sub

    ''' <summary>
    ''' 获取当前页面的登录信息。
    ''' </summary>
    Public Shared Function GetLoginData() As McLoginMs
        If McLoginMsLoader.State = LoadState.Finished Then
            Return New McLoginMs With {
                .OAuthRefreshToken = Settings.Get(Of String)("CacheMsV2OAuthRefresh"),
                .UserName = Settings.Get(Of String)("CacheMsV2Name"),
                .AccessToken = Settings.Get(Of String)("CacheMsV2Access"),
                .Uuid = Settings.Get(Of String)("CacheMsV2Uuid"),
                .ProfileJson = Settings.Get(Of String)("CacheMsV2ProfileJson")}
        Else
            Return New McLoginMs With {
                .OAuthRefreshToken = Settings.Get(Of String)("CacheMsV2OAuthRefresh"),
                .UserName = Settings.Get(Of String)("CacheMsV2Name")}
        End If
    End Function

#Region "下边栏其他内容"

    '显示/隐藏控制
    Private Sub ShowPanel(sender As Object, e As PointerEventArgs) Handles PanData.PointerEntered
        AniStart(AaOpacity(PanButtons, 1 - PanButtons.Opacity, 120), "PageLoginMsSkin Button")
    End Sub
    Public Sub HidePanel() Handles PanData.PointerExited
        If (BtnEdit.ContextMenu IsNot Nothing AndAlso BtnEdit.ContextMenu.IsOpen) OrElse
           (BtnSkin.ContextMenu IsNot Nothing AndAlso BtnSkin.ContextMenu.IsOpen) OrElse PanData.IsPointerOver Then Return
        AniStart(AaOpacity(PanButtons, -PanButtons.Opacity, 120), "PageLoginMsSkin Button")
    End Sub

    '修改账号信息
    Private Sub BtnEdit_Click(sender As Object, e As EventArgs) Handles BtnEdit.Click
        BtnEdit.ContextMenu.Open(BtnEdit)
    End Sub
    Private Sub BtnEditPwd_Click(sender As Object, e As RoutedEventArgs) Handles BtnEditPwd.Click
        BtnEditPwd.RaiseCustomEvent()
    End Sub
    Private Sub BtnEditName_Click(sender As Object, e As RoutedEventArgs) Handles BtnEditName.Click
        BtnEditName.RaiseCustomEvent()
    End Sub

    '退出登录
    Private Sub BtnExit_Click() Handles BtnExit.Click
        Settings.Set("CacheMsV2OAuthRefresh", "")
        Settings.Set("CacheMsV2Access", "")
        Settings.Set("CacheMsV2ProfileJson", "")
        Settings.Set("CacheMsV2Uuid", "")
        Settings.Set("CacheMsV2Name", "")
        Settings.Set("CacheMsV2Expires", 0L)
        McLoginMsLoader.Cancel()
        FrmLaunchLeft.RefreshPage(False, True)
    End Sub

#End Region

#Region "皮肤/披风"

    '展开
    Private Sub BtnSkin_Click(sender As Object, e As EventArgs) Handles BtnSkin.Click
        BtnSkin.ContextMenu.Open(BtnSkin)
    End Sub

    '修改皮肤
    Private IsChanging As Boolean = False
    Public Sub BtnSkinEdit_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkinEdit.Click
        '检查条件，获取新皮肤
        If IsChanging Then
            Hint("正在更改皮肤中，请稍候！")
            Return
        End If
        If McLoginLoader.State = LoadState.Failed Then
            Hint("登录失败，无法更改皮肤！", HintType.Red)
            Return
        End If
        Dim SkinInfo As McSkinInfo = McSkinSelect()
        If Not SkinInfo.IsVaild Then Return
        Hint("正在更改皮肤……")
        IsChanging = True
        '开始实际获取
        RunInNewThread(Sub() EditSkin(SkinInfo), "Ms Skin Upload")
    End Sub
    Private Sub EditSkin(SkinInfo As McSkinInfo)
Retry:
        Try
            Do While McLoginMsLoader.State = LoadState.Loading '等待登录结束
                Thread.Sleep(10)
            Loop
            If McLoginMsLoader.State = LoadState.Failed Then Throw New Exception("登录失败", McLoginMsLoader.Error)
            Dim AccessToken As String = Settings.Get(Of String)("CacheMsV2Access")
            Dim Uuid As String = Settings.Get(Of String)("CacheMsV2Uuid")
            Dim Content As New System.Net.Http.MultipartFormDataContent()
            Content.Add(New System.Net.Http.StringContent(If(SkinInfo.IsSlim, "slim", "classic")), "variant")
            Content.Add(New System.Net.Http.ByteArrayContent(FileUtils.ReadAsBytes(SkinInfo.LocalFile)), "file", PathUtils.GetLastPart(SkinInfo.LocalFile))
            Dim Result As String = NetRequestByClientRetry("https://api.minecraftservices.com/minecraft/profile/skins", HttpMethod.Post,
                Content:=Content,
                Headers:={{"Authorization", "Bearer " & AccessToken}, {"Accept", "*/*"}, {"User-Agent", "MojangSharp/0.1"}})
            If Result.Contains("request requires user authentication") Then
                Hint("正在重新登录，将在登录后自动更改皮肤……")
                McLoginMsLoader.Start(GetLoginData(), IsForceRestart:=True)
                GoTo Retry
            End If
            '获取新皮肤地址
            Logger.Info($"皮肤修改返回值：{vbCrLf}{Result}")
            Dim ResultJson As JObject = Result.DeserializeJson()
            If ResultJson.ContainsKey("errorMessage") Then Throw New Exception(ResultJson("errorMessage").ToString) '#5309
            For Each SkinJson As JObject In ResultJson("skins")
                If SkinJson("state").ToString = "ACTIVE" Then
                    MySkin.ReloadCache(SkinJson("url"))
                    Return
                End If
            Next
            Throw New Exception("未知错误（" & Result & "）")
        Catch ex As Exception
            If TypeOf ex Is HttpRequestCodeException Then
                Dim requestException As HttpRequestCodeException = CType(ex, HttpRequestCodeException)
                Select Case requestException.StatusCode
                    Case HttpStatusCode.BadRequest
                        Logger.Warn(ex, "更改皮肤时遭遇 400 错误")
                        If requestException.Response IsNot Nothing AndAlso requestException.Response.Contains("""error""") Then
                            Hint("更改皮肤失败：" & requestException.Response.DeserializeJson()("error").ToString, HintType.Red)
                            Return
                        ElseIf requestException.Response IsNot Nothing AndAlso requestException.Response.Contains("""errorMessage""") Then
                            Hint("更改皮肤失败：" & requestException.Response.DeserializeJson()("errorMessage").ToString, HintType.Red)
                            Return
                        End If
                    Case HttpStatusCode.Unauthorized
                        Logger.Warn(ex, "更改皮肤时遭遇 401 错误")
                        Hint("正在重新登录，将在登录后自动更改皮肤……")
                        McLoginMsLoader.Start(GetLoginData(), IsForceRestart:=True)
                        GoTo Retry
                End Select
            ElseIf ex.IsBadNetwork Then
                Hint("更改皮肤失败：连接 Mojang 服务器超时，请稍后再试，或在 设置 → 其他 → 网络代理 中设置代理。", HintType.Red)
            Else
                Logger.Error(ex, "更改皮肤失败", LogBehavior.Toast)
            End If
        Finally
            IsChanging = False
        End Try
    End Sub

    '保存皮肤
    Public Sub BtnSkinSave_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkinSave.Click
        Skin.BtnSkinSave_Click()
    End Sub

    '刷新头像
    Public Sub BtnSkinRefresh_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkinRefresh.Click
        Skin.RefreshClick()
    End Sub

    '修改披风
    Public Sub BtnSkinCape_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkinCape.Click
        Skin.BtnSkinCape_Click()
    End Sub

    '刷新披风
    Public Sub BtnSkinCapeRefresh_Click(sender As Object, e As RoutedEventArgs) Handles BtnSkinCapeRefresh.Click
        RunInThread(
        Sub()
            Try
                Hint("正在刷新披风列表……")
                If McLaunchLoader.State = LoadState.Loading Then
                    McLoginMsLoader.WaitForExit()
                Else
                    McLoginMsLoader.WaitForExit(GetLoginData(), IsForceRestart:=True)
                End If
                Hint("已刷新披风列表！", HintType.Green)
            Catch ex As Exception
                Logger.Error(ex, "刷新披风列表失败", LogBehavior.Toast)
            End Try
        End Sub)
    End Sub

    'CDKEY 兑换
    Private Sub BtnCdkey_Click(sender As Object, e As RoutedEventArgs) Handles BtnCdkey.Click
        BtnCdkey.RaiseCustomEvent()
    End Sub

#End Region

End Class
