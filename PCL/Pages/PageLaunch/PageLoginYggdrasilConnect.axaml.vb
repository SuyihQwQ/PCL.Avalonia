''' <summary>
''' Yggdrasil Connect OAuth 登录页：与正版登录页一致的多账号下拉，服务器地址统一在版本设置里配置。
''' </summary>
Public Class PageLoginYggdrasilConnect
    Inherits StackPanel
    Implements ILoginPage

    Public Sub New()
        InitControls()
    End Sub

    Private Const ServerSettingKey As String = "VersionServerYggdrasilConnect"

    ''' <summary>当前版本的服务器地址，未配置时返回空串。</summary>
    Public Shared Function GetServer() As String
        Return ServerFor(McInstanceSelected)
    End Function

    Public Shared Function ServerFor(Instance As McInstance) As String
        Try
            Dim Value As String = ""
            If Instance IsNot Nothing Then Value = Settings.Get(Of String)(ServerSettingKey, Instance:=Instance)
            If String.IsNullOrWhiteSpace(Value) Then Value = Settings.Get(Of String)("CacheYggdrasilConnectServer")
            Return If(Value, "").Trim().TrimEnd("/"c)
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 服务器地址失败")
            Return ""
        End Try
    End Function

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

    Private Shared Function GetServerName() As String
        Try
            Dim Value As String = ""
            If McInstanceSelected IsNot Nothing Then Value = Settings.Get(Of String)("VersionServerYggdrasilConnectName", Instance:=McInstanceSelected)
            If String.IsNullOrWhiteSpace(Value) Then Value = Settings.Get(Of String)("CacheYggdrasilConnectServerName")
            Return If(Value, "").Trim()
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 服务器名称失败")
            Return ""
        End Try
    End Function

    Public Sub Reload(KeepInput As Boolean) Implements ILoginPage.Reload
        Dim IndexBefore = ComboAccounts.SelectedIndex
        Try
            RefreshAccountList(KeepInput, IndexBefore)
            RefreshLoggedInState()
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Yggdrasil Connect 页面失败")
        End Try
    End Sub

    ''' <summary>刷新账号下拉列表；没有配置服务器时整体置灰并给出红色提示。</summary>
    Private Sub RefreshAccountList(KeepInput As Boolean, IndexBefore As Integer)
        ComboAccounts.Items.Clear()
        Dim Server As String = GetServer()
        Dim HasServer As Boolean = Server <> ""
        HintNoServer.IsVisible = Not HasServer
        ComboAccounts.IsEnabled = HasServer
        ComboAccounts.Opacity = If(HasServer, 1, 0.45)
        BtnLogin.IsEnabled = HasServer
        BtnLogin.Opacity = If(HasServer, 1, 0.45)
        If Not HasServer Then
            ComboAccounts.Items.Add(New MyComboBoxItem With {.Content = "未配置服务器", .IsEnabled = False})
            ComboAccounts.SelectedIndex = 0
            Return
        End If
        ComboAccounts.Items.Add(New MyComboBoxItem With {.Content = "添加新账号"})
        Try
            For Each Account As Newtonsoft.Json.Linq.JProperty In ModYggdrasilConnect.GetAccounts().Properties
                '只显示属于当前服务器的账号
                If Account.Value("server")?.ToString() <> Server Then Continue For
                Dim Item As New MyListItem With {
                    .Title = Account.Value("name")?.ToString(),
                    .FontSize = 13,
                    .MaxHeight = 26,
                    .IsScaleAnimationEnabled = False,
                    .Margin = New Thickness(-3, 0, 0, 0),
                    .Tag = Account.Name}
                Dim BtnDelete As New MyIconButton With {
                    .Height = 20, .Width = 20,
                    .VerticalAlignment = VerticalAlignment.Center,
                    .Tag = Account.Name,
                    .Logo = "F1 M 26.9166,22.1667L 37.9999,33.25L 49.0832,22.1668L 53.8332,26.9168L 42.7499,38L 53.8332,49.0834L 49.0833,53.8334L 37.9999,42.75L 26.9166,53.8334L 22.1666,49.0833L 33.25,38L 22.1667,26.9167L 26.9166,22.1667 Z"}
                AddHandler BtnDelete.Click,
                    Sub()
                        Try
                            ModYggdrasilConnect.RemoveAccount(Account.Name)
                            If Settings.Get(Of String)("CacheYggdrasilConnectName") = Account.Value("name")?.ToString() Then
                                Settings.Set("CacheYggdrasilConnectAccess", "")
                            End If
                            Reload(False)
                        Catch ex As Exception
                            Logger.Warn(ex, "删除 Yggdrasil Connect 账号失败")
                        End Try
                    End Sub
                Item.Buttons = {BtnDelete}
                ComboAccounts.Items.Add(Item)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "读取 Yggdrasil Connect 账号列表失败")
        End Try
        ComboAccounts.SelectedIndex = If(KeepInput, Math.Max(0, IndexBefore), 0)
    End Sub

    Private Sub RefreshLoggedInState()
        Dim HasSession As Boolean = Settings.Get(Of String)("CacheYggdrasilConnectAccess") <> ""
        PanEmpty.IsVisible = Not HasSession
        PanLoggedIn.IsVisible = HasSession
        If HasSession Then
            LabName.Text = Settings.Get(Of String)("CacheYggdrasilConnectName")
            '只显示服务器名称，不暴露地址（与 Authlib-Injector 的已登录界面一致）
            Dim Name As String = GetServerName()
            LabServer.Text = If(Name, "")
            LabServer.IsVisible = Name <> ""
        End If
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
            Reload(False)
            Hint("已退出 Yggdrasil Connect 账号。", HintType.Blue)
        Catch ex As Exception
            Logger.Warn(ex, "退出 Yggdrasil Connect 账号失败")
        End Try
    End Sub

    Private Sub BtnLogin_Click(sender As Object, e As EventArgs) Handles BtnLogin.Click
        Dim ApiRoot As String = GetServer()
        If String.IsNullOrWhiteSpace(ApiRoot) Then
            Hint("请先在 版本设置 → 设置 → 服务器 中填写 Yggdrasil Connect 服务器地址。", HintType.Red)
            Return
        End If
        Hint("正在发起 Yggdrasil Connect 登录……", HintType.Blue)
        RunInThread(
            Sub()
                Try
                    Dim Session = ModYggdrasilConnect.Login(ApiRoot, AddressOf ModYggdrasilConnect.SelectProfileDialog)
                    RunInUi(
                        Sub()
                            Try
                                Hint($"Yggdrasil Connect 登录成功：{Session.Name}", HintType.Green)
                                Reload(False)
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

    ''' <summary>选中已有账号时立即把它设为当前账号。</summary>
    Private Sub ComboAccounts_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboAccounts.SelectionChanged
        Try
            Dim Item = TryCast(ComboAccounts.SelectedItem, MyListItem)
            If Item Is Nothing Then Return
            Dim Key As String = Item.Tag?.ToString()
            If String.IsNullOrWhiteSpace(Key) Then Return
            If ModYggdrasilConnect.Activate(Key) Then
                Reload(True)
                Hint($"已切换到账号：{Item.Title}", HintType.Blue)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "切换 Yggdrasil Connect 账号失败")
        End Try
    End Sub

End Class
