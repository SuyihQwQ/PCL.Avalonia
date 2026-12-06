''' <summary>
''' GitHub 下载加速前缀。与网络代理（SOCKS5 / HTTP）互相独立：
''' 代理关掉时 GH-Proxy 依然生效；留空则直连 GitHub。
''' </summary>
Public Module ModGhProxy

    ''' <summary>当前配置的加速站点，形如 gh-proxy.com；留空表示不使用。</summary>
    Public ReadOnly Property Host As String
        Get
            Try
                Dim Raw As String = Settings.Get(Of String)("SystemGhProxy").Trim()
                If Raw = "" OrElse Raw.Equals("off", StringComparison.OrdinalIgnoreCase) OrElse Raw = "-" Then Return ""
                Return Raw.Replace("https://", "", StringComparison.OrdinalIgnoreCase).
                    Replace("http://", "", StringComparison.OrdinalIgnoreCase).TrimEnd("/"c)
            Catch
                Return ""
            End Try
        End Get
    End Property

    ''' <summary>给 GitHub 地址套上加速前缀；未配置时原样返回。</summary>
    Public Function Apply(Url As String) As String
        Dim Prefix As String = Host
        If Prefix = "" Then Return Url
        Return "https://" & Prefix & "/" & Url
    End Function

End Module
