''' <summary>
''' 右键菜单项：与官方 PCL 一致，支持左侧图标。<see cref="Icon"/> 为 Path 数据。
''' </summary>
Public Class MyMenuItem
    Inherits MenuItem

    Public Shared ReadOnly IconProperty As StyledProperty(Of String) =
        AvaloniaProperty.Register(Of MyMenuItem, String)("Icon", "")

    ''' <summary>图标 Path 数据；为空时只显示文字。</summary>
    Public Property Icon As String
        Get
            Return GetValue(IconProperty)
        End Get
        Set(value As String)
            SetValue(IconProperty, If(value, ""))
        End Set
    End Property

End Class
