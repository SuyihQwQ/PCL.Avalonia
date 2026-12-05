Imports Avalonia.Markup.Xaml.MarkupExtensions

''' <summary>
''' 启动器公告面板：按“启动器公告”设置过滤后显示公告，等级用左侧色条区分。
''' </summary>
Public Class MyNoticePanel
    Inherits StackPanel

    Public Sub New()
        Orientation = Orientation.Vertical
        Spacing = 8
        IsVisible = False
    End Sub

    ''' <summary>按当前公告数据重建面板内容。</summary>
    Public Sub RefreshNotice()
        Children.Clear()
        Dim Items = ModNotice.GetVisibleNotices()
        If Items.Count = 0 Then
            IsVisible = False
            Return
        End If
        IsVisible = True
        For Each Entry In Items
            Children.Add(BuildCard(Entry))
        Next
    End Sub

    Private Function BuildCard(Entry As ModNotice.NoticeItem) As Control
        Dim Accent As String = If(Entry.Level >= 2, "ColorRed", If(Entry.Level = 1, "ColorObject2", "ColorBrush3"))
        Dim Card As New Border With {
            .Background = New SolidColorBrush(Color.Parse("#CC1F232B")),
            .CornerRadius = New CornerRadius(6),
            .Padding = New Thickness(0),
            .MaxWidth = 360
        }
        Dim Grid As New Grid With {.ColumnDefinitions = New ColumnDefinitions("3,*")}
        Dim Bar As New Border With {.CornerRadius = New CornerRadius(6, 0, 0, 6)}
        Bar.Bind(Border.BackgroundProperty, New DynamicResourceExtension(Accent))
        Grid.Children.Add(Bar)
        Dim Stack As New StackPanel With {.Margin = New Thickness(12, 8, 12, 9)}
        Grid.SetColumn(Stack, 1)
        Dim Title As New TextBlock With {
            .Text = Entry.Title,
            .FontSize = 13,
            .FontWeight = FontWeight.SemiBold,
            .TextWrapping = TextWrapping.Wrap
        }
        Title.Bind(TextBlock.ForegroundProperty, New DynamicResourceExtension("ColorBrush1"))
        Stack.Children.Add(Title)
        If Not String.IsNullOrWhiteSpace(Entry.Content) Then
            Dim Body As New TextBlock With {
                .Text = Entry.Content,
                .FontSize = 12,
                .Margin = New Thickness(0, 4, 0, 0),
                .TextWrapping = TextWrapping.Wrap,
                .Opacity = 0.78
            }
            Body.Bind(TextBlock.ForegroundProperty, New DynamicResourceExtension("ColorBrush1"))
            Stack.Children.Add(Body)
        End If
        Grid.Children.Add(Stack)
        Card.Child = Grid
        Return Card
    End Function

End Class
