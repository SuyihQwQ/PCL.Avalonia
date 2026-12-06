''' <summary>
''' 只读路径条：外观与输入框一致，但没有输入能力；点击等同于按钮。
''' </summary>
Public Class MyPathBar
    Inherits Grid
    Implements ISettingControl

    Public Event Click(sender As Object, e As EventArgs)

    Public Shared ReadOnly TextProperty As StyledProperty(Of String) =
        AvaloniaProperty.Register(Of MyPathBar, String)("Text", "")

    Public Shared ReadOnly HintTextProperty As StyledProperty(Of String) =
        AvaloniaProperty.Register(Of MyPathBar, String)("HintText", "")

    Public Property Text As String
        Get
            Return GetValue(TextProperty)
        End Get
        Set(value As String)
            SetValue(TextProperty, If(value, ""))
        End Set
    End Property

    Public Property HintText As String
        Get
            Return GetValue(HintTextProperty)
        End Get
        Set(value As String)
            SetValue(HintTextProperty, If(value, ""))
        End Set
    End Property

    Public Sub New()
        InitControls()
        Dim PressHandler As EventHandler(Of Avalonia.Input.PointerPressedEventArgs) =
            Sub(sender, e)
                e.Handled = True
                RaiseEvent Click(Me, EventArgs.Empty)
            End Sub
        MyBase.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, PressHandler,
            Avalonia.Interactivity.RoutingStrategies.Tunnel, True)
        RefreshText()
    End Sub

    Protected Overrides Sub OnPropertyChanged(change As AvaloniaPropertyChangedEventArgs)
        MyBase.OnPropertyChanged(change)
        If change.Property Is TextProperty OrElse change.Property Is HintTextProperty Then RefreshText()
    End Sub

    Private Sub RefreshText()
        If LabText Is Nothing OrElse LabHint Is Nothing Then Return
        Dim Value As String = If(Text, "")
        LabText.Text = Value
        LabHint.Text = HintText
        LabHint.IsVisible = String.IsNullOrWhiteSpace(Value)
    End Sub

    '设置绑定支持
    Public Sub RefreshSetting(NewValue As String) Implements ISettingControl.RefreshSetting
        Text = If(NewValue, "")
    End Sub

    Public Function GetCurrentSetting() As String Implements ISettingControl.GetCurrentSetting
        Return If(Text, "")
    End Function

End Class
