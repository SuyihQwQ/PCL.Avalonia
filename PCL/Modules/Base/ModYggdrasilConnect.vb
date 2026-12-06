''' <summary>
''' Yggdrasil Connect 的 OAuth2 设备码登录。
''' 流程：/oauth/device/code → 浏览器授权 → /oauth/device/token → /api/yggdrasil/profiles
''' → /api/yggdrasil/minecraft/token，得到的 Minecraft token 直接复用 Authlib-Injector 的登录缓存。
''' </summary>
Public Module ModYggdrasilConnect

    ''' <summary>设备码信息。</summary>
    Public Class DeviceCode
        Public Property DeviceCode As String = ""
        Public Property UserCode As String = ""
        Public Property VerificationUri As String = ""
        Public Property VerificationUriComplete As String = ""
        Public Property ExpiresIn As Integer = 600
        Public Property Interval As Integer = 5
    End Class

    ''' <summary>登录结果。</summary>
    Public Class ConnectSession
        Public Property ApiRoot As String = ""
        Public Property AccessToken As String = ""
        Public Property ClientToken As String = ""
        Public Property Uuid As String = ""
        Public Property Name As String = ""
        Public Property LoginName As String = ""
    End Class

    ''' <summary>从 API Root 推导站点根地址，例如 https://host:port/api/yggdrasil/ → https://host:port。</summary>
    Public Function GetOrigin(ApiRoot As String) As String
        Dim Uri As Uri = New Uri(ApiRoot)
        Return Uri.Scheme & "://" & Uri.Host & If(Uri.IsDefaultPort, "", ":" & Uri.Port)
    End Function

    ''' <summary>请求设备码。</summary>
    Public Function RequestDeviceCode(ApiRoot As String, Optional ClientId As String = "hmcl") As DeviceCode
        Dim Origin As String = GetOrigin(ApiRoot)
        Dim Body As String = $"client_id={Uri.EscapeDataString(ClientId)}&scope={Uri.EscapeDataString("openid profile")}"
        Dim Raw As String = NetRequestByClient(Origin & "/oauth/device/code", HttpMethod.Post, Body,
            "application/x-www-form-urlencoded", RequireJson:=True, Category:=NetRequestCategory.Other)
        Dim Json = Newtonsoft.Json.Linq.JObject.Parse(Raw)
        Return New DeviceCode With {
            .DeviceCode = Json("device_code")?.ToString(),
            .UserCode = Json("user_code")?.ToString(),
            .VerificationUri = Json("verification_uri")?.ToString(),
            .VerificationUriComplete = Json("verification_uri_complete")?.ToString(),
            .ExpiresIn = If(Json("expires_in") Is Nothing, 600, CInt(Json("expires_in"))),
            .Interval = Math.Max(2, If(Json("interval") Is Nothing, 5, CInt(Json("interval"))))}
    End Function

    ''' <summary>轮询设备码，返回 OAuth access_token；用户拒绝或超时抛异常。</summary>
    Public Function PollDeviceToken(ApiRoot As String, Code As DeviceCode, Optional IsCanceled As Func(Of Boolean) = Nothing) As String
        Dim Origin As String = GetOrigin(ApiRoot)
        Dim Deadline As Long = Environment.TickCount64 + Code.ExpiresIn * 1000
        Dim Interval As Integer = Code.Interval
        Do While Environment.TickCount64 < Deadline
            If IsCanceled IsNot Nothing AndAlso IsCanceled() Then Throw New OperationCanceledException
            Dim Body As String = "grant_type=" & Uri.EscapeDataString("urn:ietf:params:oauth:grant-type:device_code") &
                                 "&device_code=" & Uri.EscapeDataString(Code.DeviceCode)
            Dim Raw As String = NetRequestByClient(Origin & "/oauth/device/token", HttpMethod.Post, Body,
                "application/x-www-form-urlencoded", RequireJson:=False, Category:=NetRequestCategory.Other)
            Dim Json = Newtonsoft.Json.Linq.JObject.Parse(Raw)
            Dim AccessToken As String = Json("access_token")?.ToString()
            If Not String.IsNullOrWhiteSpace(AccessToken) Then Return AccessToken
            Dim Err As String = If(Json("error")?.ToString(), "").Trim()
            Select Case Err
                Case "authorization_pending"
                    '继续等待
                Case "slow_down"
                    Interval += 5
                Case "expired_token"
                    Throw New Exception("设备码已过期，请重新发起登录。")
                Case "access_denied"
                    Throw New Exception("授权已被拒绝。")
                Case Else
                    Throw New Exception($"授权失败：{If(String.IsNullOrWhiteSpace(Err), Raw, Err)}")
            End Select
            Thread.Sleep(Interval * 1000)
        Loop
        Throw New TimeoutException("等待授权超时，请重新发起登录。")
    End Function

    ''' <summary>获取角色列表，返回（UUID, 名称）集合。</summary>
    Public Function GetProfiles(ApiRoot As String, Bearer As String) As List(Of Tuple(Of String, String))
        Dim Origin As String = GetOrigin(ApiRoot)
        Dim Raw As String = NetRequestByClient(Origin & "/api/yggdrasil/profiles", HttpMethod.Get, Nothing,
            Accept:="application/json", RequireJson:=True, Category:=NetRequestCategory.Other,
            Headers:={{"Authorization", "Bearer " & Bearer}})
        Dim Result As New List(Of Tuple(Of String, String))
        For Each Entry As Newtonsoft.Json.Linq.JObject In Newtonsoft.Json.Linq.JArray.Parse(Raw)
            Result.Add(Tuple.Create(Entry("id")?.ToString(), Entry("name")?.ToString()))
        Next
        Return Result
    End Function

    ''' <summary>用 OAuth token 换取 Minecraft token。</summary>
    Public Function ExchangeMinecraftToken(ApiRoot As String, Bearer As String, SelectedId As String) As ConnectSession
        Dim Origin As String = GetOrigin(ApiRoot)
        Dim Body As String = New Newtonsoft.Json.Linq.JObject From {
            {"selectedProfile", SelectedId}}.ToString(Newtonsoft.Json.Formatting.None)
        Dim Raw As String = NetRequestByClient(Origin & "/api/yggdrasil/minecraft/token", HttpMethod.Post, Body,
            "application/json", Accept:="application/json", RequireJson:=True, Category:=NetRequestCategory.Other,
            Headers:={{"Authorization", "Bearer " & Bearer}})
        Dim Json = Newtonsoft.Json.Linq.JObject.Parse(Raw)
        Dim Profile = Json("selectedProfile")
        Dim Result As New ConnectSession With {
            .ApiRoot = ApiRoot,
            .AccessToken = Json("accessToken")?.ToString(),
            .ClientToken = Json("clientToken")?.ToString(),
            .Uuid = Profile?("id")?.ToString(),
            .Name = Profile?("name")?.ToString()}
        Result.LoginName = GetLoginName(ApiRoot, Bearer, Result.Name)
        Return Result
    End Function

    Private Function GetLoginName(ApiRoot As String, Bearer As String, Fallback As String) As String
        Try
            Dim Origin As String = GetOrigin(ApiRoot)
            Dim Raw As String = NetRequestByClient(Origin & "/yggc/userinfo", HttpMethod.Get, Nothing,
                Accept:="application/json", RequireJson:=True, Category:=NetRequestCategory.Other,
                Headers:={{"Authorization", "Bearer " & Bearer}})
            Dim Json = Newtonsoft.Json.Linq.JObject.Parse(Raw)
            Dim Name As String = Json("preferred_username")?.ToString()
            Return If(String.IsNullOrWhiteSpace(Name), Fallback, Name)
        Catch ex As Exception
            Logger.Warn(ex, "获取 Yggdrasil Connect 用户信息失败")
            Return Fallback
        End Try
    End Function


    ''' <summary>发起设备码登录，复用启动器已有的 OAuth 登录弹窗；返回 OAuth access_token。</summary>
    Public Function LoginWithDialog(ApiRoot As String) As String
        Dim Code As DeviceCode = RequestDeviceCode(ApiRoot)
        Logger.Info($"Yggdrasil Connect 设备码：{Code.UserCode}，地址：{Code.VerificationUri}")
        Dim Content As New Newtonsoft.Json.Linq.JObject From {
            {"device_code", Code.DeviceCode},
            {"user_code", Code.UserCode},
            {"verification_uri", Code.VerificationUri},
            {"verification_uri_complete", If(Code.VerificationUriComplete, Code.VerificationUri)},
            {"expires_in", Code.ExpiresIn},
            {"interval", Code.Interval},
            {"yggdrasil_connect", True},
            {"token_url", GetOrigin(ApiRoot) & "/oauth/device/token"},
            {"client_id", "hmcl"}}
        Dim Converter As New MyMsgBoxConverter With {
            .Content = Content,
            .ForceWait = True,
            .Type = MyMsgBoxType.Login}
        ModMain.WaitingMyMsgBox.Enqueue(Converter)
        RunInUi(AddressOf ModMain.MyMsgBoxTick)
        While Converter.Result Is Nothing
            Thread.Sleep(100)
        End While
        If TypeOf Converter.Result Is Exception Then Throw CType(Converter.Result, Exception)
        Return CStr(Converter.Result)
    End Function

    ''' <summary>
    ''' 选择角色：优先沿用上次缓存的角色，否则按原版 Authlib-Injector 的做法弹出角色列表单选。
    ''' 返回选中角色的 UUID；用户取消时返回 Nothing。
    ''' </summary>
    Public Function SelectProfileDialog(Profiles As List(Of Tuple(Of String, String))) As String
        Try
            If Profiles Is Nothing OrElse Profiles.Count = 0 Then Return Nothing
            If Profiles.Count = 1 Then Return Profiles(0).Item1
            '优先沿用缓存里的角色，避免每次登录都打断玩家
            Dim CacheId As String = Settings.Get(Of String)("CacheYggdrasilConnectUuid")
            If Not String.IsNullOrWhiteSpace(CacheId) Then
                For Each Profile In Profiles
                    If String.Equals(Profile.Item1, CacheId, StringComparison.OrdinalIgnoreCase) Then
                        Logger.Info($"根据缓存选择的 Yggdrasil Connect 角色：{Profile.Item2}")
                        Return Profile.Item1
                    End If
                Next
            End If
            '让玩家在弹窗里单选
            Dim SelectedId As String = Nothing
            RunInUiWait(
            Sub()
                Dim Selections As New List(Of IMyRadio)
                For Each Profile In Profiles
                    Selections.Add(New MyRadioBox With {.Text = Profile.Item2})
                Next
                Dim Index As Integer? = MyMsgBoxSelect(Selections, "选择使用的角色")
                If Index.HasValue AndAlso Index.Value >= 0 AndAlso Index.Value < Profiles.Count Then
                    SelectedId = Profiles(Index.Value).Item1
                End If
            End Sub)
            If SelectedId Is Nothing Then
                Logger.Info("玩家取消了 Yggdrasil Connect 角色选择")
            Else
                Logger.Info($"玩家选择的 Yggdrasil Connect 角色：{SelectedId}")
            End If
            Return SelectedId
        Catch ex As Exception
            Logger.Warn(ex, "选择 Yggdrasil Connect 角色失败")
            Return Nothing
        End Try
    End Function

    ''' <summary>完整登录：设备码 → 角色列表 → Minecraft token，并写入登录缓存。</summary>
    Public Function Login(ApiRoot As String, Optional SelectProfile As Func(Of List(Of Tuple(Of String, String)), String) = Nothing) As ConnectSession
        Dim Bearer As String = LoginWithDialog(ApiRoot)
        Dim Profiles As List(Of Tuple(Of String, String)) = GetProfiles(ApiRoot, Bearer)
        If Profiles Is Nothing OrElse Profiles.Count = 0 Then Throw New Exception("该账号没有可用的角色。")
        Dim Selected As Tuple(Of String, String) = Profiles(0)
        If Profiles.Count > 1 AndAlso SelectProfile IsNot Nothing Then
            Dim Chosen As String = SelectProfile.Invoke(Profiles)
            If String.IsNullOrWhiteSpace(Chosen) Then Throw New OperationCanceledException("已取消选择角色。")
            Dim Picked As Tuple(Of String, String) = Profiles.FirstOrDefault(Function(p) p.Item1 = Chosen OrElse p.Item2 = Chosen)
            If Picked IsNot Nothing Then Selected = Picked
        End If
        Dim Session As ConnectSession = ExchangeMinecraftToken(ApiRoot, Bearer, Selected.Item1)
        SaveSession(Session)
        Return Session
    End Function

    ''' <summary>已保存的 Yggdrasil Connect 账号表，键为"名称@服务器"。</summary>
    Public Function GetAccounts() As Newtonsoft.Json.Linq.JObject
        Try
            Dim Raw As String = Settings.Get(Of String)("LoginYggdrasilConnectJson")
            If String.IsNullOrWhiteSpace(Raw) Then Return New Newtonsoft.Json.Linq.JObject()
            Return Newtonsoft.Json.Linq.JObject.Parse(Raw)
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 账号列表失败")
            Return New Newtonsoft.Json.Linq.JObject()
        End Try
    End Function

    ''' <summary>把账号写入账号表；同名同服务器会覆盖。</summary>
    Private Sub UpsertAccount(Session As ConnectSession)
        Try
            Dim Accounts As Newtonsoft.Json.Linq.JObject = GetAccounts()
            Dim Key As String = AccountKey(Session.Name, Session.ApiRoot)
            Accounts(Key) = New Newtonsoft.Json.Linq.JObject From {
                {"server", Session.ApiRoot},
                {"access", Session.AccessToken},
                {"client", Session.ClientToken},
                {"uuid", Session.Uuid},
                {"name", Session.Name}}
            Settings.Set("LoginYggdrasilConnectJson", Accounts.ToString(Newtonsoft.Json.Formatting.None))
        Catch ex As Exception
            Logger.Warn(ex, "保存 Yggdrasil Connect 账号表失败")
        End Try
    End Sub

    Public Function AccountKey(Name As String, ApiRoot As String) As String
        Return If(Name, "") & "@" & If(ApiRoot, "")
    End Function

    ''' <summary>切换到账号表里的某个账号，写入当前生效的缓存。</summary>
    Public Function Activate(Key As String) As Boolean
        Try
            Dim Accounts As Newtonsoft.Json.Linq.JObject = GetAccounts()
            Dim Entry = Accounts(Key)
            If Entry Is Nothing Then Return False
            Settings.Set("CacheYggdrasilConnectServer", Entry("server")?.ToString())
            Settings.Set("CacheYggdrasilConnectUsername", Entry("name")?.ToString())
            Settings.Set("CacheYggdrasilConnectPass", "")
            Settings.Set("CacheYggdrasilConnectAccess", Entry("access")?.ToString())
            Settings.Set("CacheYggdrasilConnectClient", Entry("client")?.ToString())
            Settings.Set("CacheYggdrasilConnectUuid", Entry("uuid")?.ToString())
            Settings.Set("CacheYggdrasilConnectName", Entry("name")?.ToString())
            Settings.Set("LoginType", McLoginType.YggdrasilConnect)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, "切换 Yggdrasil Connect 账号失败")
            Return False
        End Try
    End Function

    ''' <summary>从账号表删除账号。</summary>
    Public Sub RemoveAccount(Key As String)
        Try
            Dim Accounts As Newtonsoft.Json.Linq.JObject = GetAccounts()
            Accounts.Remove(Key)
            Settings.Set("LoginYggdrasilConnectJson", Accounts.ToString(Newtonsoft.Json.Formatting.None))
        Catch ex As Exception
            Logger.Warn(ex, "删除 Yggdrasil Connect 账号失败")
        End Try
    End Sub

    ''' <summary>把 OAuth 得到的 Minecraft token 写入 Authlib-Injector 的登录缓存。</summary>
    Public Sub SaveSession(Session As ConnectSession)
        Try
            'Yggdrasil Connect 使用自己的一套缓存，与 Authlib-Injector 完全独立
            Settings.Set("CacheYggdrasilConnectServer", Session.ApiRoot)
            Settings.Set("CacheYggdrasilConnectUsername", Session.Name)
            Settings.Set("CacheYggdrasilConnectPass", "")
            Settings.Set("CacheYggdrasilConnectAccess", Session.AccessToken)
            Settings.Set("CacheYggdrasilConnectClient", Session.ClientToken)
            Settings.Set("CacheYggdrasilConnectUuid", Session.Uuid)
            Settings.Set("CacheYggdrasilConnectName", Session.Name)
            Settings.Set("LoginType", McLoginType.YggdrasilConnect)
            UpsertAccount(Session)
            Logger.Info($"已保存 Yggdrasil Connect 登录缓存：{Session.ApiRoot} / {Session.Name}")
        Catch ex As Exception
            Logger.Warn(ex, "保存 Yggdrasil Connect 登录缓存失败")
        End Try
    End Sub

End Module
